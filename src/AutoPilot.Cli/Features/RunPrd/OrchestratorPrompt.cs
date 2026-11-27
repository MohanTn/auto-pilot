using System.Text;
using AutoPilot.Cli.Domain.Prds;
using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features.RunPrd;

/// <summary>Renders Templates/ORCHESTRATOR.md, the instructions the interactive harness follows.</summary>
public static class OrchestratorPrompt
{
    public const string FileName = "ORCHESTRATOR.md";

    public static string Render(Run run, Prd prd, string runDir, string selfCommand)
    {
        using var stream = typeof(OrchestratorPrompt).Assembly.GetManifestResourceStream("AutoPilot.Cli.Templates.ORCHESTRATOR.md")
            ?? throw new AutoPilotException("ORCHESTRATOR.md template is missing from the build");
        var template = new StreamReader(stream).ReadToEnd();

        var repos = new StringBuilder();
        foreach (var r in run.Repos)
        {
            repos.AppendLine($"- `{r.Name}`: worktree `{r.WorktreePath}` (from `{r.SourcePath}`, base `{r.Base}`)");
        }

        var conditions = new StringBuilder();
        foreach (var c in prd.Conditions)
        {
            conditions.AppendLine($"- **{c.Id}** [{c.Repo}] {c.Text}  ");
            conditions.AppendLine($"  check: `{c.Check}`");
        }

        return template
            .Replace("{{RUN_ID}}", run.RunId)
            .Replace("{{PRD_ID}}", prd.Id)
            .Replace("{{PRD_TITLE}}", prd.Title)
            .Replace("{{PRD_PATH}}", prd.FilePath)
            .Replace("{{PRD_HASH}}", prd.Hash)
            .Replace("{{RUN_DIR}}", runDir)
            .Replace("{{MAX_ROUNDS}}", run.MaxRounds.ToString())
            .Replace("{{BRANCH}}", run.Branch)
            .Replace("{{AP}}", selfCommand)
            .Replace("{{REPOS}}", repos.ToString().TrimEnd())
            .Replace("{{CONDITIONS}}", conditions.ToString().TrimEnd());
    }

    public static string LaunchPrompt(string orchestratorFile, string runId) =>
        $"You are the autopilot orchestrator for run {runId}. Read {orchestratorFile} now and follow it exactly.";
}
