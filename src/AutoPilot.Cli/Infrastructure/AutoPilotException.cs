namespace AutoPilot.Cli.Infrastructure;

/// <summary>A user-facing refusal or failure. The CLI prints the message and exits with <c>ExitCodes.Refused</c>.</summary>
public sealed class AutoPilotException(string message) : Exception(message);
