namespace AutoPilot.Cli.Features.Lint;

public sealed record LintIssue(string Where, string Message);
