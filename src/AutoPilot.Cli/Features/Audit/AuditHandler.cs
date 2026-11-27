using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.Audit;

public sealed class AuditHandler(IRunStore store, IAuditLog audit, TextWriter output)
{
    private readonly IRunStore _store = store;
    private readonly IAuditLog _audit = audit;
    private readonly TextWriter _output = output;

    public int Handle(AuditRequest request)
    {
        var run = _store.Load(request.RunId);
        var runDir = _store.RunDir(run);

        if (request.VerifyOnly)
        {
            var check = _audit.Verify(runDir);
            _output.WriteLine(check.Valid
                ? $"audit chain valid: {check.Entries} entries, head {check.HeadHash}"
                : $"audit chain BROKEN at line {check.BrokenAtLine}");
            return check.Valid ? ExitCodes.Ok : ExitCodes.Refused;
        }

        if (string.IsNullOrWhiteSpace(request.Event) || string.IsNullOrWhiteSpace(request.Message))
        {
            throw new AutoPilotException("audit needs --event and --msg, or --verify");
        }

        var entry = _audit.Append(runDir, request.Event, request.Actor, request.Message);
        _output.WriteLine($"recorded {entry.Event} ({RunContext.Short(entry.Hash)})");
        return ExitCodes.Ok;
    }
}
