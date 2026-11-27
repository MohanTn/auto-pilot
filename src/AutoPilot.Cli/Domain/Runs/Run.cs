namespace AutoPilot.Cli.Domain.Runs;

/// <summary>State of one autopilot run, stored as run.json in the run directory.</summary>
public sealed record Run(
    string RunId,
    string PrdId,
    string PrdTitle,
    string PrdPath,
    string PrdHash,
    int MaxRounds,
    string Branch,
    string Harness,
    string CreatedAt,
    IReadOnlyList<RunRepo> Repos,
    int Round,
    IReadOnlyList<RunMr> Mrs);
