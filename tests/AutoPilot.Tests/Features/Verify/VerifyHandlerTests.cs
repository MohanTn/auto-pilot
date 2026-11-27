using AutoPilot.Cli.Features;
using AutoPilot.Cli.Features.Verify;
using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Features.Verify;

public class VerifyHandlerTests
{
    private static VerifyHandler Handler(TestWorkspace ws) =>
        new(ws.Parser, ws.Store, ws.Audit, ws.Git, ws.Runner, ws.Config, ws.Output);

    [Fact]
    public async Task All_checks_pass_returns_ok_and_saves_round_evidence()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();

        var code = await Handler(ws).HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, code);
        var round = ws.Store.LoadRound(run, 1);
        Assert.True(round.AllPassed);
        Assert.Equal(2, round.Conditions.Count);
        Assert.All(round.Conditions, c => Assert.True(File.Exists(c.LogFile)));
        Assert.Equal(1, ws.Store.Load(run.RunId).Round);
        Assert.Contains(ws.Audit.Read(ws.Store.RunDir(run)), e => e.Event == "verify.round");
    }

    [Fact]
    public async Task Checks_run_in_the_owning_repo_worktree()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();

        await Handler(ws).HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None);

        var c2 = ws.Runner.Calls.Single(c => c.Args[^1] == "check-c2");
        Assert.Equal(run.Repos.Single(r => r.Name == "web").WorktreePath, c2.WorkingDirectory);
    }

    [Fact]
    public async Task Failing_check_returns_failed_and_lists_failing_ids()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        ws.Runner.ExitCodes["check-c2"] = 1;

        var code = await Handler(ws).HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None);

        Assert.Equal(ExitCodes.Failed, code);
        Assert.Contains("FAILING: C2", ws.Output.ToString());
        Assert.False(ws.Store.LoadRound(run, 1).AllPassed);
    }

    [Fact]
    public async Task Failing_on_last_round_returns_max_rounds_and_further_calls_do_not_run_checks()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        ws.Runner.ExitCodes["check-c1"] = 1;
        var handler = Handler(ws);

        Assert.Equal(ExitCodes.Failed, await handler.HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None));
        Assert.Equal(ExitCodes.MaxRounds, await handler.HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None));
        var callsBefore = ws.Runner.Calls.Count;

        Assert.Equal(ExitCodes.MaxRounds, await handler.HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None));
        Assert.Equal(callsBefore, ws.Runner.Calls.Count);
    }

    [Fact]
    public async Task Changed_prd_is_refused_without_running_checks()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        File.AppendAllText(ws.PrdPath, "\nsneaky edit\n");

        await Assert.ThrowsAsync<AutoPilotException>(() => Handler(ws).HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None));

        Assert.Empty(ws.Runner.Calls);
        Assert.Contains(ws.Audit.Read(ws.Store.RunDir(run)), e => e.Event == "verify.refused");
    }

    [Fact]
    public async Task Evidence_records_commit_and_dirty_state()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        var api = run.Repos.Single(r => r.Name == "api").WorktreePath;
        ws.Git.Heads[api] = "1234567890abcdef";
        ws.Git.DirtyPaths.Add(api);

        await Handler(ws).HandleAsync(new VerifyRequest(run.RunId), CancellationToken.None);

        var c1 = ws.Store.LoadRound(run, 1).Conditions.Single(c => c.Id == "C1");
        Assert.Equal("1234567890abcdef", c1.CommitSha);
        Assert.True(c1.Dirty);
        Assert.Contains("WARNING api has uncommitted changes", ws.Output.ToString());
    }
}
