namespace AutoPilot.Cli.Infrastructure;

public static class PathUtil
{
    /// <summary>Expands a leading <c>~</c> and resolves relative paths against <paramref name="baseDir"/>.</summary>
    public static string Expand(string path, string baseDir)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (path == "~")
        {
            return home;
        }

        if (path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
        {
            path = Path.Combine(home, path[2..]);
        }

        return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path));
    }
}
