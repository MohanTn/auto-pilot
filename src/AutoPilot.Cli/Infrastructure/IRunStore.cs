using AutoPilot.Cli.Domain.Runs;

namespace AutoPilot.Cli.Infrastructure;

public interface IRunStore
{
    string RunDir(Run run);

    void Save(Run run);

    Run Load(string runId);

    void SaveRound(Run run, RoundEvidence round);

    RoundEvidence LoadRound(Run run, int round);

    string RoundDir(Run run, int round);
}
