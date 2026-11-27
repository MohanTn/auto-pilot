namespace AutoPilot.Cli.Infrastructure;

public sealed record AutoPilotConfig(
    string Home,
    string Harness,
    string? HarnessPath,
    string WorktreeRoot,
    IReadOnlyList<string> Shell,
    TimeSpan CheckTimeout,
    IReadOnlyDictionary<string, HarnessProfile> Profiles)
{
    public HarnessProfile Profile(string? harness = null)
    {
        var name = harness ?? Harness;
        if (!Profiles.TryGetValue(name, out var profile))
        {
            throw new AutoPilotException($"unknown harness '{name}'. Known: {string.Join(", ", Profiles.Keys)}");
        }

        return HarnessPath is null || harness is not null && harness != Harness
            ? profile
            : profile with { Executable = HarnessPath };
    }
}
