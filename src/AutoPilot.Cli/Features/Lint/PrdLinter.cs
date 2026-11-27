using System.Text.RegularExpressions;
using AutoPilot.Cli.Domain.Prds;

namespace AutoPilot.Cli.Features.Lint;

/// <summary>Structural and testability rules. Pure, no file system access.</summary>
public static partial class PrdLinter
{
    public const int MinConditionWords = 6;

    private static readonly string[] VaguePhrases =
    [
        "works", "properly", "correctly", "as expected", "appropriate", "user friendly", "user-friendly",
        "fast", "quickly", "intuitive", "seamless", "robust", "etc", "and so on", "should handle", "where needed",
    ];

    public static IReadOnlyList<LintIssue> Lint(Prd prd)
    {
        var issues = new List<LintIssue>();
        if (string.IsNullOrWhiteSpace(prd.Id))
        {
            issues.Add(new("id", "missing"));
        }

        if (string.IsNullOrWhiteSpace(prd.Title))
        {
            issues.Add(new("title", "missing"));
        }

        if (prd.MaxRounds is < 1 or > 10)
        {
            issues.Add(new("maxRounds", "must be between 1 and 10"));
        }

        if (prd.Repos.Count == 0)
        {
            issues.Add(new("repos", "at least one repo is required"));
        }

        foreach (var dup in prd.Repos.GroupBy(r => r.Name).Where(g => g.Count() > 1))
        {
            issues.Add(new($"repo {dup.Key}", "duplicate name"));
        }

        foreach (var repo in prd.Repos)
        {
            if (!RepoName().IsMatch(repo.Name))
            {
                issues.Add(new($"repo '{repo.Name}'", "name must be letters, digits, '-' or '_'"));
            }

            if (string.IsNullOrWhiteSpace(repo.Path))
            {
                issues.Add(new($"repo {repo.Name}", "path is missing"));
            }
        }

        if (prd.Conditions.Count == 0)
        {
            issues.Add(new("conditions", "at least one condition is required"));
        }

        foreach (var dup in prd.Conditions.GroupBy(c => c.Id).Where(g => g.Count() > 1))
        {
            issues.Add(new(dup.Key, "duplicate condition id"));
        }

        var repoNames = prd.Repos.Select(r => r.Name).ToHashSet();
        foreach (var c in prd.Conditions)
        {
            issues.AddRange(LintCondition(c, repoNames));
        }

        return issues;
    }

    private static IEnumerable<LintIssue> LintCondition(Condition c, HashSet<string> repoNames)
    {
        var where = string.IsNullOrWhiteSpace(c.Id) ? "condition" : c.Id;
        if (string.IsNullOrWhiteSpace(c.Id))
        {
            yield return new(where, "id is missing");
        }

        if (!repoNames.Contains(c.Repo))
        {
            yield return new(where, $"repo '{c.Repo}' is not listed under repos");
        }

        if (string.IsNullOrWhiteSpace(c.Check))
        {
            yield return new(where, "check is missing. Give the command whose exit code proves this condition");
        }

        var words = c.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (words < MinConditionWords)
        {
            yield return new(where, "too short to be testable. Say exactly what is returned or shown, and how a test would fail");
        }

        var lower = c.Text.ToLowerInvariant();
        foreach (var phrase in VaguePhrases.Where(p => Regex.IsMatch(lower, $@"\b{Regex.Escape(p)}\b")))
        {
            yield return new(where, $"vague wording '{phrase}'. Replace it with an observable result");
        }
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex RepoName();
}
