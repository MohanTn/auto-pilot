namespace AutoPilot.Cli.Infrastructure;

public interface IGitHost
{
    /// <summary>Opens a merge request and returns its URL.</summary>
    Task<string> CreateMrAsync(MrRequest request, CancellationToken cancellationToken);

    Task UpdateDescriptionAsync(string worktreePath, string sourceBranch, string description, CancellationToken cancellationToken);
}
