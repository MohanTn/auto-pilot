namespace AutoPilot.Cli.Features;

/// <summary>Exit codes the orchestrator's until-loop branches on.</summary>
public static class ExitCodes
{
    public const int Ok = 0;

    /// <summary>Lint errors, or some conditions failed verification.</summary>
    public const int Failed = 1;

    /// <summary>Max verify rounds reached. Stop and ask a human.</summary>
    public const int MaxRounds = 2;

    /// <summary>Refused: PRD changed, run state invalid, or a precondition is not met.</summary>
    public const int Refused = 3;
}
