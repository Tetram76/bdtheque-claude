using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The files a session changes by a command, which no editing tool shows: the hook reads them in the commits of the
/// session, and the summary counts them as changed (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md).
/// </summary>
public sealed partial class ConsumptionScriptTests
{
    [Fact]
    public async Task Hook_RecordsTheFilesOfTheCommitsOfACommand_WithWhatTheyAdded()
    {
        await InitializeRepositoryAsync();
        await WriteAsync(Root, "src/Été.cs", "one\ntwo\n");
        await File.WriteAllBytesAsync(Path.Combine(Root, "book.pdf"), [0, 1, 2, 0]);
        File.Delete(Path.Combine(Root, "AGENTS.md"));
        await CommitAsync("first");
        await WriteAsync(Root, "src/Été.cs", "one\ntwo\nthree\n");
        await CommitAsync("second");

        var record = await HookAsync($"cd {Root} && python3 change.py && git commit -m first && git commit -m second", _work);

        // "one", "two" then "three", each with its line ending; a binary file adds no text, a removed one nothing.
        var root = await RealRootAsync();
        Assert.Equal(
            [("AGENTS.md", 0), ("book.pdf", null), ("src/Été.cs", 6), ("src/Été.cs", 8)],
            Committed(record).Select(file => (Path.GetRelativePath(root, file.Path).Replace('\\', '/'), file.Added)).Order());
    }

    [Fact]
    public async Task Hook_RecordsOfAnAmendedCommit_OnlyWhatTheAmendmentChanged()
    {
        await InitializeRepositoryAsync();
        await WriteAsync(Root, "src/App.cs", "one\n");
        await CommitAsync("first");
        await WriteAsync(Root, "src/App.cs", "one\ntwo\n");
        await CommitAsync("first", "--amend");

        var record = await HookAsync("git commit --amend", Root);

        Assert.Equal([4, 4], Committed(record).Select(file => file.Added));
    }

    [Fact]
    public async Task Hook_RecordsTheFilesOfTheFirstCommitOfARepository()
    {
        await Processes.GitAsync(Root, "init", "--quiet", "--initial-branch=main");
        await WriteAsync(Root, "src/App.cs", "one\n");
        await CommitAsync("first");

        var record = await HookAsync("git commit -m first", Root);

        Assert.Contains(Committed(record), file => file.Path.EndsWith("App.cs", StringComparison.Ordinal) && file.Added == 4);
    }

    [Fact]
    public async Task Hook_LeavesOutTheCommitsTheCommandDidNotMake()
    {
        await InitializeRepositoryAsync();
        // What a merge brings, as what another branch holds, is the work of others.
        await Processes.GitAsync(Root, "switch", "--quiet", "--create", "other");
        await WriteAsync(Root, "src/Other.cs", "other\n");
        await CommitAsync("other", at: DateTimeOffset.UtcNow.AddHours(-1));
        await Processes.GitAsync(Root, "switch", "--quiet", "main");
        await Processes.GitAsync(Root, [.. Identity, "merge", "--quiet", "--no-ff", "--no-edit", "other"]);

        var merged = await HookAsync("git merge other; git commit --allow-empty", Root);
        var noCommit = await HookAsync("git log --grep commit", Root);

        Assert.Empty(Committed(merged));
        Assert.False(noCommit.TryGetProperty("committed", out _));
    }

    [Fact]
    public async Task Hook_RecordsTheCommitOfAFailedCommand()
    {
        // The push that follows the commit fails, and the call with it: the commit is there all the same.
        await InitializeRepositoryAsync();
        await WriteAsync(Root, "src/App.cs", "one\n");
        await CommitAsync("first");

        var record = await HookAsync($"git -C {Root} commit -m first && git push", _work, "PostToolUseFailure");

        Assert.Equal(4, Assert.Single(Committed(record)).Added);
    }

    [Fact]
    public async Task ACommitWhoseWorkingCopyIsNotFound_IsSaidInTheReport()
    {
        var record = await HookAsync("cd $WORK && git commit -m first", _work);
        Assert.True(record.GetProperty("commitUnread").GetBoolean());

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("1 commande(s) de commit dont les fichiers n'ont pas pu être relevés", result.Output);
    }

