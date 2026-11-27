using AutoPilot.Cli.Domain.Prds;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.Lint;

public sealed class LintHandler(PrdParser parser, IGitClient git, TextWriter output)
{
    private readonly PrdParser _parser = parser;
    private readonly IGitClient _git = git;
    private readonly TextWriter _output = output;

    public async Task<int> HandleAsync(LintRequest request, CancellationToken cancellationToken)
    {
        var prd = _parser.Parse(request.PrdPath);
        var issues = await CollectIssuesAsync(prd, cancellationToken);
        Report(prd, issues);
        return issues.Count == 0 ? ExitCodes.Ok : ExitCodes.Failed;
    }

    /// <summary>Linter rules plus checks that need the machine: every repo path must be a git repository.</summary>
    public async Task<IReadOnlyList<LintIssue>> CollectIssuesAsync(Prd prd, CancellationToken cancellationToken)
    {
        var issues = PrdLinter.Lint(prd).ToList();
        foreach (var repo in prd.Repos.Where(r => r.Path.Length > 0))
        {
            if (!await _git.IsRepositoryAsync(repo.Path, cancellationToken))
            {
                issues.Add(new LintIssue($"repo {repo.Name}", $"{repo.Path} is not a git repository on this machine"));
            }
        }

        return issues;
    }

    public void Report(Prd prd, IReadOnlyList<LintIssue> issues)
    {
        foreach (var c in prd.Conditions.Where(c => issues.All(i => i.Where != c.Id)))
        {
            _output.WriteLine($"ok    {c.Id} [{c.Repo}] check: {c.Check}");
        }

        foreach (var issue in issues)
        {
            _output.WriteLine($"error {issue.Where}: {issue.Message}");
        }

        _output.WriteLine(issues.Count == 0
            ? $"Lint passed: {prd.Conditions.Count} conditions across {prd.Repos.Count} repos have a check"
            : $"Lint failed: {issues.Count} issue(s)");
    }
}
