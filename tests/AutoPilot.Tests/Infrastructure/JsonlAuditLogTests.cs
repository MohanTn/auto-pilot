using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Infrastructure;

public class JsonlAuditLogTests
{
    [Fact]
    public void Appended_entries_form_a_valid_chain()
    {
        using var dir = new TempDir();
        var log = new JsonlAuditLog();

        var first = log.Append(dir.Path, "run.started", "cli", "start", new Dictionary<string, string> { ["b"] = "2", ["a"] = "1" });
        var second = log.Append(dir.Path, "verify.round", "cli", "round 1");

        Assert.Equal(JsonlAuditLog.Genesis, first.PrevHash);
        Assert.Equal(first.Hash, second.PrevHash);
        var check = log.Verify(dir.Path);
        Assert.True(check.Valid);
        Assert.Equal(2, check.Entries);
        Assert.Equal(second.Hash, check.HeadHash);
    }

    [Fact]
    public void Editing_an_old_line_breaks_the_chain()
    {
        using var dir = new TempDir();
        var log = new JsonlAuditLog();
        log.Append(dir.Path, "verify.round", "cli", "round 1: 6 of 8 passed");
        log.Append(dir.Path, "verify.round", "cli", "round 2: 8 of 8 passed");
        var file = Path.Combine(dir.Path, JsonlAuditLog.FileName);

        File.WriteAllText(file, File.ReadAllText(file).Replace("6 of 8", "8 of 8"));

        var check = log.Verify(dir.Path);
        Assert.False(check.Valid);
        Assert.Equal(1, check.BrokenAtLine);
    }

    [Fact]
    public void Parallel_appends_keep_the_chain_valid()
    {
        using var dir = new TempDir();
        var log = new JsonlAuditLog();

        Parallel.For(0, 20, i => log.Append(dir.Path, "agent.finished", $"repo{i}", "done"));

        Assert.True(log.Verify(dir.Path).Valid);
        Assert.Equal(20, log.Read(dir.Path).Count);
    }
}
