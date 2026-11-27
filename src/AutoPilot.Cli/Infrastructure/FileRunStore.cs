using System.Text.Json;
using AutoPilot.Cli.Domain.Runs;

namespace AutoPilot.Cli.Infrastructure;

/// <summary>Stores runs under {home}/runs/{prdId}/{runId}/ with run.json and rounds/{n}/evidence.json.</summary>
public sealed class FileRunStore(string home) : IRunStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly string _runsRoot = Path.Combine(home, "runs");

    public string RunDir(Run run) => Path.Combine(_runsRoot, run.PrdId, run.RunId);

    public string RoundDir(Run run, int round) => Path.Combine(RunDir(run), "rounds", round.ToString());

    public void Save(Run run)
    {
        Directory.CreateDirectory(RunDir(run));
        File.WriteAllText(Path.Combine(RunDir(run), "run.json"), JsonSerializer.Serialize(run, Json));
    }

    public Run Load(string runId)
    {
        var file = Directory.Exists(_runsRoot)
            ? Directory.GetDirectories(_runsRoot)
                .Select(prdDir => Path.Combine(prdDir, runId, "run.json"))
                .FirstOrDefault(File.Exists)
            : null;
        if (file is null)
        {
            throw new AutoPilotException($"run '{runId}' not found under {_runsRoot}");
        }

        return JsonSerializer.Deserialize<Run>(File.ReadAllText(file), Json)
            ?? throw new AutoPilotException($"{file} is empty");
    }

    public void SaveRound(Run run, RoundEvidence round)
    {
        var dir = RoundDir(run, round.Round);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "evidence.json"), JsonSerializer.Serialize(round, Json));
    }

    public RoundEvidence LoadRound(Run run, int round)
    {
        var file = Path.Combine(RoundDir(run, round), "evidence.json");
        if (!File.Exists(file))
        {
            throw new AutoPilotException($"no evidence for round {round} at {file}");
        }

        return JsonSerializer.Deserialize<RoundEvidence>(File.ReadAllText(file), Json)
            ?? throw new AutoPilotException($"{file} is empty");
    }
}
