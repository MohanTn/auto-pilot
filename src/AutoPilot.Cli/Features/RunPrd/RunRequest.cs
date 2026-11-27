namespace AutoPilot.Cli.Features.RunPrd;

public sealed record RunRequest(string PrdPath, string? Harness, bool NoLaunch);
