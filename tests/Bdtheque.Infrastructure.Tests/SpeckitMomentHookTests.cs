using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// .claude/hooks/Show-SpeckitMoment.ps1 as Claude Code runs it before a command, with a small table of moments: the
/// concepts of the moment the agent has not read in their version on the disk are recalled, each with the condition under
/// which it is to read (AGENTS.md, table of moments), without which every session would read concepts its pull request
/// does not need.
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
        // The whole folder of the hooks: whichever modules they come to share, they load them from it.
        var hooks = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, ".claude", "hooks"));
        foreach (var file in hooks.Append(Path.Combine(RepositoryFiles.Root, "scripts", "DocumentationMap.psm1")))
        {
            var copy = Path.Combine(_root, Path.GetRelativePath(RepositoryFiles.Root, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        Directory.CreateDirectory(Path.Combine(_root, ".speckit"));
        foreach (var concept in new[] { "commit", "regle", "rendu", "lien" })
            File.WriteAllText(Path.Combine(_root, ".speckit", $"{concept}.md"), $"# {concept}");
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

    // Only what is left to read is worth its tokens: a concept read in its current version is never named again.
    [Fact]
    public async Task Moment_LeavesOutTheConceptsReadInTheirCurrentVersion_AndIsSilentOnceAllAre()
    {
        const string merge = """{ "tool_name": "Bash", "tool_input": { "command": "gh pr merge 12" } }""";
        await ReadAsync("regle");
        await ReadAsync("rendu");
        File.AppendAllText(Path.Combine(_root, ".speckit", "regle.md"), " modifiée");

        Assert.EndsWith("- Fusionner : .speckit/regle.md, .speckit/lien.md", await RunAsync(merge), StringComparison.Ordinal);

        await ReadAsync("regle");
        await ReadAsync("lien");
        Assert.Null(await RunAsync(merge));
    }

    // A text that names a command, a page of documentation for instance, is not that command.
    [Fact]
    public async Task CommandNamedInATextGivenToAnother_RecallsNothing() =>
        Assert.Null(await RunAsync("""{ "tool_name": "Bash", "tool_input": { "command": "cat > notes.md <<-'EOF'\ngit commit -m x\n\tEOF\nls" } }"""));

    [Fact]
    public async Task CommandOutsideEveryMoment_RecallsNothing() =>
        Assert.Null(await RunAsync("""{ "tool_name": "Bash", "tool_input": { "command": "gh pr view 12" } }"""));

    // The readings are recorded by the hook that sees them (DocumentationReadHookTests).
    private Task<string?> ReadAsync(string concept)
    {
        var path = Path.Combine(_root, ".speckit", $"{concept}.md");
        var response = new { file = new { filePath = path, content = File.ReadAllText(path), numLines = 1, startLine = 1, totalLines = 1 } };
        return RunAsync(
            JsonSerializer.Serialize(new { tool_name = "Read", tool_input = new { file_path = path }, tool_response = response }),
            "Confirm-DocumentationRead.ps1", "PostToolUse");
    }

    // The context the hook adds, null when it writes nothing.
    private async Task<string?> RunAsync(string payload, string hook = "Show-SpeckitMoment.ps1", string hookEvent = "PreToolUse")
    {
        var complete = JsonNode.Parse(payload)!.AsObject();
        complete["hook_event_name"] = hookEvent;
        complete["scratchpad_dir"] = Path.Combine(_root, "scratchpad");
        var result = await Processes.PowerShellAsync(
            Path.Combine(_root, ".claude", "hooks", hook), [], _root, TimeSpan.FromMinutes(1),
            standardInput: complete.ToJsonString());

        Assert.True(result.Succeeded, result.Output);
        return string.IsNullOrWhiteSpace(result.Output)
            ? null
            : JsonDocument.Parse(result.Output).RootElement.GetProperty("hookSpecificOutput").GetProperty("additionalContext").GetString();
    }
}
