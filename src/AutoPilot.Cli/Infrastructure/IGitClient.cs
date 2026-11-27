namespace AutoPilot.Cli.Infrastructure;

public interface IGitClient
{
    Task<bool> IsRepositoryAsync(string path, CancellationToken cancellationToken);

    /// <summary>True when the file is tracked and has no uncommitted changes. This is how a PRD counts as frozen.</summary>
    Task<bool> IsCommittedAndCleanAsync(string filePath, CancellationToken cancellationToken);

    Task AddWorktreeAsync(string repoPath, string worktreePath, string branch, string baseRef, CancellationToken cancellationToken);

    Task<string> HeadAsync(string worktreePath, CancellationToken cancellationToken);

    Task<bool> IsDirtyAsync(string worktreePath, CancellationToken cancellationToken);

    Task<bool> HasCommitsAheadAsync(string worktreePath, string baseRef, CancellationToken cancellationToken);

    Task PushAsync(string worktreePath, string branch, CancellationToken cancellationToken);
}
