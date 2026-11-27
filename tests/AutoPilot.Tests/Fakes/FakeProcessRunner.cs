using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Tests.Fakes;

/// <summary>Returns exit codes keyed by the last argument (the check command or prompt). Unknown commands exit 0.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public Dictionary<string, int> ExitCodes { get; } = new();

    public List<ProcessSpec> Calls { get; } = [];

    public Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Calls.Add(spec);
        var key = spec.Args.Count > 0 ? spec.Args[^1] : spec.FileName;
        var code = ExitCodes.GetValueOrDefault(key, 0);
        return Task.FromResult(new ProcessResult(code, $"ran {key}\nexit {code}"));
    }
}
