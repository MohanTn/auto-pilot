using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Tests.Fakes;

public sealed class FakeGitClient : IGitClient
{
    public bool PrdCommitted { get; set; } = true;

    public Dictionary<string, string> Heads { get; } = new();

    public HashSet<string> DirtyPaths { get; } = [];

    public List<(string Repo, string Worktree, string Branch, string Base)> Worktrees { get; } = [];

    public List<string> Pushed { get; } = [];

    public Task<bool> IsRepositoryAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Directory.Exists(path));

    public Task<bool> IsCommittedAndCleanAsync(string filePath, CancellationToken cancellationToken) => Task.FromResult(PrdCommitted);

    public Task AddWorktreeAsync(string repoPath, string worktreePath, string branch, string baseRef, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(worktreePath);
        Worktrees.Add((repoPath, worktreePath, branch, baseRef));
        return Task.CompletedTask;
    }

    public Task<string> HeadAsync(string worktreePath, CancellationToken cancellationToken) =>
        Task.FromResult(Heads.GetValueOrDefault(worktreePath, "aaaaaaaaaaaaaaaaaaaa"));

    public Task<bool> IsDirtyAsync(string worktreePath, CancellationToken cancellationToken) => Task.FromResult(DirtyPaths.Contains(worktreePath));

    public Task<bool> HasCommitsAheadAsync(string worktreePath, string baseRef, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task PushAsync(string worktreePath, string branch, CancellationToken cancellationToken)
    {
        Pushed.Add(worktreePath);
        return Task.CompletedTask;
    }
}
