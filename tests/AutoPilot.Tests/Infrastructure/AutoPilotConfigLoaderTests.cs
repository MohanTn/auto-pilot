using AutoPilot.Cli.Infrastructure;
using AutoPilot.Tests.Fakes;

namespace AutoPilot.Tests.Infrastructure;

public class AutoPilotConfigLoaderTests
{
    [Fact]
    public void Defaults_without_config_file()
    {
        using var dir = new TempDir();

        var config = AutoPilotConfigLoader.Load(dir.Path, _ => null);

        Assert.Equal(dir.Path, config.Home);
        Assert.Equal("copilot", config.Harness);
        Assert.Equal(["-i", "{prompt}"], config.Profile().Interactive);
        Assert.Equal(AutoPilotConfigLoader.DefaultShell(), config.Shell);
    }

    [Fact]
    public void Home_is_found_from_a_subfolder_and_file_values_apply()
    {
        using var dir = new TempDir();
        dir.Write("autopilot.json", """{ "harness": "pi", "worktreeRoot": "wt", "harnesses": { "pi": { "headless": ["--print", "{prompt}"] } } }""");
        var sub = Path.Combine(dir.Path, "PRDs");
        Directory.CreateDirectory(sub);

        var config = AutoPilotConfigLoader.Load(sub, _ => null);

        Assert.Equal(dir.Path, config.Home);
        Assert.Equal("pi", config.Harness);
        Assert.Equal(Path.Combine(dir.Path, "wt"), config.WorktreeRoot);
        Assert.Equal(["--print", "{prompt}"], config.Profile().Headless);
        Assert.Equal(["{prompt}"], config.Profile().Interactive);
    }

    [Fact]
    public void Environment_overrides_file()
    {
        using var dir = new TempDir();
        dir.Write("autopilot.json", """{ "harness": "pi" }""");
        var env = new Dictionary<string, string>
        {
            ["AUTOPILOT_HARNESS"] = "copilot",
            ["AUTOPILOT_HARNESS_PATH"] = "/opt/copilot",
            ["AUTOPILOT_SHELL"] = "zsh -c",
        };

        var config = AutoPilotConfigLoader.Load(dir.Path, k => env.GetValueOrDefault(k));

        Assert.Equal("copilot", config.Harness);
        Assert.Equal("/opt/copilot", config.Profile().Executable);
        Assert.Equal("pi", config.Profile("pi").Executable);
        Assert.Equal(["zsh", "-c"], config.Shell);
    }

    [Fact]
    public void Unknown_harness_is_refused()
    {
        using var dir = new TempDir();

        Assert.Throws<AutoPilotException>(() => AutoPilotConfigLoader.Load(dir.Path, _ => null).Profile("cursor"));
    }
}
