using System.CommandLine;
using AutoPilot.Cli.Features;
using AutoPilot.Cli.Features.Agent;
using AutoPilot.Cli.Features.Audit;
using AutoPilot.Cli.Features.Lint;
using AutoPilot.Cli.Features.Mr;
using AutoPilot.Cli.Features.RunPrd;
using AutoPilot.Cli.Features.Verify;
using AutoPilot.Cli.Infrastructure;

// Composition root. Handlers get their dependencies through constructors.
var output = Console.Out;
var config = AutoPilotConfigLoader.Load(Directory.GetCurrentDirectory(), Environment.GetEnvironmentVariable);
var runner = new ProcessRunner();
var git = new GitClient(runner);
var parser = new PrdParser();
var store = new FileRunStore(config.Home);
var audit = new JsonlAuditLog();
var lint = new LintHandler(parser, git, output);

var prdOption = new Option<string>("--prd") { Description = "Path to the PRD markdown file", Required = true };
var runOption = new Option<string?>("--run") { Description = "Run id. Defaults to $AUTOPILOT_RUN" };
var harnessOption = new Option<string?>("--harness") { Description = "Harness profile (copilot, pi). Defaults to config" };
var noLaunchOption = new Option<bool>("--no-launch") { Description = "Prepare the run but do not start the harness" };
var repoOption = new Option<string>("--repo") { Description = "Repo name from the PRD", Required = true };
var taskOption = new Option<string>("--task-file") { Description = "Markdown file with the task for the sub-agent", Required = true };
var eventOption = new Option<string?>("--event") { Description = "Event name, e.g. human.answer, assumption, decision" };
var msgOption = new Option<string?>("--msg") { Description = "Event message" };
var actorOption = new Option<string>("--actor") { Description = "Who records the event", DefaultValueFactory = _ => "orchestrator" };
var verifyChainOption = new Option<bool>("--verify") { Description = "Check the audit hash chain instead of appending" };
var dryRunOption = new Option<bool>("--dry-run") { Description = "Print MR descriptions without pushing or creating MRs" };

var lintCmd = new Command("lint", "Validate a PRD: structure, repos and testable conditions") { prdOption };
lintCmd.SetAction((p, ct) => Guard(() => lint.HandleAsync(new LintRequest(p.GetRequiredValue(prdOption)), ct)));

var runCmd = new Command("run", "Freeze the PRD, prepare worktrees and start the orchestrator in this terminal") { prdOption, harnessOption, noLaunchOption };
runCmd.SetAction((p, ct) => Guard(() =>
    new RunHandler(parser, lint, git, store, audit, runner, config, SelfCommand(), output)
        .HandleAsync(new RunRequest(p.GetRequiredValue(prdOption), p.GetValue(harnessOption), p.GetValue(noLaunchOption)), ct)));

var agentCmd = new Command("agent", "Run a headless sub-agent in one repo worktree") { runOption, repoOption, taskOption };
agentCmd.SetAction((p, ct) => Guard(() =>
    new AgentHandler(parser, store, audit, git, runner, config, output)
        .HandleAsync(new AgentRequest(RunId(p.GetValue(runOption)), p.GetRequiredValue(repoOption), p.GetRequiredValue(taskOption)), ct)));

var verifyCmd = new Command("verify", "Run every condition check and record evidence. Exit 0 all pass, 1 some fail, 2 max rounds, 3 refused") { runOption };
verifyCmd.SetAction((p, ct) => Guard(() =>
    new VerifyHandler(parser, store, audit, git, runner, config, output)
        .HandleAsync(new VerifyRequest(RunId(p.GetValue(runOption))), ct)));

var auditCmd = new Command("audit", "Record an orchestrator event, or verify the audit chain") { runOption, eventOption, msgOption, actorOption, verifyChainOption };
auditCmd.SetAction((p, _) => Guard(() => Task.FromResult(
    new AuditHandler(store, audit, output).Handle(new AuditRequest(
        RunId(p.GetValue(runOption)), p.GetValue(eventOption), p.GetValue(msgOption), p.GetRequiredValue(actorOption), p.GetValue(verifyChainOption))))));

var mrCmd = new Command("mr", "Push branches and open one GitLab MR per repo with the evidence") { runOption, dryRunOption };
mrCmd.SetAction((p, ct) => Guard(() =>
    new MrHandler(parser, store, audit, git, new GlabGitHost(runner), config, output)
        .HandleAsync(new OpenMrRequest(RunId(p.GetValue(runOption)), p.GetValue(dryRunOption)), ct)));

var root = new RootCommand("autopilot: PRD to verified merge requests across multiple repos")
{
    lintCmd, runCmd, agentCmd, verifyCmd, auditCmd, mrCmd,
};
return await root.Parse(args).InvokeAsync();

static async Task<int> Guard(Func<Task<int>> action)
{
    try
    {
        return await action();
    }
    catch (AutoPilotException ex)
    {
        Console.Error.WriteLine($"autopilot: {ex.Message}");
        return ExitCodes.Refused;
    }
}

static string RunId(string? value) =>
    value ?? Environment.GetEnvironmentVariable("AUTOPILOT_RUN")
    ?? throw new AutoPilotException("no run id. Pass --run or set AUTOPILOT_RUN");

// How the orchestrator calls back into this CLI: the installed tool, or "dotnet <dll>" during development.
static string SelfCommand()
{
    var processPath = Environment.ProcessPath ?? "autopilot";
    var isDotnetHost = Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
    return isDotnetHost ? $"dotnet \"{typeof(RunHandler).Assembly.Location}\"" : $"\"{processPath}\"";
}
