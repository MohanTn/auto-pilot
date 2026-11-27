namespace AutoPilot.Cli.Infrastructure;

public sealed record MrRequest(string WorktreePath, string SourceBranch, string TargetBranch, string Title, string Description);
