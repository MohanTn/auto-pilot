namespace AutoPilot.Cli.Features.Audit;

/// <summary>Append an event, or with <see cref="VerifyOnly"/> check the hash chain.</summary>
public sealed record AuditRequest(string RunId, string? Event, string? Message, string Actor, bool VerifyOnly);
