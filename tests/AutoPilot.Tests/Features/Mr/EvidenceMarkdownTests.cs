using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Features.Mr;

namespace AutoPilot.Tests.Features.Mr;

public class EvidenceMarkdownTests
{
    private static ConditionEvidence Ev(string id, string repo, bool passed) =>
        new(id, repo, $"{id} text with a | pipe", "dotnet test", passed, passed ? 0 : 1, 42, "abcdef1234567890", false, "/log", "0123456789abcdef", "");

    private static readonly Run Run = new(
        "run-1", "PRD-1", "Users", "/prd.md", "feedfacecafebeef", 3, "autopilot/PRD-1/run-1", "copilot", "now",
        [new RunRepo("api", "/a", "/wa", "main"), new RunRepo("web", "/w", "/ww", "main")], 2, []);

    private static readonly IReadOnlyList<RoundEvidence> Rounds =
    [
        new(1, "s", "f", "h", false, [Ev("C1", "api", true), Ev("C2", "web", false)], new Dictionary<string, string> { ["api"] = "abcdef1234567890" }),
        new(2, "s", "f", "h", true, [Ev("C1", "api", true), Ev("C2", "web", true)], new Dictionary<string, string> { ["api"] = "abcdef1234567890" }),
    ];

    [Fact]
    public void Passed_in_round_is_start_of_final_green_streak()
    {
        Assert.Equal(1, EvidenceMarkdown.PassedInRound("C1", Rounds));
        Assert.Equal(2, EvidenceMarkdown.PassedInRound("C2", Rounds));
    }

    [Fact]
    public void Render_splits_own_and_other_conditions_and_shows_history()
    {
        var md = EvidenceMarkdown.Render(Run, Rounds, "api", [new RunMr("web", "https://x/-/merge_requests/9")], [],
            new AuditVerification(true, "1111222233334444", 7, null), "PRDs/PRD-1.md");

        Assert.Contains("### Conditions for this repo (api)", md);
        Assert.Contains("| **C1** C1 text with a \\| pipe | pass | round 1 |", md);
        Assert.Contains("### Conditions in other repos of this run", md);
        Assert.Contains("| **C2** C2 text with a \\| pipe | web | pass | round 2 |", md);
        Assert.Contains("- Round 1: 1 of 2 passed. Failed: C2", md);
        Assert.Contains("- web: https://x/-/merge_requests/9", md);
        Assert.Contains("hash chain valid, 7 entries", md);
        Assert.Contains("`PRDs/PRD-1.md` sha256 `feedfacecafe`", md);
    }
}
