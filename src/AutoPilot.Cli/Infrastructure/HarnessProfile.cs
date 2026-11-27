namespace AutoPilot.Cli.Infrastructure;

/// <summary>
/// How to start a harness. Argument templates may contain {prompt}, replaced with the generated prompt.
/// </summary>
public sealed record HarnessProfile(string Executable, IReadOnlyList<string> Interactive, IReadOnlyList<string> Headless);
