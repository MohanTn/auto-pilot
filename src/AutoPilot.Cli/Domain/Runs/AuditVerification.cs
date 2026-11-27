namespace AutoPilot.Cli.Domain.Runs;

public sealed record AuditVerification(bool Valid, string HeadHash, int Entries, int? BrokenAtLine);
