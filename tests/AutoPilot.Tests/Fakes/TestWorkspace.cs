using AutoPilot.Cli.Domain.Runs;
using AutoPilot.Cli.Infrastructure;

namespace AutoPilot.Tests.Fakes;

/// <summary>A temp autopilot home with two repo folders, a PRD file and a prepared run.</summary>
public sealed class TestWorkspace : IDisposable
{
    public const string PrdText = """
        ---
        id: PRD-1
        title: Users API and admin form
        maxRounds: 2
        repos:
          - { name: api, path: ./repos/api, base: main }
          - { name: web, path: ./repos/web }
        conditions:
          - { id: C1, repo: api, text: "POST /api/users returns 201 with the new id", check: "check-c1" }
          - { id: C2, repo: web, text: "The Users page shows the new row without a reload", check: "check-c2" }
        ---
        ## Goal
        Admins manage users.
        """;

    public TempDir Dir { get; } = new();

    public FakeProcessRunner Runner { get; } = new();

    public FakeGitClient Git { get; } = new();

    public FakeGitHost Host { get; } = new();

    public PrdParser Parser { get; } = new();

    public JsonlAuditLog Audit { get; } = new();

    public StringWriter Output { get; } = new();

    public string Home => Dir.Path;

    public string PrdPath { get; private set; } = string.Empty;

    public FileRunStore Store => new(Home);

    public AutoPilotConfig Config => AutoPilotConfigLoader.Load(Home, k => k == "AUTOPILOT_WORKTREE_ROOT" ? Path.Combine(Home, "wt") : null);

    public TestWorkspace()
    {
        Directory.CreateDirectory(Path.Combine(Home, "repos", "api"));
        Directory.CreateDirectory(Path.Combine(Home, "repos", "web"));
        PrdPath = Dir.Write("PRDs/PRD-1.md", PrdText);
    }

    /// <summary>Creates a run as RunHandler would, without the harness.</summary>
    public Run CreateRun()
    {
        var prd = Parser.Parse(PrdPath);
        var repos = prd.Repos
            .Select(r => new RunRepo(r.Name, r.Path, Path.Combine(Home, "wt", r.Name), r.Base))
            .ToList();
        foreach (var r in repos)
        {
            Directory.CreateDirectory(r.WorktreePath);
        }

        var run = new Run("run-1", prd.Id, prd.Title, prd.FilePath, prd.Hash, prd.MaxRounds, "autopilot/PRD-1/run-1", "copilot", "2026-01-01T00:00:00Z", repos, 0, []);
        Store.Save(run);
        Audit.Append(Store.RunDir(run), "run.started", "cli", "test run");
        return run;
    }

    public void Dispose() => Dir.Dispose();
}
