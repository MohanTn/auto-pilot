using System.Text;
using AutoPilot.Cli.Domain.Runs;

namespace AutoPilot.Cli.Features.Mr;

/// <summary>Builds the MR description a human reviewer reads: conditions, evidence, round history, human answers.</summary>
public static class EvidenceMarkdown
{
    public static readonly string[] NoteEvents = ["human.answer", "assumption", "decision"];

    public static string Render(
        Run run,
        IReadOnlyList<RoundEvidence> rounds,
        string repo,
        IReadOnlyList<RunMr> siblings,
        IReadOnlyList<AuditEntry> notes,
        AuditVerification audit,
        string prdDisplayPath)
    {
        var last = rounds[^1];
        var sb = new StringBuilder();
        sb.AppendLine($"## Autopilot evidence: {run.PrdId} {run.PrdTitle}");
        sb.AppendLine();
        sb.AppendLine("Every status below comes from `autopilot verify` running the PRD's frozen check commands and reading their exit codes. No status was reported by an agent.");
        sb.AppendLine();
        sb.AppendLine("| | |");
        sb.AppendLine("|---|---|");
        sb.AppendLine($"| PRD | `{prdDisplayPath}` sha256 `{RunContext.Short(run.PrdHash)}` (frozen) |");
        sb.AppendLine($"| Run | `{run.RunId}`, harness `{run.Harness}` |");
        sb.AppendLine($"| Rounds | {last.Round} of max {run.MaxRounds} |");
        sb.AppendLine($"| Verified commit | `{RunContext.Short(last.RepoHeads.GetValueOrDefault(repo, "?"))}` on `{run.Branch}` |");
        sb.AppendLine($"| Audit | {(audit.Valid ? "hash chain valid" : "**hash chain BROKEN**")}, {audit.Entries} entries, head `{RunContext.Short(audit.HeadHash)}` |");
        sb.AppendLine();

        var own = last.Conditions.Where(c => c.Repo == repo).ToList();
        var other = last.Conditions.Where(c => c.Repo != repo).ToList();

        sb.AppendLine($"### Conditions for this repo ({repo})");
        sb.AppendLine();
        if (own.Count == 0)
        {
            sb.AppendLine("No condition is owned by this repo. It changes in support of the conditions below.");
        }
        else
        {
            AppendTable(sb, own, rounds, withRepo: false);
        }

        if (other.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("### Conditions in other repos of this run");
            sb.AppendLine();
            AppendTable(sb, other, rounds, withRepo: true);
        }

        sb.AppendLine();
        sb.AppendLine("### Round history");
        sb.AppendLine();
        foreach (var r in rounds)
        {
            var failed = r.Conditions.Where(c => !c.Passed).Select(c => c.Id).ToList();
            var passed = r.Conditions.Count - failed.Count;
            sb.AppendLine(failed.Count == 0
                ? $"- Round {r.Round}: {passed} of {r.Conditions.Count} passed"
                : $"- Round {r.Round}: {passed} of {r.Conditions.Count} passed. Failed: {string.Join(", ", failed)}");
        }

        sb.AppendLine();
        sb.AppendLine("### Human answers, assumptions and decisions");
        sb.AppendLine();
        if (notes.Count == 0)
        {
            sb.AppendLine("- None recorded");
        }

        foreach (var n in notes)
        {
            sb.AppendLine($"- `{n.Event}` ({n.Ts[..Math.Min(16, n.Ts.Length)]}): {n.Message}");
        }

        sb.AppendLine();
        sb.AppendLine("### Related MRs in this run");
        sb.AppendLine();
        var related = siblings.Where(s => s.Repo != repo).ToList();
        if (related.Count == 0)
        {
            sb.AppendLine(run.Repos.Count > 1 ? "- Pending, links are added after all MRs are opened" : "- None, single repo run");
        }

        foreach (var s in related)
        {
            sb.AppendLine($"- {s.Repo}: {s.Url}");
        }

        sb.AppendLine();
        sb.AppendLine("### Reviewer checklist");
        sb.AppendLine();
        sb.AppendLine("- [ ] Each condition's check really tests what the condition says");
        sb.AppendLine("- [ ] Test changes in this diff do not weaken existing checks");
        sb.AppendLine("- [ ] Assumptions above are acceptable");
        sb.AppendLine();
        sb.AppendLine($"_Logs and evidence.json for every round are kept in the autopilot run directory `runs/{run.PrdId}/{run.RunId}/`._");
        return sb.ToString();
    }

    /// <summary>The first round of the final unbroken run of passes, so a reviewer sees when a condition became green.</summary>
    public static int PassedInRound(string conditionId, IReadOnlyList<RoundEvidence> rounds)
    {
        var passedIn = rounds[^1].Round;
        for (var i = rounds.Count - 1; i >= 0; i--)
        {
            var c = rounds[i].Conditions.FirstOrDefault(x => x.Id == conditionId);
            if (c is null || !c.Passed)
            {
                break;
            }

            passedIn = rounds[i].Round;
        }

        return passedIn;
    }

    private static void AppendTable(StringBuilder sb, IReadOnlyList<ConditionEvidence> rows, IReadOnlyList<RoundEvidence> rounds, bool withRepo)
    {
        sb.AppendLine(withRepo
            ? "| Condition | Repo | Status | Passed in | Check | Exit | Time | Log sha256 |"
            : "| Condition | Status | Passed in | Check | Exit | Time | Log sha256 |");
        sb.AppendLine(withRepo ? "|---|---|---|---|---|---|---|---|" : "|---|---|---|---|---|---|---|");
        foreach (var c in rows)
        {
            var status = c.Passed ? "pass" : "**fail**";
            var cells = new List<string> { $"**{c.Id}** {Escape(c.Text)}" };
            if (withRepo)
            {
                cells.Add(c.Repo);
            }

            cells.AddRange(
            [
                status,
                c.Passed ? $"round {PassedInRound(c.Id, rounds)}" : "-",
                $"`{Escape(c.Check)}`",
                c.ExitCode.ToString(),
                $"{c.DurationMs} ms",
                $"`{RunContext.Short(c.LogSha256)}`",
            ]);
            sb.AppendLine("| " + string.Join(" | ", cells) + " |");
        }
    }

    private static string Escape(string text) => text.Replace("|", "\\|").Replace("\n", " ");
}
