using System.Globalization;
using System.Text;
using AutoPilot.Cli.Domain.Prds;
using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.Agent;

/// <summary>Runs one headless sub-agent inside a single repo worktree and keeps its transcript as audit.</summary>
public sealed class AgentHandler(
    PrdParser parser,
    IRunStore store,
    IAuditLog audit,
    IGitClient git,
    IProcessRunner runner,
    AutoPilotConfig config,
    TextWriter output)
{
    private const int HandoffLines = 40;

    private readonly PrdParser _parser = parser;
    private readonly IRunStore _store = store;
    private readonly IAuditLog _audit = audit;
    private readonly IGitClient _git = git;
    private readonly IProcessRunner _runner = runner;
    private readonly AutoPilotConfig _config = config;
    private readonly TextWriter _output = output;

    public async Task<int> HandleAsync(AgentRequest request, CancellationToken cancellationToken)
    {
        var (run, prd) = RunContext.LoadFrozen(_store, _parser, request.RunId);
        var repo = run.Repos.SingleOrDefault(r => r.Name == request.Repo)
            ?? throw new AutoPilotException($"repo '{request.Repo}' is not part of run {run.RunId}. Known: {string.Join(", ", run.Repos.Select(r => r.Name))}");
        if (!File.Exists(request.TaskFile))
        {
            throw new AutoPilotException($"task file not found: {request.TaskFile}");
        }

        var task = await File.ReadAllTextAsync(request.TaskFile, cancellationToken);
        var prompt = BuildPrompt(run, prd, repo, task);
        var runDir = _store.RunDir(run);
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var logFile = Path.Combine(runDir, "agents", $"{stamp}-{repo.Name}.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logFile) ?? runDir);

        _audit.Append(runDir, "agent.started", "orchestrator", $"sub-agent for {repo.Name}",
            new Dictionary<string, string> { ["repo"] = repo.Name, ["taskFile"] = Path.GetFullPath(request.TaskFile), ["log"] = logFile });
        _output.WriteLine($"sub-agent {repo.Name} working in {repo.WorktreePath} (transcript: {logFile})");

        var spec = HarnessCommand.Headless(_config.Profile(run.Harness), prompt, repo.WorktreePath,
            new Dictionary<string, string> { ["AUTOPILOT_RUN"] = run.RunId, ["AUTOPILOT_HOME"] = _config.Home });
        var result = await _runner.RunAsync(spec, cancellationToken);

        await File.WriteAllTextAsync(logFile, $"# prompt\n{prompt}\n\n# output\n{result.Output}\n# exit {result.ExitCode}\n", cancellationToken);
        var head = await _git.HeadAsync(repo.WorktreePath, cancellationToken);
        var dirty = await _git.IsDirtyAsync(repo.WorktreePath, cancellationToken);

        _audit.Append(runDir, "agent.finished", repo.Name, $"exit {result.ExitCode}, head {RunContext.Short(head)}{(dirty ? " (dirty)" : string.Empty)}",
            new Dictionary<string, string>
            {
                ["repo"] = repo.Name,
                ["exitCode"] = result.ExitCode.ToString(CultureInfo.InvariantCulture),
                ["head"] = head,
                ["dirty"] = dirty.ToString(),
                ["log"] = logFile,
                ["logSha256"] = Hashing.Sha256File(logFile),
            });

        var lines = result.Output.TrimEnd().Split('\n');
        _output.WriteLine($"--- handoff from {repo.Name} (last {HandoffLines} lines) ---");
        _output.WriteLine(string.Join('\n', lines.Skip(Math.Max(0, lines.Length - HandoffLines))));
        _output.WriteLine($"--- exit {result.ExitCode}, head {RunContext.Short(head)}{(dirty ? ", UNCOMMITTED CHANGES" : string.Empty)} ---");
        return result.ExitCode;
    }

    internal static string BuildPrompt(Run run, Prd prd, RunRepo repo, string task)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"You are the autopilot sub-agent for repository \"{repo.Name}\" in run {run.RunId}.");
        sb.AppendLine($"Work only inside the current directory ({repo.WorktreePath}). It is a git worktree on branch {run.Branch}.");
        sb.AppendLine($"PRD {prd.Id}: {prd.Title}. It is frozen (sha256 {prd.Hash}). Do not edit it.");
        sb.AppendLine();
        sb.AppendLine("Conditions owned by this repository. Each is proven only by its check command, run later by autopilot verify:");
        foreach (var c in prd.Conditions.Where(c => c.Repo == repo.Name))
        {
            sb.AppendLine($"- {c.Id}: {c.Text} (check: {c.Check})");
        }

        sb.AppendLine();
        sb.AppendLine("PRD context:");
        sb.AppendLine(prd.Body);
        sb.AppendLine();
        sb.AppendLine("Task from the orchestrator:");
        sb.AppendLine(task.Trim());
        sb.AppendLine();
        sb.AppendLine("Rules: do not weaken, skip or delete tests to make checks pass. Do not build anything listed as out of scope.");
        sb.AppendLine($"When done: run the relevant checks yourself, commit all changes with a message starting \"{prd.Id}:\", and finish with a short handoff note: what changed, what is left, and any assumption you made.");
        return sb.ToString();
    }
}
