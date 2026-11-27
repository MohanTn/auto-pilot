using AutoPilot.Cli.Domain.Prds;
using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Cli.Features;

/// <summary>Loads a run and its PRD, refusing when the PRD no longer matches the hash frozen at run start.</summary>
public static class RunContext
{
    public static (Run Run, Prd Prd) LoadFrozen(IRunStore store, PrdParser parser, string runId)
    {
        var run = store.Load(runId);
        var prd = parser.Parse(run.PrdPath);
        if (prd.Hash != run.PrdHash)
        {
            throw new AutoPilotException(
                $"PRD {run.PrdPath} changed since the run started (frozen {Short(run.PrdHash)}, now {Short(prd.Hash)}). Start a new run.");
        }

        return (run, prd);
    }

    public static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
}
