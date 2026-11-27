namespace AutoPilot.Cli.Domain.Prds;

/// <summary>A testable condition. <see cref="Check"/> is the shell command whose exit code decides pass or fail.</summary>
public sealed record Condition(string Id, string Repo, string Text, string Check);
