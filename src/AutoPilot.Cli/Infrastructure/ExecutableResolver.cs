namespace AutoPilot.Cli.Infrastructure;

/// <summary>
/// On Windows, CreateProcess only finds .exe files on PATH. npm shims such as copilot.cmd need the full path,
/// so bare names are resolved through PATH and PATHEXT. On Linux the name is returned unchanged.
/// </summary>
public static class ExecutableResolver
{
    public static string Resolve(string fileName)
    {
        if (!OperatingSystem.IsWindows() || Path.IsPathRooted(fileName) || Path.HasExtension(fileName))
        {
            return fileName;
        }

        var extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var dir in dirs)
        {
            foreach (var ext in extensions)
            {
                var candidate = Path.Combine(dir, fileName + ext);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return fileName;
    }
}
