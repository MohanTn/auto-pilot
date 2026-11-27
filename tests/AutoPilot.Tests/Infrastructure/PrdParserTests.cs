using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Infrastructure;

public class PrdParserTests
{
    [Fact]
    public void Parse_reads_front_matter_resolves_repo_paths_and_hashes_file()
    {
        using var ws = new TestWorkspace();

        var prd = new PrdParser().Parse(ws.PrdPath);

        Assert.Equal("PRD-1", prd.Id);
        Assert.Equal(2, prd.MaxRounds);
        Assert.Equal(Path.Combine(ws.Home, "PRDs", "repos", "api"), prd.Repos[0].Path);
        Assert.Equal("main", prd.Repos[1].Base);
        Assert.Equal(["C1", "C2"], prd.Conditions.Select(c => c.Id));
        Assert.Equal("check-c1", prd.Conditions[0].Check);
        Assert.StartsWith("## Goal", prd.Body);
        Assert.Equal(Hashing.Sha256File(ws.PrdPath), prd.Hash);
    }

    [Fact]
    public void Parse_without_front_matter_is_refused()
    {
        using var dir = new TempDir();
        var file = dir.Write("p.md", "# just markdown\n");

        Assert.Throws<AutoPilotException>(() => new PrdParser().Parse(file));
    }

    [Fact]
    public void Parse_defaults_max_rounds_to_three()
    {
        using var dir = new TempDir();
        var file = dir.Write("p.md", "---\nid: X\ntitle: T\n---\nbody\n");

        Assert.Equal(3, new PrdParser().Parse(file).MaxRounds);
    }
}
