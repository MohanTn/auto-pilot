namespace AutoPilot.Cli.Features.Agent;

public sealed record AgentRequest(string RunId, string Repo, string TaskFile);
