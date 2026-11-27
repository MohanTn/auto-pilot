using System.Text.Json;

namespace AutoPilot.Cli.Infrastructure;

/// <summary>
/// Loads autopilot.json from the autopilot home and applies AUTOPILOT_* environment overrides.
/// Home is AUTOPILOT_HOME, else the nearest parent folder with autopilot.json, else the start folder.
/// </summary>
public static class AutoPilotConfigLoader
{
    public const string FileName = "autopilot.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static AutoPilotConfig Load(string startDir, Func<string, string?> env)
    {
        var home = env("AUTOPILOT_HOME") is { Length: > 0 } h ? Path.GetFullPath(h) : FindHome(startDir);
        var file = Path.Combine(home, FileName);
        var dto = File.Exists(file)
            ? JsonSerializer.Deserialize<ConfigDto>(File.ReadAllText(file), Json) ?? new ConfigDto()
            : new ConfigDto();

        var profiles = DefaultProfiles();
        foreach (var (name, p) in dto.Harnesses ?? [])
        {
            var fallback = profiles.GetValueOrDefault(name);
            profiles[name] = new HarnessProfile(
                p.Executable ?? fallback?.Executable ?? name,
                p.Interactive ?? fallback?.Interactive ?? ["{prompt}"],
                p.Headless ?? fallback?.Headless ?? ["-p", "{prompt}"]);
        }

        var shell = env("AUTOPILOT_SHELL") is { Length: > 0 } s
            ? s.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            : dto.Shell ?? DefaultShell();

        var worktreeRoot = env("AUTOPILOT_WORKTREE_ROOT") ?? dto.WorktreeRoot ?? "~/.autopilot/worktrees";

        return new AutoPilotConfig(
            home,
            env("AUTOPILOT_HARNESS") ?? dto.Harness ?? "copilot",
            env("AUTOPILOT_HARNESS_PATH") ?? dto.HarnessPath,
            PathUtil.Expand(worktreeRoot, home),
            shell,
            TimeSpan.FromMinutes(dto.CheckTimeoutMinutes ?? 15),
            profiles);
    }

    public static IReadOnlyList<string> DefaultShell() =>
        OperatingSystem.IsWindows() ? ["powershell", "-NoProfile", "-Command"] : ["bash", "-c"];

    private static Dictionary<string, HarnessProfile> DefaultProfiles() => new()
    {
        ["copilot"] = new HarnessProfile("copilot", ["-i", "{prompt}"], ["-p", "{prompt}", "--allow-all-tools"]),
        ["pi"] = new HarnessProfile("pi", ["{prompt}"], ["-p", "{prompt}"]),
    };

    private static string FindHome(string startDir)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, FileName)))
            {
                return dir.FullName;
            }
        }

        return Path.GetFullPath(startDir);
    }

    private sealed class ConfigDto
    {
        public string? Harness { get; set; }

        public string? HarnessPath { get; set; }

        public string? WorktreeRoot { get; set; }

        public string[]? Shell { get; set; }

        public int? CheckTimeoutMinutes { get; set; }

        public Dictionary<string, ProfileDto>? Harnesses { get; set; }
    }

    private sealed class ProfileDto
    {
        public string? Executable { get; set; }

        public string[]? Interactive { get; set; }

        public string[]? Headless { get; set; }
    }
}
