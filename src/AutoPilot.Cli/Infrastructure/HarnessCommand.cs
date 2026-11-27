namespace AutoPilot.Cli.Infrastructure;

public static class HarnessCommand
{
    public static ProcessSpec Interactive(HarnessProfile profile, string prompt, string workingDirectory, IReadOnlyDictionary<string, string> environment) =>
        new(profile.Executable, Fill(profile.Interactive, prompt), workingDirectory, Interactive: true, Environment: environment);

    public static ProcessSpec Headless(HarnessProfile profile, string prompt, string workingDirectory, IReadOnlyDictionary<string, string> environment) =>
        new(profile.Executable, Fill(profile.Headless, prompt), workingDirectory, Environment: environment);

    private static List<string> Fill(IReadOnlyList<string> template, string prompt) =>
        template.Select(a => a.Replace("{prompt}", prompt, StringComparison.Ordinal)).ToList();
}
