using AutoPilot.Cli.Domain.Runs;

namespace AutoPilot.Cli.Infrastructure;

public interface IAuditLog
{
    AuditEntry Append(string runDir, string evt, string actor, string message, IReadOnlyDictionary<string, string>? data = null);

    IReadOnlyList<AuditEntry> Read(string runDir);

    AuditVerification Verify(string runDir);
}
