using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// .claude/hooks/Show-SpeckitMoment.ps1 as Claude Code runs it before a command, with a small table of moments: the
/// concepts of the moment are recalled, each with the condition under which it is to read (AGENTS.md, table of moments),
/// without which every session would read concepts its pull request does not need.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class SpeckitMomentHookTests : IDisposable
{
    private const string Agents =
        """
        # Projet

        | Moment | Commandes | Concepts à lire |
        | --- | --- | --- |
        | Commiter | `git commit` | [`commit.md`](.speckit/commit.md) |
        | Fusionner | `gh pr merge`, `merge_pull_request` | [`regle.md`](.speckit/regle.md), [`rendu.md`](.speckit/rendu.md) (Pull Request qui modifie un rendu), [`lien.md`](.speckit/lien.md) |
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("bdtheque-moment-hook-").FullName;

    public SpeckitMomentHookTests()
    {
        var hooks = Directory.CreateDirectory(Path.Combine(_root, ".claude", "hooks")).FullName;
        File.Copy(Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Show-SpeckitMoment.ps1"), Path.Combine(hooks, "Show-SpeckitMoment.ps1"));
        File.WriteAllText(Path.Combine(_root, "AGENTS.md"), Agents);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("""{ "tool_name": "Bash", "tool_input": { "command": "cd /work && gh pr merge 12 --squash" } }""")]
    [InlineData("""{ "tool_name": "mcp__github__merge_pull_request", "tool_input": { "pullNumber": 12 } }""")]
    public async Task Moment_RecallsItsConceptsWithTheirConditions(string payload)
    {
        var context = await RunAsync(payload);

        Assert.EndsWith(
            "- Fusionner : .speckit/regle.md, .speckit/rendu.md (Pull Request qui modifie un rendu), .speckit/lien.md",
            context, StringComparison.Ordinal);
        Assert.DoesNotContain("commit.md", context, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CommandOutsideEveryMoment_RecallsNothing() =>
        Assert.Null(await RunAsync("""{ "tool_name": "Bash", "tool_input": { "command": "gh pr view 12" } }"""));

    // The context the hook adds, null when it writes nothing.
    private async Task<string?> RunAsync(string payload)
    {
        var result = await Processes.PowerShellAsync(
            Path.Combine(_root, ".claude", "hooks", "Show-SpeckitMoment.ps1"), [], _root, TimeSpan.FromMinutes(1),
            standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        return string.IsNullOrWhiteSpace(result.Output)
            ? null
            : JsonDocument.Parse(result.Output).RootElement.GetProperty("hookSpecificOutput").GetProperty("additionalContext").GetString();
    }
}
