using AutoPilot.Cli.Domain.Prds;
using AutoPilot.Cli.Features.Lint;

namespace AutoPilot.Tests.Features.Lint;

public class PrdLinterTests
{
    private static Prd Make(params Condition[] conditions) =>
        new("PRD-1", "Title", 3, [new PrdRepo("api", "/src/api", "main")], conditions, "body", "/p.md", "hash");

    private static readonly Condition Good = new("C1", "api", "POST /api/users returns 201 with the new id", "dotnet test");

    [Fact]
    public void Testable_condition_passes()
    {
        Assert.Empty(PrdLinter.Lint(Make(Good)));
    }

    [Fact]
    public void Short_condition_is_rejected_as_not_testable()
    {
        var issues = PrdLinter.Lint(Make(Good with { Id = "C2", Text = "GET /api/users returns the users." }));

        Assert.Contains(issues, i => i.Where == "C2" && i.Message.Contains("too short"));
    }

    [Fact]
    public void Vague_wording_is_rejected()
    {
        var issues = PrdLinter.Lint(Make(Good with { Text = "The users page works properly for every admin user" }));

        Assert.Contains(issues, i => i.Message.Contains("'works'"));
        Assert.Contains(issues, i => i.Message.Contains("'properly'"));
    }

    [Fact]
    public void Missing_check_and_unknown_repo_are_rejected()
    {
        var issues = PrdLinter.Lint(Make(Good with { Repo = "mobile", Check = "" }));

        Assert.Contains(issues, i => i.Message.Contains("'mobile' is not listed"));
        Assert.Contains(issues, i => i.Message.StartsWith("check is missing"));
    }

    [Fact]
    public void Duplicate_condition_ids_are_rejected()
    {
        var issues = PrdLinter.Lint(Make(Good, Good));

        Assert.Contains(issues, i => i.Message == "duplicate condition id");
    }
}
