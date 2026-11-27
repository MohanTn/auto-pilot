using AutoPilot.Cli.Features;
using AutoPilot.Cli.Features.Mr;
using AutoPilot.Cli.Features.Verify;
using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Features.Mr;

public class MrHandlerTests
{
    private static MrHandler Handler(TestWorkspace ws) =>
        new(ws.Parser, ws.Store, ws.Audit, ws.Git, ws.Host, ws.Config, ws.Output);

    private static Task<int> Verify(TestWorkspace ws, string runId) =>
        new VerifyHandler(ws.Parser, ws.Store, ws.Audit, ws.Git, ws.Runner, ws.Config, ws.Output)
            .HandleAsync(new VerifyRequest(runId), CancellationToken.None);

    [Fact]
    public async Task Refuses_when_latest_round_is_not_green()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        ws.Runner.ExitCodes["check-c1"] = 1;
        await Verify(ws, run.RunId);

        var ex = await Assert.ThrowsAsync<AutoPilotException>(() => Handler(ws).HandleAsync(new OpenMrRequest(run.RunId, false), CancellationToken.None));

        Assert.Contains("not green", ex.Message);
        Assert.Empty(ws.Host.Created);
    }

    [Fact]
    public async Task Refuses_when_head_moved_after_verification()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        await Verify(ws, run.RunId);
        ws.Git.Heads[run.Repos[0].WorktreePath] = "ffffffffffffffff";

        var ex = await Assert.ThrowsAsync<AutoPilotException>(() => Handler(ws).HandleAsync(new OpenMrRequest(run.RunId, false), CancellationToken.None));

        Assert.Contains("changed after round 1", ex.Message);
    }

    [Fact]
    public async Task Refuses_when_audit_chain_is_tampered()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        await Verify(ws, run.RunId);
        var auditFile = Path.Combine(ws.Store.RunDir(run), JsonlAuditLog.FileName);
        File.WriteAllText(auditFile, File.ReadAllText(auditFile).Replace("test run", "edited"));

        var ex = await Assert.ThrowsAsync<AutoPilotException>(() => Handler(ws).HandleAsync(new OpenMrRequest(run.RunId, false), CancellationToken.None));

        Assert.Contains("hash chain is broken", ex.Message);
    }

    [Fact]
    public async Task Dry_run_prints_descriptions_without_pushing()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        await Verify(ws, run.RunId);

        var code = await Handler(ws).HandleAsync(new OpenMrRequest(run.RunId, true), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, code);
        Assert.Empty(ws.Git.Pushed);
        Assert.Empty(ws.Host.Created);
        Assert.Contains("===== MR for api", ws.Output.ToString());
        Assert.Contains("===== MR for web", ws.Output.ToString());
    }

    [Fact]
    public async Task Opens_one_mr_per_repo_and_cross_links_them()
    {
        using var ws = new TestWorkspace();
        var run = ws.CreateRun();
        ws.Audit.Append(ws.Store.RunDir(run), "human.answer", "orchestrator", "roles? => admin, member, viewer");
        await Verify(ws, run.RunId);

        var code = await Handler(ws).HandleAsync(new OpenMrRequest(run.RunId, false), CancellationToken.None);

        Assert.Equal(ExitCodes.Ok, code);
        Assert.Equal(2, ws.Host.Created.Count);
        Assert.Equal(2, ws.Git.Pushed.Count);
        Assert.All(ws.Host.Created, m => Assert.Equal(run.Branch, m.SourceBranch));
        Assert.Contains("roles? => admin, member, viewer", ws.Host.Created[0].Description);
        var apiUpdated = ws.Host.Updated[run.Repos[0].WorktreePath];
        Assert.Contains("- web: https://gitlab.example/web/-/merge_requests/2", apiUpdated);
        Assert.Equal(2, ws.Store.Load(run.RunId).Mrs.Count);
    }
}
