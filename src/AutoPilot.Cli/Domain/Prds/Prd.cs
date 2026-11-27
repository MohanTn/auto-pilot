namespace AutoPilot.Cli.Domain.Prds;

/// <summary>A parsed PRD. Repo paths are already resolved to absolute paths.</summary>
public sealed record Prd(
    string Id,
    string Title,
    int MaxRounds,
    IReadOnlyList<PrdRepo> Repos,
    IReadOnlyList<Condition> Conditions,
    string Body,
    string FilePath,
    string Hash);