    [Fact]
    public async Task Hook_KeepsTheRecordOfACall_WhoseCommitsGitCannotGive()
    {
        // A refused commit in a repository without any: git has no history to read.
        await Processes.GitAsync(Root, "init", "--quiet");

        var record = await HookAsync("git commit -m first", Root, "PostToolUseFailure");

        Assert.Equal("git commit -m first", record.GetProperty("target").GetString());
        Assert.True(record.GetProperty("commitUnread").GetBoolean());
    }

    [Fact]
    public async Task Hook_RecordsTheVersionOfTheFileRead()
    {
        await WriteAsync(Root, "src/App.cs", "one\n");
        var first = await HookReadAsync("src/App.cs", "one\n");
        var same = await HookReadAsync("src/App.cs", "one\n");
        await WriteAsync(Root, "src/App.cs", "two\n");
        var changed = await HookReadAsync("src/App.cs", "two\n");

        Assert.NotNull(first);
        Assert.Equal(first, same);
        Assert.NotEqual(first, changed);
    }

    [Fact]
    public async Task Hook_RecordsAnotherVersion_WhenTheFileChangedBeforeItRan()
    {
        // The hook runs in the background: a command may change the file between the reading and its hook.
        await WriteAsync(Root, "src/App.cs", "two\n");

        var late = await HookReadAsync("src/App.cs", "one\n");
        var next = await HookReadAsync("src/App.cs", "two\n");

        Assert.NotNull(late);
        Assert.NotEqual(late, next);
    }

    [Fact]
    public async Task Hook_RecordsOneVersion_ForTwoPartsOfAFile()
    {
        await WriteAsync(Root, "src/App.cs", "\uFEFFone\r\ntwo\r\n");

        Assert.Equal(await HookReadAsync("src/App.cs", "one"), await HookReadAsync("src/App.cs", "two", 2));
    }

    [Fact]
    public async Task Summary_CountsNoCommit_APreviousReportCounted()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Bash", "git commit", committed: [("c1", Path.Combine(Root, "src", "Old.cs"), 50)]);
        await File.WriteAllLinesAsync(Path.Combine(Records, "reported.txt"), Directory.GetFiles(Records, "*.json").Select(file => Path.GetFileName(file)!));
        // A command that follows the report closely sees the last commit again.
        await RecordAsync("Bash", "git commit", committed:
            [("c1", Path.Combine(Root, "src", "Old.cs"), 50), ("c2", Path.Combine(Root, "src", "New.cs"), 50)]);

        var distribution = Distribution((await SummaryAsync()).Output);

