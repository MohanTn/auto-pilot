namespace AutoPilot.Cli.Domain.Runs;

/// <summary>One line of audit.jsonl. Hash covers every field plus PrevHash, forming a tamper evident chain.</summary>
public sealed record AuditEntry(
    string Ts,
    string Event,
    string Actor,
    string Message,
    IReadOnlyDictionary<string, string> Data,
    string PrevHash,
    string Hash);
