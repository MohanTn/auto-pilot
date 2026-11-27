using System.Text.RegularExpressions;

namespace AutoPilot.Cli.Infrastructure;

/// <summary>GitLab through the glab CLI. Runs inside the worktree so glab picks up the project from the git remote.</summary>
public sealed partial class GlabGitHost(IProcessRunner runner) : IGitHost
{
    private readonly IProcessRunner _runner = runner;

    public async Task<string> CreateMrAsync(MrRequest request, CancellationToken cancellationToken)
    {
        var result = await _runner.RunAsync(
            new ProcessSpec(
                "glab",
                [
                    "mr", "create",
                    "--source-branch", request.SourceBranch,
                    "--target-branch", request.TargetBranch,
                    "--title", request.Title,
                    "--description", request.Description,
                    "--yes",
                ],
                request.WorktreePath),
            cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new AutoPilotException($"glab mr create failed in {request.WorktreePath}: {result.Output.Trim()}");
        }

        var url = UrlPattern().Matches(result.Output).LastOrDefault()?.Value;
        return url ?? throw new AutoPilotException($"glab mr create did not print an MR URL: {result.Output.Trim()}");
    }

    public async Task UpdateDescriptionAsync(string worktreePath, string sourceBranch, string description, CancellationToken cancellationToken)
    {
        var result = await _runner.RunAsync(
            new ProcessSpec("glab", ["mr", "update", sourceBranch, "--description", description], worktreePath),
            cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new AutoPilotException($"glab mr update failed in {worktreePath}: {result.Output.Trim()}");
        }
    }

    [GeneratedRegex(@"https?://\S+/-/merge_requests/\d+")]
    private static partial Regex UrlPattern();
}
