namespace AutoPilot.Cli.Domain.Runs;

/// <summary>Result of running one condition's check, produced by the CLI, never by the model.</summary>
public sealed record ConditionEvidence(
    string Id,
    string Repo,
    string Text,
    string Check,
    bool Passed,
    int ExitCode,
    long DurationMs,
    string CommitSha,
    bool Dirty,
    string LogFile,
    string LogSha256,
    string OutputTail);
