namespace AutoPilot.Cli.Infrastructure;

/// <summary>
/// A process to start. <see cref="Interactive"/> hands the current terminal to the child (stdio inherited),
/// otherwise stdout and stderr are captured and stdin is closed.
/// </summary>
public sealed record ProcessSpec(
    string FileName,
    IReadOnlyList<string> Args,
    string? WorkingDirectory = null,
    bool Interactive = false,
    TimeSpan? Timeout = null,
    IReadOnlyDictionary<string, string>? Environment = null);