        Assert.Contains("`src/New.cs`", distribution);
        Assert.DoesNotContain("Old.cs", distribution);
    }

    [Fact]
    public async Task Summary_WeighsTheCommitOfAFile_AnEditingToolWroteBeforeThePreviousReport()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Edit", Path.Combine(Root, "src", "App.cs"), 0, written: 50);
        await File.WriteAllLinesAsync(Path.Combine(Records, "reported.txt"), Directory.GetFiles(Records, "*.json").Select(file => Path.GetFileName(file)!));
        await RecordAsync("Bash", "git commit", committed: [("c1", Path.Combine(Root, "src", "App.cs"), 50)]);

        // The weight of the edit went to the previous report: the lines committed since are all this one has.
        Assert.Contains("| `src/App.cs` | 20 | 4.00 |", Distribution((await SummaryAsync()).Output));
    }

    [Fact]
    public async Task Summary_SharesTheCost_WithTheFilesACommandChanged()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Read", Path.Combine(Root, "src", "Other.cs"), 1000);
        await RecordAsync("Edit", Path.Combine(Root, "src", "Edited.cs"), 0, written: 50);
        await RecordAsync("Bash", "git commit", committed:
        [
            ("c1", Path.Combine(Root, "src", "App.cs"), 50),
            // What the editing tool wrote already weighs: its commit adds nothing.
            ("c1", Path.Combine(Root, "src", "Edited.cs"), 50),
            ("c1", Path.Combine(Root, "book.pdf"), null),
            ("c1", Path.Combine(_work, "elsewhere", "Foreign.cs"), 1000),
        ]);
        // The same commit, seen by the next command that names one, counts once.
        await RecordAsync("Bash", "git commit", committed: [("c1", Path.Combine(Root, "src", "App.cs"), 50)]);
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // App.cs: read, 40 × 2, and its lines committed, 20 × 2; Edited.cs: written, 20 × 2; of 4.00 USD.
        var distribution = Distribution(result.Output);
        Assert.Contains("fichiers du dépôt modifiés", distribution);
        Assert.Contains("| `src/App.cs` | 120 | 3.00 |", distribution);
        Assert.Contains("| `src/Edited.cs` | 40 | 1.00 |", distribution);
        Assert.Contains("Modifiés aussi, sans poids mesuré (fichier binaire, ou dont la session n'a ni lu ni ajouté de texte) : `book.pdf`.", distribution);
        Assert.DoesNotContain("Other.cs", distribution);
        Assert.DoesNotContain("Foreign.cs", distribution);
    }

    [Fact]
    public async Task Summary_OfFilesChangedWithoutAnyWeight_NeverSaysNoneWasChanged()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "Other.cs"), 1000);
        await RecordAsync("Bash", "git commit", committed: [("c1", Path.Combine(Root, "book.pdf"), null)]);

        var distribution = Distribution((await SummaryAsync()).Output);

        Assert.Contains("Coût non réparti : aucun des fichiers modifiés n'a de poids mesuré.", distribution);
        Assert.Contains("`book.pdf`", distribution);
        Assert.DoesNotContain("Other.cs", distribution);
    }

    [Fact]
    public async Task Summary_TakesTheReadingOfAFileACommandChanged_ForNoRereading()
    {
        var changed = Path.Combine(Root, "src", "Changed.cs");
        var same = Path.Combine(Root, "src", "Same.cs");
        await RecordAsync("Read", changed, 100, version: "v1");
        await RecordAsync("Read", changed, 100, version: "v2");
        await RecordAsync("Read", same, 100, version: "v1");
        await RecordAsync("Read", same, 100, version: "v1");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("| `src/Changed.cs` | 2 |", result.Output);
        Assert.Contains("| `src/Same.cs` | 2 | 40 |", result.Output);
    }

    private static string[] Identity =>
        ["-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false"];

    // A repository whose first commit is older than any command of the tests.
    private async Task InitializeRepositoryAsync()
    {
        await Processes.GitAsync(Root, "init", "--quiet", "--initial-branch=main");
        await CommitAsync("start", at: DateTimeOffset.UtcNow.AddHours(-2));
    }

    private async Task CommitAsync(string message, string? option = null, DateTimeOffset? at = null)
    {
        await Processes.GitAsync(Root, "add", "--all");
        // The reflog dates a commit by its committer.
        var result = await Processes.RunAsync(
            "git", [.. Identity, "commit", "--quiet", "-m", message, .. option is null ? Array.Empty<string>() : [option]], Root,
            TimeSpan.FromSeconds(30),
            at is null ? null : new Dictionary<string, string> { ["GIT_COMMITTER_DATE"] = $"@{at.Value.ToUnixTimeSeconds()} +0000" });
        Assert.True(result.Succeeded, result.Output);
    }

    // The path git gives of the repository, its links resolved (the temporary folder is one on some machines).
    private async Task<string> RealRootAsync() => Path.GetFullPath((await Processes.GitAsync(Root, "rev-parse", "--show-toplevel")).Trim());

    private Task<JsonElement> HookAsync(string command, string directory, string eventName = "PostToolUse") => RunHookAsync(new
    {
        session_id = "session", scratchpad_dir = Scratchpad, hook_event_name = eventName, tool_name = "Bash", cwd = directory,
        tool_input = new { command }, tool_response = new { stdout = "" }, duration_ms = 1000,
    });

    private async Task<string?> HookReadAsync(string file, string content, int startLine = 1) => (await RunHookAsync(new
    {
        session_id = "session", scratchpad_dir = Scratchpad, hook_event_name = "PostToolUse", tool_name = "Read", cwd = Root,
        tool_input = new { file_path = Path.Combine(Root, file) }, tool_response = new { type = "text", file = new { content, startLine, numLines = content.Split('\n').Length } },
    })).GetProperty("version").GetString();

    // The record the hook adds to those already there.
    private async Task<JsonElement> RunHookAsync(object payload)
    {
        var before = Directory.GetFiles(Records);
        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: JsonSerializer.Serialize(payload));
        Assert.True(result.Succeeded, result.Output);
        return JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records).Except(before)))).RootElement;
    }

    private static List<(string Path, int? Added)> Committed(JsonElement record) =>
        [.. record.GetProperty("committed").EnumerateArray().Select(file => (
            file.GetProperty("path").GetString()!,
            file.GetProperty("added") is { ValueKind: JsonValueKind.Number } added ? added.GetInt32() : (int?)null))];
}
