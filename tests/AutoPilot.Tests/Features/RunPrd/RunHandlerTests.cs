using AutoPilot.Cli.Features;
using AutoPilot.Cli.Features.Lint;
using AutoPilot.Cli.Features.RunPrd;
using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Features.RunPrd;

public class RunHandlerTests
{
    private static RunHandler Handler(TestWorkspace ws) =>
        new(ws.Parser, new LintHandler(ws.Parser, ws.Git, ws.Output), ws.Git, ws.Store, ws.Audit, ws.Runner, ws.Config, "autopilot", ws.Output);

    private static void UseRepoPathsInsidePrdFolder(TestWorkspace ws) =>
        File.WriteAllText(ws.PrdPath, TestWorkspace.PrdText.Replace("./repos/", "../repos/"));

    [Fact]
    public async Task No_launch_prepares_worktrees_run_and_orchestrator_file()
    {
        using var ws = new TestWorkspace();
        UseRepoPathsInsidePrdFolder(ws);

        var code = await Handler(ws).HandleAsync(new RunRequest(ws.PrdPath, null, NoLaunch: true), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, code);
        Assert.Equal(2, ws.Git.Worktrees.Count);
        Assert.All(ws.Git.Worktrees, w => Assert.StartsWith("autopilot/PRD-1/", w.Branch));
        var runDir = Directory.GetDirectories(Path.Combine(ws.Home, "runs", "PRD-1")).Single();
        var orchestrator = File.ReadAllText(Path.Combine(runDir, OrchestratorPrompt.FileName));
        Assert.Contains("autopilot verify", orchestrator);
        Assert.Contains("check: `check-c2`", orchestrator);
        Assert.DoesNotContain("{{", orchestrator);
        Assert.Contains(ws.Audit.Read(runDir), e => e.Event == "run.started");
        Assert.Empty(ws.Runner.Calls);
    }

    [Fact]
    public async Task Launch_runs_harness_interactively_in_home_and_audits_session_end()
    {
        using var ws = new TestWorkspace();
        UseRepoPathsInsidePrdFolder(ws);

        await Handler(ws).HandleAsync(new RunRequest(ws.PrdPath, "pi", NoLaunch: false), CancellationToken.None);

        var call = Assert.Single(ws.Runner.Calls);
        Assert.True(call.Interactive);
        Assert.Equal("pi", call.FileName);
        Assert.Equal(ws.Home, call.WorkingDirectory);
        Assert.NotNull(call.Environment?["AUTOPILOT_RUN"]);
        var runDir = Directory.GetDirectories(Path.Combine(ws.Home, "runs", "PRD-1")).Single();
        Assert.Contains(ws.Audit.Read(runDir), e => e.Event == "session.ended");
    }

    [Fact]
    public async Task Uncommitted_prd_is_refused()
    {
        using var ws = new TestWorkspace();
        UseRepoPathsInsidePrdFolder(ws);
        ws.Git.PrdCommitted = false;

        await Assert.ThrowsAsync<AutoPilotException>(() => Handler(ws).HandleAsync(new RunRequest(ws.PrdPath, null, true), CancellationToken.None));

        Assert.Empty(ws.Git.Worktrees);
    }

    [Fact]
    public async Task Lint_errors_stop_the_run()
    {
        using var ws = new TestWorkspace();
        File.WriteAllText(ws.PrdPath, TestWorkspace.PrdText.Replace("./repos/api", "./missing/api"));

        var code = await Handler(ws).HandleAsync(new RunRequest(ws.PrdPath, null, true), CancellationToken.None);

        Assert.Equal(ExitCodes.Failed, code);
        Assert.Contains("is not a git repository", ws.Output.ToString());
        Assert.Empty(ws.Git.Worktrees);
    }
}
