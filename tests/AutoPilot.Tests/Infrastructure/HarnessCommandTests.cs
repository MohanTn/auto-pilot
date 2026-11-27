using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Tests.Infrastructure;

public class HarnessCommandTests
{
    private static readonly HarnessProfile Copilot = new("copilot", ["-i", "{prompt}"], ["-p", "{prompt}", "--allow-all-tools"]);

    [Fact]
    public void Interactive_inherits_terminal_and_fills_prompt()
    {
        var spec = HarnessCommand.Interactive(Copilot, "do it", "/home", new Dictionary<string, string> { ["AUTOPILOT_RUN"] = "r1" });

        Assert.True(spec.Interactive);
        Assert.Equal("copilot", spec.FileName);
        Assert.Equal(["-i", "do it"], spec.Args);
        Assert.Equal("/home", spec.WorkingDirectory);
        Assert.Equal("r1", spec.Environment?["AUTOPILOT_RUN"]);
    }

    [Fact]
    public void Headless_captures_output_and_keeps_extra_flags()
    {
        var spec = HarnessCommand.Headless(Copilot, "task", "/wt/api", new Dictionary<string, string>());

        Assert.False(spec.Interactive);
        Assert.Equal(["-p", "task", "--allow-all-tools"], spec.Args);
        Assert.Equal("/wt/api", spec.WorkingDirectory);
    }
}
