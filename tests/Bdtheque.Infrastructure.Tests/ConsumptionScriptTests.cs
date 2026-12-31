using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The scripts of the consumption harness (gestion-projet/gouvernance/releve-de-consommation.md): the hook of the
/// repository records each tool call of a session (.claude/hooks/Write-ConsumptionRecord.ps1), the session sums its
/// records up (scripts/Get-SessionConsumption.ps1) and submits its report (scripts/Submit-SessionConsumption.ps1), and the
/// weekly treatment gathers the reports (scripts/Get-ConsumptionReports.ps1). GitHub is replaced by a fake gh, first on
/// the path, that records the dispatch and serves the artifacts from files.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class ConsumptionScriptTests : IAsyncLifetime
{
    private const string Judgement = """
        ## Utile

        - `.speckit/gestion/socle.md` : la règle appliquée.

        ## Inutile

        - Rien.

        ## Découvert faute de l'avoir reçu

        - Rien.

        ## Induit en erreur

        - Rien.

        ## Détours

        - Rien.
        """;

    private string _work = null!;
    private int _records;

    private string Root => Path.Combine(_work, "repo");

    private string Home => Path.Combine(_work, "home");

    private string Scratchpad => Path.Combine(_work, "scratchpad");

    private string Records => Path.Combine(Scratchpad, "consumption");

    private string State => Path.Combine(_work, "gh");

    public async Task InitializeAsync()
    {
        _work = Path.Combine(Path.GetTempPath(), $"bdtheque-consumption-{Guid.NewGuid():N}");
        await WriteAsync(Root, "AGENTS.md", Text(100));
        await WriteAsync(Root, ".speckit/index.md", Text(50));
        await WriteAsync(Root, ".speckit/gestion/socle.md", "---\ntype: Gouvernance\ntags: [socle]\n---\n");
        await WriteAsync(Root, ".speckit/gestion/chantier.md", "---\ntype: Gouvernance\n---\n");
        await WriteAsync(Home, ".claude/CLAUDE.md", "@RTK.md\n" + Text(42));
        await WriteAsync(Home, ".claude/RTK.md", Text(25));
        await WriteAsync(Home, $".claude/projects/{ProjectName(Root)}/memory/MEMORY.md", Text(75));
        Directory.CreateDirectory(Records);
        WriteFakeGh();
    }

    public Task DisposeAsync()
    {
        // Git marks its objects read-only, which Directory.Delete refuses on Windows.
        foreach (var file in Directory.EnumerateFiles(_work, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_work, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Hook_WritesARecordOfTheToolCall_InTheScratchpadOfTheSession()
    {
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolUse",
            tool_name = "Read",
            tool_input = new { file_path = Path.Combine(Root, "AGENTS.md") },
            // Every text of the response counts, whatever its schema: here 4 + 6 bytes, "é" taking two.
            tool_response = new { type = "text", file = new { content = "abcd", lines = new[] { "éàç" } } },
            duration_ms = 12,
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        // Written under another name, then renamed: the folder holds the complete record only.
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.EndsWith(".json", Assert.Single(Directory.GetFiles(Records)));
        Assert.Equal("PostToolUse", record.GetProperty("event").GetString());
        Assert.Equal("Read", record.GetProperty("tool").GetString());
        Assert.Equal(Path.Combine(Root, "AGENTS.md"), record.GetProperty("target").GetString());
        Assert.Equal(4 + 4 + 6, record.GetProperty("bytes").GetInt32());
        Assert.Equal(12, record.GetProperty("durationMs").GetInt32());
    }

    [Fact]
    public async Task Hook_RecordsAFailedToolCall_WithItsError()
    {
        // A failed call fires PostToolUseFailure, not PostToolUse, its output in the error field (documentation of
        // Claude Code, Hooks): the detours the harness exists to show are failed calls.
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolUseFailure",
            tool_name = "PowerShell",
            tool_input = new { command = "dotnet build\ndotnet test" },
            error = "boom é",
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal("PostToolUseFailure", record.GetProperty("event").GetString());
        // The lines of a command are its steps: kept as they are, for the summary to tell them apart.
        Assert.Equal("dotnet build\ndotnet test", record.GetProperty("target").GetString());
        Assert.Equal(7, record.GetProperty("bytes").GetInt32());
    }

    [Fact]
    public async Task Hook_RecordsTheRunOfASubagent()
    {
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolUse",
            tool_name = "Agent",
            tool_input = new { description = "Explore the code" },
            tool_response = new { status = "completed", content = "abcd", totalTokens = 1234, totalToolUseCount = 7 },
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal(1234, record.GetProperty("subagentTokens").GetInt32());
        Assert.Equal(7, record.GetProperty("subagentToolUses").GetInt32());
    }

    [Fact]
    public async Task Hook_RecordsAFailure_RatherThanNothing()
    {
        // A payload it cannot read leaves a record of the failure: the report counts it, instead of a silence that would
        // read as a session with nothing to report.
        var temp = Path.Combine(_work, "temp");
        Directory.CreateDirectory(temp);
        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), new Dictionary<string, string> { ["TEMP"] = temp, ["TMP"] = temp, ["TMPDIR"] = temp },
            $$"""{"scratchpad_dir": {{JsonSerializer.Serialize(Scratchpad)}}, "hook_event_name": """);

        Assert.True(result.Succeeded, result.Output);
        // Unreadable, the payload gives no scratchpad: the record goes to the temporary folder of the machine.
        Assert.Empty(Directory.GetFiles(Records));
        var record = await File.ReadAllTextAsync(
            Assert.Single(Directory.GetFiles(Path.Combine(temp, "claude-consumption", "unknown-session"))));
        Assert.Contains("\"event\":\"error\"", record);
    }

    [Fact]
    public async Task Summary_ClassifiesEachCall_ImposedOrDiscovered_WithTheRequestsThatReadItAgain()
    {
        await EventAsync("UserPromptSubmit");
        await RecordAsync("Read", Path.Combine(Root, ".speckit", "index.md"), 100);
        await RecordAsync("Read", Path.Combine(Root, ".speckit", "gestion", "socle.md"), 50);
        await RecordAsync("Read", Path.Combine(Root, ".speckit", "gestion", "chantier.md"), 25);
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 250);
        await RecordAsync("Grep", "pattern", 10);
        await RecordAsync("PowerShell", "gh pr view 12", 5);
        // A request to the model follows each batch of tool calls, within a turn: no turn needs to end for a result
        // to be read again, nor for the turn in progress when the report is made to count.
        await EventAsync("PostToolBatch");
        await RecordAsync("Read", Path.Combine(Root, "docs", "tech", "index.md"), 75);
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // Tokens estimated at 2.5 bytes each, then multiplied by the requests to the model that read the result again.
        Assert.Contains("| Imposé | Carte du .speckit | 1 | 40 | 80 |", result.Output);
        Assert.Contains("| Imposé | Socle du .speckit | 1 | 20 | 40 |", result.Output);
        Assert.Contains("| Imposé | Concepts du chantier (.speckit) | 1 | 10 | 20 |", result.Output);
        Assert.Contains("| Imposé | Documentation technique | 1 | 30 | 30 |", result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 100 | 200 |", result.Output);
        Assert.Contains("| Découvert | Recherches | 1 | 4 | 8 |", result.Output);
        Assert.Contains("| Découvert | Commandes gh | 1 | 2 | 4 |", result.Output);
        Assert.Contains("| `src/App.cs` | Read | Code et tests | 100 | 2 |", result.Output);
        Assert.Contains("7 appels d'outils, 1 tour(s), 3 requête(s) au modèle, 0 compactage(s)", result.Output);
        Assert.DoesNotContain("ne sont pas mesurées", result.Output);
    }

    [Fact]
    public async Task Summary_ClassifiesAFileReadInAWorktree_AsTheFileOfTheRepository()
    {
        // A session works in a worktree of the repository, often removed before its report: a .speckit read there is
        // the .speckit, not an instruction of the repository nor a file outside of it.
        await RecordAsync("Read", Path.Combine(Root, ".claude", "worktrees", "topic", ".speckit", "gestion", "socle.md"), 50);
        await RecordAsync("Read", Path.Combine(Root, ".claude", "worktrees", "topic", "src", "App.cs"), 25);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Imposé | Socle du .speckit | 1 | 20 | 0 |", result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 10 | 0 |", result.Output);
        Assert.DoesNotContain("Instructions du dépôt", result.Output);
    }

    [Fact]
    public async Task Summary_SetsApartACommandThatReadsAndNamesTheSpeckit_ForTheTreatmentToCheck()
    {
        // AGENTS.md has the .speckit read by the file reading tool: a command that runs a reading program and names the
        // .speckit, alone or with anything else, is set apart with all its output, and listed for the treatment to tell
        // whether it read the .speckit or only named it.
        await RecordAsync("PowerShell", "cat .speckit/index.md", 25);
        await RecordAsync("Bash", $"cd {Path.Combine(Root, ".speckit")} && cat gestion/chantier.md", 50);
        await RecordAsync("PowerShell", "Get-Content .speckit\\gestion\\socle.md; dotnet test", 75);
        await RecordAsync("Bash", "for f in .speckit/*/index.md; do\n  cat \"$f\"\ndone", 100);
        // The copy such a command made is a file outside of the repository: what is checked is the command that made it.
        var copy = Path.Combine(Scratchpad, "socle.txt");
        await RecordAsync("PowerShell", $"Get-Content .speckit/gestion/socle.md > {copy}", 0);
        await RecordAsync("Read", copy, 50);
        // Naming the .speckit without a reading program, or reading anything else, is nothing to check.
        await RecordAsync("PowerShell", "git add .speckit", 10);
        await RecordAsync("Bash", "cat src/App.cs", 25);
        await RecordAsync("Bash", "cat .speckitx/notes.md", 25);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| À vérifier | Commandes de lecture qui nomment le .speckit | 5 | 100 | 0 |", result.Output);
        Assert.Contains("| Découvert | Fichiers hors du dépôt | 1 | 20 | 0 |", result.Output);
        Assert.Contains("| Découvert | Commandes git | 1 | 4 | 0 |", result.Output);
        Assert.Contains("| Découvert | Autres commandes | 2 | 20 | 0 |", result.Output);
        Assert.DoesNotContain("| Imposé |", result.Output);
        Assert.Contains("### Commandes à vérifier", result.Output);
        Assert.Contains("| `cat .speckit/index.md` | PowerShell | 10 |", result.Output);
        // A command of several lines is shown on one.
        Assert.Contains("| `for f in .speckit/*/index.md; do cat \"$f\" done` | Bash | Commandes de lecture qui nomment le .speckit |", result.Output);
    }
    [Theory]
    [InlineData("png")]
    [InlineData("jpeg")]
    [InlineData("gif")]
    [InlineData("webp")]
    public async Task Hook_RecordsTheDimensionsOfAnImage_InsteadOfTheBytesOfItsData(string format)
    {
        // The model reads an image as patches of its pixels, whatever the size of its file (documentation of Claude,
        // Vision): the base64 data of an image says nothing of its tokens.
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolBatch",
            tool_calls = new object[]
            {
                new
                {
                    tool_name = "Read", tool_use_id = "t1", tool_input = new { },
                    tool_response = new object[]
                    {
                        new { type = "image", source = new { type = "base64", data = Image(format, 1920, 1080) } },
                    },
                },
            },
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        var call = Assert.Single(record.GetProperty("results").EnumerateArray().ToList());
        // Only the texts beside the image count as bytes: "image" and "base64".
        Assert.Equal(5 + 6, call.GetProperty("bytes").GetInt32());
        var image = Assert.Single(call.GetProperty("images").EnumerateArray().ToList());
        Assert.Equal(1920, image.GetProperty("width").GetInt32());
        Assert.Equal(1080, image.GetProperty("height").GetInt32());
    }

    [Fact]
    public async Task Hook_RecordsTheModelOfTheSession()
    {
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session", scratchpad_dir = Scratchpad, hook_event_name = "SessionStart", source = "startup",
            model = "claude-opus-5-5",
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal("claude-opus-5-5", record.GetProperty("model").GetString());
    }

    [Theory]
    // 69 × 39 patches of 28 pixels, within both limits of the high resolution tier.
    [InlineData("claude-opus-5-5", 1920, 1080, 2691)]
    // Resized to 1456 × 819 on the standard tier, the example of the documentation (Claude, Vision coordinates).
    [InlineData("claude-haiku-4-5", 1920, 1080, 52 * 30)]
    // Dimensions the hook could not read: the largest cost of an image on the tier.
    [InlineData("claude-opus-5-5", 0, 0, 4784)]
    public async Task Summary_EstimatesAnImageByItsPixels_OnTheTierOfTheModel(string model, int width, int height, int tokens)
    {
        await RecordAsync("SessionStart", source: "startup", model: model);
        await RecordAsync("Read", Path.Combine(Root, "capture.png"), 10, images: [(width, height)]);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Modèle : {model}", result.Output);
        Assert.Contains($"| Découvert | Images | 1 | {tokens + 4} | 0 |", result.Output);
    }

    [Fact]
    public async Task Summary_KeepsTheModelOfTheSession_InTheReportsAfterTheFirst()
    {
        // The model comes with the start of the session, which the first report covers: a session that publishes a
        // report per task still knows its model, and the tier of its images, in the next ones.
        await RecordAsync("SessionStart", source: "startup", model: "claude-haiku-4-5");
        var first = await SubmitAsync(await JudgementAsync(Judgement));
        Assert.True(first.Succeeded, first.Output);
        await RecordAsync("Read", Path.Combine(Root, "capture.png"), 10, images: [(1920, 1080)]);

        var next = await SummaryAsync();

        Assert.True(next.Succeeded, next.Output);
        Assert.Contains("Modèle : claude-haiku-4-5", next.Output);
        Assert.Contains($"| Découvert | Images | 1 | {52 * 30 + 4} | 0 |", next.Output);
    }

    [Fact]
    public async Task Summary_ListsTheLongestCalls_AndTheTimeTheRecordsCover()
    {
        await RecordAsync("PowerShell", "dotnet test", 5, durationMs: 125_000);
        await RecordAsync("Grep", "pattern", 5, durationMs: 300);
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 5, agentId: "a1", durationMs: 900_000);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // Records a second apart: the first at 10:00:01, the last at 10:00:03.
        Assert.Contains("Durée couverte par les enregistrements : 0:00:02.", result.Output);
        Assert.Contains("### Appels les plus longs", result.Output);
        Assert.Contains("| `dotnet test` | PowerShell | 125 |", result.Output);
        Assert.Contains("| `pattern` | Grep | 0,3 |", result.Output);
        // The calls of a subagent run in its own context, listed under it, apart from those of the session.
        var subagent = result.Output.IndexOf("### Sous-agent `a1`", StringComparison.Ordinal);
        Assert.True(subagent > 0, result.Output);
        Assert.DoesNotContain("| 900 |", result.Output[..subagent]);
        Assert.Contains("| `src/App.cs` | Read | 900 |", result.Output[subagent..]);
    }

    [Fact]
    public async Task Summary_NamesTheToolOfACallWithoutTarget()
    {
        await RecordAsync("TodoWrite", null, 100);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| `(TodoWrite)` | TodoWrite | Autres outils | 40 | 0 |", result.Output);
    }

    [Fact]
    public async Task Summary_ListsTheRereadings_ButNotAReadingAfterAnEdit()
    {
        var file = Path.Combine(Root, "src", "App.cs");
        var other = Path.Combine(Root, "src", "Other.cs");
        await RecordAsync("Read", file, 100);
        await RecordAsync("Read", file, 100);
        await RecordAsync("Read", other, 50);
        await RecordAsync("Edit", other, 5);
        await RecordAsync("Read", other, 50);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| `src/App.cs` | 2 | 40 |", result.Output);
        Assert.DoesNotContain("| `src/Other.cs` | 2 |", result.Output);
    }

    [Fact]
    public async Task Summary_CountsAsRereadingOnlyTheLinesAlreadyRead()
    {
        // Reading the rest of a file whose output was cut, as AGENTS.md demands, reads lines never read before; only a
        // range that overlaps one already read is read again, in proportion of the overlap.
        var file = Path.Combine(Root, "src", "App.cs");
        var other = Path.Combine(Root, "src", "Other.cs");
        await RecordAsync("Read", file, 100, offset: 1, limit: 100);
        await RecordAsync("Read", file, 100, offset: 101, limit: 100);
        await RecordAsync("Read", other, 100, offset: 1, limit: 100);
        await RecordAsync("Read", other, 100, offset: 51, limit: 100);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("| `src/App.cs` | 2 |", result.Output);
        Assert.Contains("| `src/Other.cs` | 2 | 20 |", result.Output);
    }

    [Fact]
    public async Task Hook_RecordsWhatTheModelReceivesOfEachCallOfABatch_InTheContextOfItsAgent()
    {
        // The tool_response of a call in PostToolBatch is what the model receives in its tool_result, unlike the
        // structured output of PostToolUse; agent_id, common to every hook, names the subagent the batch ran in
        // (documentation of Claude Code, Hooks).
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolBatch",
            agent_id = "a1",
            tool_calls = new object[]
            {
                new { tool_name = "Write", tool_use_id = "t1", tool_input = new { content = "written" }, tool_response = "ok" },
                new { tool_name = "Read", tool_use_id = "t2", tool_input = new { }, tool_response = new[] { new { type = "text", text = "abcdef" } } },
            },
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal("a1", record.GetProperty("agentId").GetString());
        var results = record.GetProperty("results").EnumerateArray().ToDictionary(
            entry => entry.GetProperty("id").GetString()!, entry => entry.GetProperty("bytes").GetInt32());
        Assert.Equal(2, results["t1"]);
        Assert.Equal(4 + 6, results["t2"]);
    }

    [Fact]
    public async Task Summary_MeasuresAResultAsTheModelReceivedIt()
    {
        // A Write answers with the whole file in its structured output, but the model receives a confirmation.
        await RecordAsync("Write", Path.Combine(Root, "src", "App.cs"), 1000, toolUseId: "t1");
        await EventAsync("PostToolBatch", results: [("t1", 25)]);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Écrit | Écritures | 1 | 10 | 10 |", result.Output);
    }

    [Fact]
    public async Task Summary_PlacesACallBeforeItsBatch_WhateverTheOrderItsRecordWasWrittenIn()
    {
        // The hooks run in the background, side by side: the record of a call with a large response can be written
        // after that of its batch. The call belongs before its batch, whose request read its result.
        await EventAsync("PostToolBatch", results: [("t1", 100)]);
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100, toolUseId: "t1");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 | 40 |", result.Output);
    }

    // A hook output belongs to a call, whose own result is another text: its batch must not give it the size of that one.
    [Fact]
    public async Task Summary_MeasuresWhatTheHooksOfTheRepositoryAddToTheContext_ApartFromTheCalls()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 250, toolUseId: "read");
        await RecordAsync("", "Confirm-DocumentationRead.ps1", 100, toolUseId: "read", eventName: "HookOutput");
        await EventAsync("PostToolBatch", results: [("read", 250)]);
        // The refused attempt weighs as much as the refusal: the agent writes it again.
        await RecordAsync("", "Confirm-DocumentationRead.ps1", 50, toolUseId: "edit", eventName: "HookOutput", refused: 200);
        await EventAsync("PostToolBatch", results: [("edit", 80)]);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Imposé | Contexte ajouté par les hooks du dépôt | 2 | 140 | 180 |", result.Output);
        Assert.Contains("1 appels d'outils,", result.Output);
    }

    [Fact]
    public async Task Summary_LeavesTheRequestsOfASubagentToItsOwnContext()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await EventAsync("PostToolBatch", agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 | 40 |", result.Output);
        Assert.Contains("1 requête(s) au modèle", result.Output);
    }

    [Fact]
    public async Task Hook_RecordsTheRangeOfARead()
    {
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolUse",
            tool_name = "Read",
            tool_input = new { file_path = Path.Combine(Root, "AGENTS.md"), offset = 2001, limit = 500 },
            tool_response = new { type = "text" },
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal(2001, record.GetProperty("offset").GetInt32());
        Assert.Equal(500, record.GetProperty("limit").GetInt32());
    }

    [Fact]
    public async Task Summary_StopsCountingTheRequestsOfACallAtACompaction()
    {
        // A compaction replaces the context by its summary: what was read before stays in it no longer.
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await EventAsync("PostToolBatch");
        await RecordAsync("SessionStart", source: "compact");
        await EventAsync("PostToolBatch");
        await EventAsync("UserPromptSubmit");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 | 40 |", result.Output);
        Assert.Contains("1 appels d'outils, 1 tour(s), 3 requête(s) au modèle, 1 compactage(s)", result.Output);
    }

    [Fact]
    public async Task Summary_CountsTheFailedCalls_AndListsThem()
    {
        await RecordAsync("PowerShell", "dotnet test", 100, eventName: "PostToolUseFailure");
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Découvert | Commandes dotnet | 1 | 40 | 40 |", result.Output);
        Assert.Contains("### Appels en échec", result.Output);
        Assert.Contains("| `dotnet test` | Commandes dotnet | 40 |", result.Output);
    }

    [Fact]
    public async Task Summary_WithoutAnyBatchRecorded_SaysTheRequestsAreNotMeasured()
    {
        // A version of Claude Code without the event would leave every product at zero, which reads as nothing read
        // again: the absence is said instead.
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await EventAsync("UserPromptSubmit");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("ne sont pas mesurées", result.Output);
    }

    [Fact]
    public async Task Summary_MeasuresTheInstructionsLoadedAtTheStart_WithoutThePathOfTheHome()
    {
        await RecordAsync("PowerShell", $"Get-Content {Path.Combine(Home, "notes.txt")}", 5);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| `AGENTS.md` | 100 | 40 |", result.Output);
        Assert.Contains("| `~/.claude/CLAUDE.md` | 50 | 20 |", result.Output);
        // A file the user's instructions import is loaded with them.
        Assert.Contains("| `~/.claude/RTK.md` | 25 | 10 |", result.Output);
        Assert.Contains("| `~/.claude/projects/<projet>/memory/MEMORY.md` | 75 | 30 |", result.Output);
        // The report is published: the home of the user, and the name it holds, never appear in it.
        Assert.DoesNotContain(Home, result.Output);
        Assert.Contains("Get-Content ~", result.Output);
    }

    [Fact]
    public async Task Summary_DetailsTheCallsOfASubagent_AsThoseOfTheSession_ApartFromItsContext()
    {
        // A subtask run by a subagent of the task is measured with it, in as much detail as the session
        // (gestion-projet/gouvernance/releve-de-consommation.md, qui et quand).
        await RecordAsync("Agent", "Explore the code", 500, subagentTokens: 12345, subagentToolUses: 7);
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 1000, agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 1000, agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");
        await RecordAsync("Grep", "TODO", 10, agentId: "a1", eventName: "PostToolUseFailure");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // The session reads again only what its own context holds: none of the calls of the subagent.
        Assert.Contains("| Découvert | Sous-agents (résultat) | 1 | 200 | 0 |", result.Output);
        Assert.DoesNotContain("Appels d'outils des sous-agents", result.Output);
        // The subagent, in its own context, with the categories, results, rereadings and failures of the session.
        Assert.Contains("### Sous-agent `a1`", result.Output);
        Assert.Contains("| Découvert | Code et tests | 2 | 800 | 1200 |", result.Output);
        Assert.Contains("| `src/App.cs` | Read | Code et tests | 400 | 2 |", result.Output);
        Assert.Contains("| `src/App.cs` | 2 | 400 |", result.Output);
        Assert.Contains("| `TODO` | Recherches | 4 |", result.Output);
        // totalTokens covers the final request of the subagent only (documentation of Claude Code, Hooks, Agent): said so,
        // with the tool calls of its whole run.
        Assert.Contains("| Explore the code | 12345 | 7 |", result.Output);
        Assert.Contains("dernière requête", result.Output);
    }

    [Fact]
    public async Task Summary_IgnoresARecordStillBeingWritten()
    {
        // A record being written is under its .partial name until it is complete.
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await File.WriteAllTextAsync(Path.Combine(Records, "0002.json.partial"), """{"at":"2026""");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("1 appels d'outils", result.Output);
    }

    [Fact]
    public async Task Summary_WithoutAnyRecord_SaysTheMeasureIsUnavailable()
    {
        Directory.Delete(Records);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Relevé chiffré indisponible", result.Output);
    }

    [Fact]
    public async Task Summary_CountsTheFailedRecords()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await File.WriteAllTextAsync(Path.Combine(Records, "z-error.json"), """{"at":"20261129T1000590000000","event":"error","message":"boom"}""");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("1 enregistrement(s) du hook en échec", result.Output);
    }

    [Fact]
    public async Task Submission_DispatchesTheCompressedReport_ThenStartsTheNextReportAfterIt()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        var judgement = await JudgementAsync(Judgement);

        var result = await SubmitAsync(judgement);

        Assert.True(result.Succeeded, result.Output);
        var body = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(State, "dispatch.json"))).RootElement;
        Assert.Equal("main", body.GetProperty("ref").GetString());
        var report = Decompress(body.GetProperty("inputs").GetProperty("report").GetString()!);
        Assert.Matches(@"- Relevé : [0-9a-f]{32}", report);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 | 0 |", report);
        Assert.Contains("la règle appliquée", report);

        // The next report covers what follows this one, and the instructions loaded at the start no more.
        await RecordAsync("Grep", "pattern", 10);
        var next = await SummaryAsync();
        Assert.True(next.Succeeded, next.Output);
        Assert.Contains("| Découvert | Recherches | 1 | 4 | 0 |", next.Output);
        Assert.DoesNotContain("Code et tests", next.Output);
        Assert.DoesNotContain("`AGENTS.md`", next.Output);
    }

    [Fact]
    public async Task Submission_LeavesToTheNextReport_ARecordWrittenAfterIt_WhateverItsTime()
    {
        // A hook still running at the submission writes its record afterwards, with the time it started at, earlier
        // than the records the report covers: it belongs to the next report, never to none.
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Grep", "pattern", 10);
        var late = Path.Combine(Records, "0001.json");
        var lateRecord = await File.ReadAllTextAsync(late);
        File.Delete(late);

        var result = await SubmitAsync(await JudgementAsync(Judgement));
        Assert.True(result.Succeeded, result.Output);
        await File.WriteAllTextAsync(late, lateRecord);
        var next = await SummaryAsync();

        Assert.True(next.Succeeded, next.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 |", next.Output);
        Assert.DoesNotContain("Recherches", next.Output);
    }

    [Fact]
    public async Task Submission_RefusesAJudgementWithoutItsSections()
    {
        var judgement = await JudgementAsync("## Utile\n\n- Tout.\n");

        var result = await SubmitAsync(judgement);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("## Induit en erreur", result.Output);
        Assert.False(File.Exists(Path.Combine(State, "dispatch.json")));
    }

    [Fact]
    public async Task Submission_TooLargeForTheInputOfTheWorkflow_FailsWithoutDispatching()
    {
        var judgement = await JudgementAsync(Judgement + "\n" + RandomText(20000));

        var result = await SubmitAsync(judgement, "-MaxPayload", "1000");

        Assert.False(result.Succeeded, result.Output);
        Assert.False(File.Exists(Path.Combine(State, "dispatch.json")));
        Assert.Contains(Path.Combine(Records, "report.md"), result.Output);
    }

    [Fact]
    public async Task Submission_RefusedByGitHub_KeepsTheReport_AndTheRecordsForTheNextOne()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await File.WriteAllTextAsync(Path.Combine(State, "refusals.txt"), "9");

        var result = await SubmitAsync(await JudgementAsync(Judgement));

        Assert.False(result.Succeeded, result.Output);
        Assert.False(File.Exists(Path.Combine(Records, "reported.txt")));
        Assert.Contains("la règle appliquée", await File.ReadAllTextAsync(Path.Combine(Records, "report.md")));
    }

    [Fact]
    public async Task Submission_HeadsTheReportWithItsChantier_AndTheCostOfItsPullRequest()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await File.WriteAllTextAsync(Path.Combine(State, "pull.json"), """
            {"state": "closed", "created_at": "2026-11-30T08:00:00Z", "merged_at": "2026-11-30T11:30:00Z", "commits": 5,
             "title": "feat(albums): fiche d'un album", "changed_files": 7, "additions": 120, "deletions": 30,
             "milestone": {"title": "v0.2.0"}, "head": {"ref": "chore/topic"}}
            """);
        await File.WriteAllTextAsync(Path.Combine(State, "reviews.json"), """
            [[{"user": {"login": "chatgpt-codex-connector[bot]"}}, {"user": {"login": "someone"}}],
             [{"user": {"login": "chatgpt-codex-connector[bot]"}}]]
            """);
        await File.WriteAllTextAsync(Path.Combine(State, "runs.json"), """
            [{"workflow_runs": [{"conclusion": "failure"}, {"conclusion": "success"}]},
             {"workflow_runs": [{"conclusion": "success"}]}]
            """);

        var result = await SubmitAsync(await JudgementAsync(Judgement), "-Kind", "chantier", "-Issue", "12,13", "-PullRequest", "34");

        Assert.True(result.Succeeded, result.Output);
        var report = DispatchedReport();
        Assert.Contains("- Nature : chantier", report);
        Assert.Contains("- Tickets : #12, #13", report);
        Assert.Contains("- Pull Request : #34", report);
        Assert.DoesNotContain("- Branche", report);
        Assert.Contains("- Fusionnée 3 h 30 min après son ouverture", report);
        Assert.Contains("- Commits : 5", report);
        Assert.Contains("- Exécutions du CI : 3, dont 1 en échec", report);
        Assert.Contains("- Revues de Codex avec retours : 2", report);
        // What the treatment relates its cost to: its complexity, and the phase of the plan its milestone stands for.
        Assert.Contains("- Titre : feat(albums): fiche d'un album", report);
        Assert.Contains("- Jalon : v0.2.0", report);
        Assert.Contains("- Complexité : 7 fichier(s) modifié(s), +120 / -30 ligne(s)", report);
    }

    [Fact]
    public async Task Submission_WithTheCostOfThePullRequestUnavailable_SaysSo_AndStillDispatches()
    {
        // GitHub out of reach for the cost of the pull request: the report, which matters more, still goes.
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);

        var result = await SubmitAsync(await JudgementAsync(Judgement), "-Kind", "chantier", "-Issue", "12", "-PullRequest", "34");

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût de la Pull Request indisponible", DispatchedReport());
    }

    [Fact]
    public async Task Submission_OfAChantierWithoutItsTicket_Fails()
    {
        var result = await SubmitAsync(await JudgementAsync(Judgement), "-Kind", "chantier");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("-Issue", result.Output);
        Assert.False(File.Exists(Path.Combine(State, "dispatch.json")));
    }

    [Theory]
    [InlineData("  - Source : propre à l'agent\n  - Nature : propre à l'agent\n  - Coût : 1 push", "Règle qui aurait dû l'éviter")]
    [InlineData("  - Source : `x.md`\n  - Nature : vague\n  - Règle qui aurait dû l'éviter : aucune\n  - Coût : 1 push", "vague")]
    // A field is a line of its own, which the treatment reads as such: one written in a sentence would be lost to it.
    [InlineData("  Source : `x.md`, Nature : ambiguë, Règle qui aurait dû l'éviter : aucune, Coût : 1 push", "Nature")]
    // An empty field never takes the next line for its value.
    [InlineData("  - Source :\n  - Nature : propre à l'agent\n  - Règle qui aurait dû l'éviter : aucune\n  - Coût : 1 push", "lacks, each on a line of its own: Source.")]
    public async Task Submission_RefusesAnErrorWithoutItsFields(string fields, string expected)
    {
        // The judgement of a session is read as written, with the line endings of its machine.
        var judgement = Judgement.ReplaceLineEndings("\n").Replace("## Induit en erreur\n\n- Rien.", $"## Induit en erreur\n\n- Une erreur.\n{fields}");

        var result = await SubmitAsync(await JudgementAsync(judgement));

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains(expected, result.Output);
        Assert.False(File.Exists(Path.Combine(State, "dispatch.json")));
    }

    [Fact]
    public async Task Submission_RefusesAUselessReading_WithoutWhatImposedIt()
    {
        var judgement = Judgement.ReplaceLineEndings("\n").Replace("## Inutile\n\n- Rien.", "## Inutile\n\n- `licences.md` : sans objet.");

        var result = await SubmitAsync(await JudgementAsync(judgement));

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("`licences.md` : sans objet.", result.Output);
    }

    [Fact]
    public async Task Submission_AcceptsTheStructuredJudgement()
    {
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        // Lines ending in CRLF, as a judgement written on Windows.
        var judgement = Judgement.ReplaceLineEndings("\n")
            .Replace("## Inutile\n\n- Rien.", "## Inutile\n\n- [socle] `licences.md` : sans objet.\n- [moment : Créer une Pull Request] `x.md` : rien.")
            .Replace("## Induit en erreur\n\n- Rien.", """
                ## Induit en erreur

                - Trailer ignoré.
                  - Source : `docs/tech/documentation/consulter-et-maintenir.md` § Maintenir
                  - Nature : ambiguë
                  - Règle qui aurait dû l'éviter : aucune
                  - Coût : 1 push, 1 CI
                """.ReplaceLineEndings("\n")).ReplaceLineEndings("\r\n");

        var result = await SubmitAsync(await JudgementAsync(judgement));

        Assert.True(result.Succeeded, result.Output);
    }

    [Fact]
    public async Task Gathering_CountsTheSourcesOfErrorAcrossTheReports()
    {
        await File.WriteAllTextAsync(Path.Combine(State, "artifacts.json"), """
            [{"artifacts": [
              {"id": 1, "name": "consumption-report-11", "created_at": "2026-11-25T09:00:00Z", "expired": false, "workflow_run": {"id": 11}},
              {"id": 2, "name": "consumption-report-12", "created_at": "2026-11-26T09:00:00Z", "expired": false, "workflow_run": {"id": 12}}
            ]}]
            """);
        Directory.CreateDirectory(Path.Combine(State, "reports"));
        // A field is read on its own line, as a nested item or not, as the submission accepts it.
        const string error = "## Induit en erreur\n\n- A.\n  Source : `skill.md` § Watching\n  - Nature : inadaptée à l'environnement\n";
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-11.md"),
            $"# Relevé\n- Relevé : first\n\n{error}- B.\n  - Source : propre à l'agent\n  - Nature : propre à l'agent\n\n## Détours\n\n- Source : pas une erreur\n");
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-12.md"), $"# Relevé\n- Relevé : second\n\n{error}");
        var output = Path.Combine(_work, "reports.md");

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"),
            ["-Since", "2026-11-24", "-Output", output], _work, TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.True(result.Succeeded, result.Output);
        var reports = await File.ReadAllTextAsync(output);
        Assert.StartsWith("# Sources d'erreur citées", reports);
        Assert.Contains("| `skill.md` § Watching | 2 | 2 |", reports);
        Assert.Contains("| propre à l'agent | 1 | 1 |", reports);
        Assert.DoesNotContain("pas une erreur", reports.Split("- Relevé : first")[0]);
    }

    [Fact]
    public async Task Gathering_KeepsTheReportsOfThePeriod_OnceEach()
    {
        await File.WriteAllTextAsync(Path.Combine(State, "artifacts.json"), """
            [{"artifacts": [
              {"id": 1, "name": "consumption-report-11", "created_at": "2026-11-23T09:00:00Z", "expired": false, "workflow_run": {"id": 11}},
              {"id": 2, "name": "consumption-report-12", "created_at": "2026-11-25T09:00:00Z", "expired": false, "workflow_run": {"id": 12}},
              {"id": 3, "name": "coverage", "created_at": "2026-11-25T10:00:00Z", "expired": false, "workflow_run": {"id": 13}}
            ]}, {"artifacts": [
              {"id": 4, "name": "consumption-report-14", "created_at": "2026-11-26T09:00:00Z", "expired": true, "workflow_run": {"id": 14}},
              {"id": 5, "name": "consumption-report-15", "created_at": "2026-11-27T09:00:00Z", "expired": false, "workflow_run": {"id": 15}},
              {"id": 6, "name": "consumption-report-16", "created_at": "2026-11-27T10:00:00Z", "expired": false, "workflow_run": {"id": 16}}
            ]}]
            """);
        Directory.CreateDirectory(Path.Combine(State, "reports"));
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-11.md"), "# Relevé\n- Relevé : old\n");
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-12.md"), "# Relevé\n- Relevé : first\n");
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-15.md"), "# Relevé\n- Relevé : second\n");
        // A dispatch retried after GitHub accepted it stores the same report twice.
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-16.md"), "# Relevé\n- Relevé : second\n");
        var output = Path.Combine(_work, "reports.md");

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"),
            ["-Since", "2026-11-24", "-Output", output], _work, TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.True(result.Succeeded, result.Output);
        var reports = await File.ReadAllTextAsync(output);
        Assert.Contains("- Relevé : first", reports);
        Assert.Equal(2, reports.Split("- Relevé : second").Length);
        Assert.DoesNotContain("- Relevé : old", reports);
        Assert.Contains("2 relevé(s)", result.Output);
    }

    private string DispatchedReport()
    {
        var body = JsonDocument.Parse(File.ReadAllText(Path.Combine(State, "dispatch.json"))).RootElement;
        return Decompress(body.GetProperty("inputs").GetProperty("report").GetString()!);
    }

    // The first bytes of an image of the format, as base64: what its header says of its dimensions, nothing more.
    private static string Image(string format, int width, int height)
    {
        byte[] bytes = format switch
        {
            "png" => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
                .. BigEndian(width, 4), .. BigEndian(height, 4), 8, 6, 0, 0, 0],
            // An APP0 segment before the frame, which the reader skips by its length.
            "jpeg" => [0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xC0, 0, 11, 8, .. BigEndian(height, 2), .. BigEndian(width, 2), 3, 0, 0],
            "gif" => [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', .. LittleEndian(width, 2), .. LittleEndian(height, 2), 0, 0, 0],
            "webp" => [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P',
                (byte)'V', (byte)'P', (byte)'8', (byte)'X', 10, 0, 0, 0, 0, 0, 0, 0, .. LittleEndian(width - 1, 3), .. LittleEndian(height - 1, 3)],
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
        return Convert.ToBase64String(bytes);
    }

    private static byte[] BigEndian(int value, int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(value >> (8 * (length - 1 - i))))];

    private static byte[] LittleEndian(int value, int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(value >> (8 * i)))];

    private static string Text(int length) => new('x', length);

    // Text that compression does not shrink much.
    private static string RandomText(int length)
    {
        var random = new Random(42);
        return new string([.. Enumerable.Range(0, length).Select(_ => (char)random.Next('a', 'z' + 1))]);
    }

    // The folder of a project under ~/.claude/projects: its path, each character that is neither a letter nor a digit
    // replaced by '-' (documentation of Claude Code, Sessions).
    private static string ProjectName(string root) => NonAlphanumeric().Replace(root, "-");

    [GeneratedRegex("[^A-Za-z0-9]")]
    private static partial Regex NonAlphanumeric();

    private static string Decompress(string base64)
    {
        using var compressed = new MemoryStream(Convert.FromBase64String(base64));
        using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static async Task WriteAsync(string root, string path, string content)
    {
        var file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, content);
    }

    private async Task<string> JudgementAsync(string text)
    {
        var file = Path.Combine(_work, "judgement.md");
        await File.WriteAllTextAsync(file, text);
        return file;
    }

    // Records as the hook writes them, a second apart, in the order of the calls.
    private Task RecordAsync(
        string tool, string? target = null, int bytes = 0, int? subagentTokens = null, string? agentId = null, string? source = null,
        int? subagentToolUses = null, string eventName = "PostToolUse", int? offset = null, int? limit = null,
        string? toolUseId = null, string? model = null, int? durationMs = null, (int Width, int Height)[]? images = null,
        string? transcript = null, int? written = null, int? refused = null, string? version = null,
        (string Commit, string Path, int? Added)[]? committed = null)
    {
        var at = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc).AddSeconds(++_records).ToString("yyyyMMddTHHmmssfffffff");
        var shapes = images?.Select(image => new { width = image.Width, height = image.Height });
        var record = tool == "SessionStart"
            ? JsonSerializer.Serialize(new { at, @event = "SessionStart", source, model, transcript })
            : JsonSerializer.Serialize(new
            {
                at, @event = eventName, tool, target, bytes, offset, limit, toolUseId, subagentTokens, subagentToolUses, agentId,
                durationMs, images = shapes, written, refused, version,
                committed = committed?.Select(file => new { commit = file.Commit, path = file.Path, added = file.Added }),
            });
        return File.WriteAllTextAsync(Path.Combine(Records, $"{_records:D4}.json"), record);
    }

    // A record of an event without a tool: the end of a batch of tool calls, or the start of a turn.
    // The results of a batch are the bytes the model received for each call, by its tool_use_id.
    private Task EventAsync(string name, string? agentId = null, (string Id, int Bytes)[]? results = null)
    {
        var at = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc).AddSeconds(++_records).ToString("yyyyMMddTHHmmssfffffff");
        var record = JsonSerializer.Serialize(new
        {
            at, @event = name, agentId, results = results?.Select(result => new { id = result.Id, bytes = result.Bytes }),
        });
        return File.WriteAllTextAsync(Path.Combine(Records, $"{_records:D4}.json"), record);
    }

    private Task<ProcessResult> SummaryAsync() => Processes.PowerShellAsync(
        Path.Combine(RepositoryFiles.Root, "scripts", "Get-SessionConsumption.ps1"),
        ["-Scratchpad", Scratchpad, "-Root", Root, "-UserHome", Home], _work, TimeSpan.FromMinutes(1));

    // A session without chantier unless the options say otherwise.
    private Task<ProcessResult> SubmitAsync(string judgement, params string[] options) => Processes.PowerShellAsync(
        Path.Combine(RepositoryFiles.Root, "scripts", "Submit-SessionConsumption.ps1"),
        ["-Scratchpad", Scratchpad, "-Judgement", judgement, "-Root", Root, "-UserHome", Home,
            .. options.Contains("-Kind") ? options : ["-Kind", "question", .. options]], _work,
        TimeSpan.FromMinutes(1), GhEnvironment());

    private Dictionary<string, string> GhEnvironment() => new()
    {
        ["PATH"] = State + Path.PathSeparator + System.Environment.GetEnvironmentVariable("PATH"),
        ["FAKE_GH_STATE"] = State,
        // No real wait between two attempts of a gh call in the tests.
        ["GITHUB_RETRY_SECONDS"] = "0",
    };

    // gh as the scripts call it: the dispatch of the workflow recorded, the artifacts listed from a file and each report
    // downloaded from its own. Any other call fails, as an unexpected one should.
    private void WriteFakeGh()
    {
        const string script = """
            $ErrorActionPreference = 'Stop'
            $state = $env:FAKE_GH_STATE
            $call = $args -join ' '
            # GitHub refusing a call now and then (504): the number of calls still to refuse, whichever they are.
            $refusals = "$state/refusals.txt"
            if ((Test-Path $refusals) -and [int](Get-Content $refusals) -gt 0) {
                Set-Content $refusals ([int](Get-Content $refusals) - 1)
                throw 'HTTP 504: Gateway Timeout'
            }
            switch -Regex ($call) {
                '^api --method POST repos/\{owner\}/\{repo\}/actions/workflows/consumption-report\.yml/dispatches --input \S+$' {
                    Copy-Item $args[-1] "$state/dispatch.json"; break
                }
                '^api repos/\{owner\}/\{repo\}/actions/artifacts\?per_page=100 --paginate --slurp$' {
                    [IO.File]::ReadAllText("$state/artifacts.json"); break
                }
                '^api repos/\{owner\}/\{repo\}/pulls/\d+$' { [IO.File]::ReadAllText("$state/pull.json"); break }
                '^api repos/\{owner\}/\{repo\}/pulls/\d+/reviews\?per_page=100 --paginate --slurp$' {
                    [IO.File]::ReadAllText("$state/reviews.json"); break
                }
                '^api repos/\{owner\}/\{repo\}/actions/workflows/ci\.yml/runs\?event=pull_request&branch=chore%2Ftopic&per_page=100 --paginate --slurp$' {
                    [IO.File]::ReadAllText("$state/runs.json"); break
                }
                '^run download \d+ --name (?<name>\S+) --dir (?<dir>\S+)$' {
                    New-Item -ItemType Directory -Force $Matches['dir'] | Out-Null
                    Copy-Item "$state/reports/$($Matches['name']).md" (Join-Path $Matches['dir'] 'report.md'); break
                }
                default { throw "Unexpected gh call: $call" }
            }
            """;
        Directory.CreateDirectory(State);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(State, "gh.ps1"), script);
            return;
        }
        var gh = Path.Combine(State, "gh");
        File.WriteAllText(gh, $"#!/usr/bin/env pwsh\n{script}\n");
        File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
