namespace AutoPilot.Cli.Domain.Runs;

public sealed record RunRepo(string Name, string SourcePath, string WorktreePath, string Base);
