using System.Text.Json.Nodes;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The net of .claude/hooks/Confirm-DocumentationRead.ps1 at a commit: the lock on the editing tools does not see a file
/// that a command of the shell changes, nor one written through GitHub.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DocumentationReadCommitTests : DocumentationReadHookFixture
{
    // Whatever the command stages or names: the net controls every change of the working copy.
    [Theory]
    [InlineData("git commit -m x")]
    [InlineData("git add -A && git commit -m x")]
    [InlineData("cat > message <<EOF\nx\nEOF\ngit commit -aF message")]
    [InlineData("git commit -m x src/App.cs")]
    [InlineData("git -c user.name=x commit --all -m x")]
    public async Task Commit_OfAFileChangedByACommand_IsRefused(string command)
    {
        File.AppendAllText(Full(Code), "// changed\n");
        await ReadAsync(Page);

        Assert.Equal($"À lire avant ce commit : {Concept}", await CommitRefusalAsync(command));

        await ReadAsync(Concept);
        Assert.Null(await CommitRefusalAsync(command));
    }

    // The commit takes what the index holds, which the file on the disk may no longer show.
    [Fact]
    public async Task Commit_OfAStagedChangeThatTheFileNoLongerHas_IsRefused()
    {
        var original = File.ReadAllText(Full(Code));
        File.AppendAllText(Full(Code), "// changed\n");
        await Git.GitAsync("add", "--all");
        File.WriteAllText(Full(Code), original);
        Git.Write("README.md", "# Projet modifié\n");

        Assert.NotNull(await CommitRefusalAsync("git add README.md && git commit -m x"));
    }

    [Fact]
    public async Task Commit_OfAFileACommandCreated_IsRefused()
    {
        Git.Write("src/New.cs", "class New;\n");

        Assert.Equal($"À lire avant ce commit : {Concept}", await CommitRefusalAsync("git add src && git commit -m x"));
    }

    [Theory]
    [InlineData("git -C {0} commit -am x")]
    [InlineData("cd \"{0}\" && git commit -am x")]
    public async Task Commit_OfTheWorkingCopyTheCommandNames_IsRefused(string command)
    {
        File.AppendAllText(Full(Code), "// changed\n");

        Assert.NotNull(await CommitRefusalAsync(string.Format(null, command, Git.Root), Scratchpad));
    }

    // The lock already controlled the change, by whichever agent made it: the net only catches what the lock cannot see.
    [Fact]
    public async Task Commit_OfAFileChangedUnderTheLock_Passes_UntilACommandChangesItAgain()
    {
        await EditAsync(Code, "App", "Application", agent: "sub");
        Assert.Null(await CommitRefusalAsync("git commit -am x"));

        File.AppendAllText(Full(Code), "// changed\n");
        Assert.NotNull(await CommitRefusalAsync("git commit -am x"));
    }

    // What the destination branch brings was controlled on its own branch.
    [Fact]
    public async Task CommitOfAMerge_ConcernsOnlyTheFilesItsResolutionChanged()
    {
        await Git.GitAsync("switch", "--quiet", "--create", "change");
        Git.Write("README.md", "# Projet modifié\n");
        await Git.CommitAsync("change");
        await Git.GitAsync("switch", "--quiet", "main");
        Git.Write(Code, "class Main;\n");
        await Git.CommitAsync("main");
        await Git.GitAsync("switch", "--quiet", "change");
        await Git.GitAsync("merge", "--quiet", "--no-commit", "--no-ff", "main");

        Assert.Null(await CommitRefusalAsync("git commit --no-edit"));

        Git.Write(Code, "class Resolved;\n");
        await Git.GitAsync("add", "--all");
        Assert.NotNull(await CommitRefusalAsync("git commit --no-edit"));
    }

    [Theory]
    [InlineData("git status")]
    [InlineData("echo git commit")]
    [InlineData("cat > notes.md <<'EOF'\ngit commit -am x\nEOF\nls")]
    [InlineData("@'\ngit commit -am x\n'@ | Set-Content notes.md")]
    public async Task OtherCommand_PassesSilently(string command)
    {
        File.AppendAllText(Full(Code), "// changed\n");

        Assert.Null(await CommitRefusalAsync(command));
    }

    [Theory]
    [InlineData("""{ "path": "src/App.cs" }""", "create_or_update_file")]
    [InlineData("""{ "files": [{ "path": "README.md" }, { "path": "src/App.cs" }] }""", "push_files")]
    public async Task FileWrittenThroughGitHub_IsRefused(string input, string tool)
    {
        var refusal = await RefusalAsync($"mcp__github__{tool}", JsonNode.Parse(input)!.AsObject());

        Assert.Equal($"À lire avant ce commit : {Concept}, {Page}", refusal);
    }

    // Claude Code runs the hook once per condition the command meets: its text would enter the context as many times.
    [Fact]
    public async Task CallThatMeetsSeveralConditions_IsRefusedOnce()
    {
        File.AppendAllText(Full(Code), "// changed\n");
        var call = ToolEvent("PreToolUse", "Bash", new() { ["command"] = "git commit -am x" });

        Assert.NotNull(await RunAsync(call));
        Assert.Null(await RunAsync(call));
    }
}
