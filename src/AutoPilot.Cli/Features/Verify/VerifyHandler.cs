using System.Diagnostics;
using System.Globalization;
using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.Verify;

/// <summary>
/// The until-loop gate. Runs every frozen check command in its repo worktree, records evidence for the round,
/// and returns 0 (all pass), 1 (some fail) or 2 (max rounds reached). No model is involved here.
/// </summary>
public sealed class VerifyHandler(
    PrdParser parser,
    IRunStore store,
    IAuditLog audit,
    IGitClient git,
    IProcessRunner runner,
    AutoPilotConfig config,
    TextWriter output)
{
    private const int TailLines = 20;

    private readonly PrdParser _parser = parser;
    private readonly IRunStore _store = store;
    private readonly IAuditLog _audit = audit;
    private readonly IGitClient _git = git;
    private readonly IProcessRunner _runner = runner;
    private readonly AutoPilotConfig _config = config;
    private readonly TextWriter _output = output;

    public async Task<int> HandleAsync(VerifyRequest request, CancellationToken cancellationToken)
    {
        var run = _store.Load(request.RunId);
        var runDir = _store.RunDir(run);
        Domain.Prds.Prd prd;
        try
        {
            (run, prd) = RunContext.LoadFrozen(_store, _parser, request.RunId);
        }
        catch (AutoPilotException ex)
        {
            _audit.Append(runDir, "verify.refused", "cli", ex.Message);
            throw;
        }

        var round = run.Round + 1;
        if (round > run.MaxRounds)
        {
            _audit.Append(runDir, "verify.refused", "cli", $"max rounds ({run.MaxRounds}) already used");
            _output.WriteLine($"MAX ROUNDS: {run.MaxRounds} of {run.MaxRounds} used. Ask the human how to proceed.");
            return ExitCodes.MaxRounds;
        }

        var startedAt = DateTimeOffset.UtcNow.ToString("O");
        var heads = new Dictionary<string, string>();
        var dirty = new Dictionary<string, bool>();
        foreach (var repo in run.Repos)
        {
            heads[repo.Name] = await _git.HeadAsync(repo.WorktreePath, cancellationToken);
            dirty[repo.Name] = await _git.IsDirtyAsync(repo.WorktreePath, cancellationToken);
        }

        var roundDir = _store.RoundDir(run, round);
        Directory.CreateDirectory(roundDir);
        _output.WriteLine($"ROUND {round}/{run.MaxRounds}: running {prd.Conditions.Count} checks");

        var results = new List<ConditionEvidence>();
        foreach (var condition in prd.Conditions)
        {
            var repo = run.Repos.Single(r => r.Name == condition.Repo);
            var shell = _config.Shell;
            var spec = new ProcessSpec(shell[0], [.. shell.Skip(1), condition.Check], repo.WorktreePath, Timeout: _config.CheckTimeout);

            var watch = Stopwatch.StartNew();
            var result = await _runner.RunAsync(spec, cancellationToken);
            watch.Stop();

            var logFile = Path.Combine(roundDir, condition.Id + ".log");
            var log = $"$ {condition.Check}\n# cwd {repo.WorktreePath}\n# commit {heads[repo.Name]}{(dirty[repo.Name] ? " (dirty)" : string.Empty)}\n{result.Output}\n# exit {result.ExitCode}\n";
            await File.WriteAllTextAsync(logFile, log, cancellationToken);

            var evidence = new ConditionEvidence(
                condition.Id, condition.Repo, condition.Text, condition.Check,
                result.ExitCode == 0, result.ExitCode, watch.ElapsedMilliseconds,
                heads[repo.Name], dirty[repo.Name], logFile, Hashing.Sha256File(logFile), Tail(result.Output));
            results.Add(evidence);

            _output.WriteLine($"{(evidence.Passed ? "PASS" : "FAIL")} {condition.Id} [{condition.Repo}] exit {result.ExitCode} in {watch.ElapsedMilliseconds} ms  log: {logFile}");
        }

        var allPassed = results.All(r => r.Passed);
        _store.SaveRound(run, new RoundEvidence(round, startedAt, DateTimeOffset.UtcNow.ToString("O"), prd.Hash, allPassed, results, heads));
        _store.Save(run with { Round = round });

        var failing = results.Where(r => !r.Passed).Select(r => r.Id).ToList();
        _audit.Append(runDir, "verify.round", "cli", $"round {round}: {results.Count - failing.Count} of {results.Count} passed",
            new Dictionary<string, string>
            {
                ["round"] = round.ToString(CultureInfo.InvariantCulture),
                ["failing"] = string.Join(",", failing),
                ["heads"] = string.Join(",", heads.Select(h => $"{h.Key}@{h.Value}")),
                ["evidenceSha256"] = Hashing.Sha256File(Path.Combine(roundDir, "evidence.json")),
            });

        foreach (var repo in run.Repos.Where(r => dirty[r.Name]))
        {
            _output.WriteLine($"WARNING {repo.Name} has uncommitted changes. Commit them, mr refuses dirty worktrees.");
        }

        if (allPassed)
        {
            _output.WriteLine($"ALL PASS: {results.Count} of {results.Count} in round {round}. Next: mr --dry-run, then mr.");
            return ExitCodes.Ok;
        }

        _output.WriteLine($"FAILING: {string.Join(",", failing)}");
        if (round >= run.MaxRounds)
        {
            _output.WriteLine($"MAX ROUNDS: {round} of {run.MaxRounds} used. Ask the human how to proceed.");
            return ExitCodes.MaxRounds;
        }

        _output.WriteLine($"Create fix tasks for the failing conditions only, then verify again ({run.MaxRounds - round} round(s) left).");
        return ExitCodes.Failed;
    }

    private static string Tail(string text)
    {
        var lines = text.TrimEnd().Split('\n');
        return string.Join('\n', lines.Skip(Math.Max(0, lines.Length - TailLines)));
    }
}
