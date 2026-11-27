namespace AutoPilot.Cli.Domain.Runs;

public sealed record RoundEvidence(
    int Round,
    string StartedAt,
    string FinishedAt,
    string PrdHash,
    bool AllPassed,
    IReadOnlyList<ConditionEvidence> Conditions,
    IReadOnlyDictionary<string, string> RepoHeads);
