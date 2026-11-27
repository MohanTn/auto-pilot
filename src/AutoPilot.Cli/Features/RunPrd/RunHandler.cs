using System.Globalization;
using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Features.Lint;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.RunPrd;

/// <summary>
/// Freezes the PRD, prepares one worktree per repo, writes ORCHESTRATOR.md, then hands the current terminal
/// to the harness. The CLI waits and audits when the session ends.
/// </summary>
public sealed class RunHandler(
    PrdParser parser,
    LintHandler lint,
    IGitClient git,
    IRunStore store,
    IAuditLog audit,
    IProcessRunner runner,
    AutoPilotConfig config,
    string selfCommand,
    TextWriter output)
{
    private readonly PrdParser _parser = parser;
    private readonly LintHandler _lint = lint;
    private readonly IGitClient _git = git;
    private readonly IRunStore _store = store;
    private readonly IAuditLog _audit = audit;
    private readonly IProcessRunner _runner = runner;
    private readonly AutoPilotConfig _config = config;
    private readonly string _selfCommand = selfCommand;
    private readonly TextWriter _output = output;

    public async Task<int> HandleAsync(RunRequest request, CancellationToken cancellationToken)
    {
        var prd = _parser.Parse(request.PrdPath);
        var issues = await _lint.CollectIssuesAsync(prd, cancellationToken);
        if (issues.Count > 0)
        {
            _lint.Report(prd, issues);
            return ExitCodes.Failed;
        }

        if (!await _git.IsCommittedAndCleanAsync(prd.FilePath, cancellationToken))
        {
            throw new AutoPilotException($"{prd.FilePath} must be committed with no local changes before a run. The committed, approved PRD is the frozen contract.");
        }

        var harness = request.Harness ?? _config.Harness;
        var profile = _config.Profile(harness);

        var now = DateTimeOffset.UtcNow;
        var runId = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..4];
        var branch = $"autopilot/{prd.Id}/{runId}";

        var repos = new List<RunRepo>();
        foreach (var repo in prd.Repos)
        {
            var worktree = Path.Combine(_config.WorktreeRoot, prd.Id, runId, repo.Name);
            await _git.AddWorktreeAsync(repo.Path, worktree, branch, repo.Base, cancellationToken);
            repos.Add(new RunRepo(repo.Name, repo.Path, worktree, repo.Base));
            _output.WriteLine($"worktree {repo.Name}: {worktree} ({branch} from {repo.Base})");
        }

        var run = new Run(runId, prd.Id, prd.Title, prd.FilePath, prd.Hash, prd.MaxRounds, branch, harness,
            now.ToString("O"), repos, 0, []);
        _store.Save(run);

        var runDir = _store.RunDir(run);
        Directory.CreateDirectory(Path.Combine(runDir, "tasks"));
        var orchestratorFile = Path.Combine(runDir, OrchestratorPrompt.FileName);
        await File.WriteAllTextAsync(orchestratorFile, OrchestratorPrompt.Render(run, prd, runDir, _selfCommand), cancellationToken);

        _audit.Append(runDir, "run.started", "cli", $"{prd.Id} frozen at {RunContext.Short(prd.Hash)}", new Dictionary<string, string>
        {
            ["prdHash"] = prd.Hash,
            ["harness"] = harness,
            ["branch"] = branch,
            ["repos"] = string.Join(",", repos.Select(r => r.Name)),
        });

        _output.WriteLine($"run {runId} ready: {runDir}");
        var spec = HarnessCommand.Interactive(
            profile,
            OrchestratorPrompt.LaunchPrompt(orchestratorFile, runId),
            _config.Home,
            new Dictionary<string, string> { ["AUTOPILOT_RUN"] = runId, ["AUTOPILOT_HOME"] = _config.Home });

        if (request.NoLaunch)
        {
            _output.WriteLine($"not launching. Start it yourself with AUTOPILOT_RUN={runId} {spec.FileName} {string.Join(' ', spec.Args.Select(Quote))}");
            return ExitCodes.Ok;
        }

        _output.WriteLine($"starting {harness} in this terminal as the orchestrator. Exit the harness to end the session.");
        _audit.Append(runDir, "session.started", "cli", $"{harness} interactive session");
        var result = await _runner.RunAsync(spec, cancellationToken);
        _audit.Append(runDir, "session.ended", "cli", $"{harness} exited with {result.ExitCode}",
            new Dictionary<string, string> { ["exitCode"] = result.ExitCode.ToString(CultureInfo.InvariantCulture) });
        if (result.ExitCode == 127)
        {
            _output.WriteLine(result.Output);
        }

        _output.WriteLine($"session ended. Audit and evidence: {runDir}");
        return result.ExitCode;
    }

    private static string Quote(string arg) => arg.Contains(' ') ? $"\"{arg}\"" : arg;
}
