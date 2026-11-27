namespace AutoPilot.Cli.Infrastructure;

public sealed class GitClient(IProcessRunner runner) : IGitClient
{
    private readonly IProcessRunner _runner = runner;

    public async Task<bool> IsRepositoryAsync(string path, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(path))
        {
            return false;
        }

        var result = await GitAsync(path, cancellationToken, "rev-parse", "--is-inside-work-tree");
        return result.ExitCode == 0;
    }

    public async Task<bool> IsCommittedAndCleanAsync(string filePath, CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(filePath) ?? ".";
        var name = Path.GetFileName(filePath);
        var tracked = await GitAsync(dir, cancellationToken, "ls-files", "--error-unmatch", "--", name);
        if (tracked.ExitCode != 0)
        {
            return false;
        }

        var status = await GitAsync(dir, cancellationToken, "status", "--porcelain", "--", name);
        return status.ExitCode == 0 && string.IsNullOrWhiteSpace(status.Output);
    }

    public async Task AddWorktreeAsync(string repoPath, string worktreePath, string branch, string baseRef, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(worktreePath) ?? worktreePath);
        await MustAsync(repoPath, cancellationToken, "worktree", "add", "-b", branch, worktreePath, baseRef);
    }

    public async Task<string> HeadAsync(string worktreePath, CancellationToken cancellationToken) =>
        (await MustAsync(worktreePath, cancellationToken, "rev-parse", "HEAD")).Trim();

    public async Task<bool> IsDirtyAsync(string worktreePath, CancellationToken cancellationToken) =>
        !string.IsNullOrWhiteSpace(await MustAsync(worktreePath, cancellationToken, "status", "--porcelain"));

    public async Task<bool> HasCommitsAheadAsync(string worktreePath, string baseRef, CancellationToken cancellationToken)
    {
        var count = await MustAsync(worktreePath, cancellationToken, "rev-list", "--count", $"{baseRef}..HEAD");
        return int.TryParse(count.Trim(), out var n) && n > 0;
    }

    public async Task PushAsync(string worktreePath, string branch, CancellationToken cancellationToken) =>
        await MustAsync(worktreePath, cancellationToken, "push", "-u", "origin", branch);

    private async Task<string> MustAsync(string dir, CancellationToken cancellationToken, params string[] args)
    {
        var result = await GitAsync(dir, cancellationToken, args);
        if (result.ExitCode != 0)
        {
            throw new AutoPilotException($"git {string.Join(' ', args)} failed in {dir}: {result.Output.Trim()}");
        }

        return result.Output;
    }

    private Task<ProcessResult> GitAsync(string dir, CancellationToken cancellationToken, params string[] args) =>
        _runner.RunAsync(new ProcessSpec("git", ["-C", dir, .. args]), cancellationToken);
}
