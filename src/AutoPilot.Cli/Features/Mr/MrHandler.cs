using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;
using CreateMr = AutoPilot.Cli.Infrastructure.MrRequest;

namespace AutoPilot.Cli.Features.Mr;

/// <summary>
/// Opens one GitLab MR per repo with the orchestrator's evidence, but only when the latest round is green and
/// every worktree is still at the exact commit that was verified.
/// </summary>
public sealed class MrHandler(
    PrdParser parser,
    IRunStore store,
    IAuditLog audit,
    IGitClient git,
    IGitHost host,
    AutoPilotConfig config,
    TextWriter output)
{
    private readonly PrdParser _parser = parser;
    private readonly IRunStore _store = store;
    private readonly IAuditLog _audit = audit;
    private readonly IGitClient _git = git;
    private readonly IGitHost _host = host;
    private readonly AutoPilotConfig _config = config;
    private readonly TextWriter _output = output;

    public async Task<int> HandleAsync(OpenMrRequest request, CancellationToken cancellationToken)
    {
        var (run, _) = RunContext.LoadFrozen(_store, _parser, request.RunId);
        var runDir = _store.RunDir(run);
        if (run.Round == 0)
        {
            throw new AutoPilotException("no verify round yet. Run verify first.");
        }

        var rounds = Enumerable.Range(1, run.Round).Select(n => _store.LoadRound(run, n)).ToList();
        var last = rounds[^1];
        if (!last.AllPassed)
        {
            throw new AutoPilotException($"round {last.Round} is not green ({string.Join(",", last.Conditions.Where(c => !c.Passed).Select(c => c.Id))} failing). Keep looping.");
        }

        if (last.Conditions.Any(c => c.Dirty))
        {
            throw new AutoPilotException($"round {last.Round} ran on uncommitted changes. Commit, then verify again.");
        }

        var toOpen = new List<RunRepo>();
        foreach (var repo in run.Repos)
        {
            var head = await _git.HeadAsync(repo.WorktreePath, cancellationToken);
            if (head != last.RepoHeads.GetValueOrDefault(repo.Name)
                || await _git.IsDirtyAsync(repo.WorktreePath, cancellationToken))
            {
                throw new AutoPilotException($"{repo.Name} changed after round {last.Round} was verified (HEAD {RunContext.Short(head)}). Verify again.");
            }

            if (await _git.HasCommitsAheadAsync(repo.WorktreePath, repo.Base, cancellationToken))
            {
                toOpen.Add(repo);
            }
            else
            {
                _output.WriteLine($"skip {repo.Name}: no commits ahead of {repo.Base}");
            }
        }

        if (toOpen.Count == 0)
        {
            throw new AutoPilotException("no repo has commits to merge");
        }

        var auditCheck = _audit.Verify(runDir);
        if (!auditCheck.Valid)
        {
            throw new AutoPilotException($"audit.jsonl hash chain is broken at line {auditCheck.BrokenAtLine}. Evidence cannot be trusted.");
        }

        var notes = _audit.Read(runDir).Where(e => EvidenceMarkdown.NoteEvents.Contains(e.Event)).ToList();
        var prdDisplay = Path.GetRelativePath(_config.Home, run.PrdPath);
        string Describe(string repo, IReadOnlyList<RunMr> siblings) =>
            EvidenceMarkdown.Render(run, rounds, repo, siblings, notes, auditCheck, prdDisplay);
        string Title(RunRepo repo) => $"{run.PrdId}: {run.PrdTitle} [{repo.Name}]";

        if (request.DryRun)
        {
            foreach (var repo in toOpen)
            {
                _output.WriteLine($"===== MR for {repo.Name}: {Title(repo)} ({run.Branch} -> {repo.Base}) =====");
                _output.WriteLine(Describe(repo.Name, []));
            }

            return ExitCodes.Ok;
        }

        var opened = new List<RunMr>();
        foreach (var repo in toOpen)
        {
            await _git.PushAsync(repo.WorktreePath, run.Branch, cancellationToken);
            var url = await _host.CreateMrAsync(
                new CreateMr(repo.WorktreePath, run.Branch, repo.Base, Title(repo), Describe(repo.Name, [])),
                cancellationToken);
            opened.Add(new RunMr(repo.Name, url));
            _audit.Append(runDir, "mr.opened", "cli", url, new Dictionary<string, string>
            {
                ["repo"] = repo.Name,
                ["head"] = last.RepoHeads[repo.Name],
            });
            _output.WriteLine($"MR {repo.Name}: {url}");
        }

        if (opened.Count > 1)
        {
            foreach (var repo in toOpen)
            {
                await _host.UpdateDescriptionAsync(repo.WorktreePath, run.Branch, Describe(repo.Name, opened), cancellationToken);
            }
        }

        _store.Save(run with { Mrs = opened });
        return ExitCodes.Ok;
    }
}
