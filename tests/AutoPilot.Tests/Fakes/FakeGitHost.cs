using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Tests.Fakes;

public sealed class FakeGitHost : IGitHost
{
    public List<MrRequest> Created { get; } = [];

    public Dictionary<string, string> Updated { get; } = new();

    public Task<string> CreateMrAsync(MrRequest request, CancellationToken cancellationToken)
    {
        Created.Add(request);
        return Task.FromResult($"https://gitlab.example/{Path.GetFileName(request.WorktreePath)}/-/merge_requests/{Created.Count}");
    }

    public Task UpdateDescriptionAsync(string worktreePath, string sourceBranch, string description, CancellationToken cancellationToken)
    {
        Updated[worktreePath] = description;
        return Task.CompletedTask;
    }
}
