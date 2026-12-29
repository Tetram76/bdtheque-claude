using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// .claude/hooks/Confirm-DocumentationRead.ps1 as Claude Code runs it: the change of a file is refused until the agent
/// that makes it has read, in full and in their version on the disk, the documents that govern it
/// (choix-implementation/outillage/lecture-imposee.md).
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DocumentationReadHookTests : DocumentationReadHookFixture
{
    [Theory]
    [InlineData("Edit", "file_path")]
    [InlineData("Write", "file_path")]
    [InlineData("MultiEdit", "file_path")]
    [InlineData("NotebookEdit", "notebook_path")]
    public async Task Change_IsRefused_NamingOnlyTheDocumentsNotRead(string tool, string field)
    {
        await ReadAsync(Concept);

        Assert.Equal($"À lire avant cette modification : {Page}", await RefusalAsync(tool, new() { [field] = Full(Code) }));
    }

    [Fact]
    public async Task Change_OnceEveryDocumentIsRead_PassesSilently()
    {
        await ReadAsync(Concept);
        await ReadAsync(Page);

        Assert.Null(await ChangeRefusalAsync(Code));
        Assert.Null(await ChangeRefusalAsync("src/New.cs"));
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("../outside.txt")]
    public async Task Change_OfAFileNothingGoverns_PassesSilently(string file) => Assert.Null(await ChangeRefusalAsync(file));

    [Fact]
    public async Task LinkOfAPage_ImposesNoReading()
    {
        await ReadAsync(Concept);

        Assert.Null(await ChangeRefusalAsync("src/Lib.cs"));
    }

    [Fact]
    public async Task CutReading_IsNotAReadingInFull_UntilItsRestIsRead()
    {
        await ReadAsync(Page);
        await ReadAsync(Concept, first: 1, count: 4);

        Assert.Equal($"À lire avant cette modification : {Concept} (lignes 5-10)", await ChangeRefusalAsync(Code));

        await ReadAsync(Concept, first: 5, count: 6);
        Assert.Null(await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task DocumentWithWindowsLineEndings_IsReadLikeAnyOther()
    {
        File.WriteAllText(Full(Concept), "\uFEFF" + File.ReadAllText(Full(Concept)).Replace("\n", "\r\n", StringComparison.Ordinal));
        await ReadAsync(Page);
        await ReadAsync(Concept);

        Assert.Null(await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task DocumentChangedSinceItsReading_IsToReadAgain()
    {
        await ReadAsync(Page);
        await ReadAsync(Concept);
        File.AppendAllText(Full(Concept), "Autre règle.\n");

        Assert.Equal($"À lire avant cette modification : {Concept}", await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task ReadingOfAnotherAgent_DoesNotCount()
    {
        await ReadAsync(Page);
        await ReadAsync(Concept);

        Assert.Contains(Concept, await ChangeRefusalAsync(Code, agent: "sub"), StringComparison.Ordinal);

        await ReadAsync(Page, agent: "sub");
        await ReadAsync(Concept, agent: "sub");
        Assert.Null(await ChangeRefusalAsync(Code, agent: "sub"));
    }

    [Fact]
    public async Task Compaction_ForgetsTheReadingsOfItsContextOnly()
    {
        foreach (var agent in new[] { null, "sub" })
        {
            await ReadAsync(Page, agent: agent);
            await ReadAsync(Concept, agent: agent);
        }

        Assert.Null(await RunAsync(new() { ["hook_event_name"] = "PostCompact" }));

        Assert.NotNull(await ChangeRefusalAsync(Code));
        Assert.Null(await ChangeRefusalAsync(Code, agent: "sub"));
    }

    [Fact]
    public async Task DocumentTheAgentChangedItself_IsNotToReadAgain_ByItAlone()
    {
        foreach (var agent in new[] { null, "sub" })
        {
            await ReadAsync(Page, agent: agent);
            await ReadAsync(Concept, agent: agent);
        }

        await EditAsync(Concept, "Règle.", "Règle précisée.");

        Assert.Null(await ChangeRefusalAsync(Code));
        Assert.Contains(Concept, await ChangeRefusalAsync(Code, agent: "sub"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DocumentTheAgentChanged_FromAVersionItHadNotRead_IsToReadAgain()
    {
        await ReadAsync(Page);
        await ReadAsync(Concept);
        File.AppendAllText(Full(Concept), "Règle d'une autre session.\n");

        await EditAsync(Concept, "Règle.", "Règle précisée.");

        Assert.Contains(Concept, await ChangeRefusalAsync(Code), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DocumentTheAgentWroteInFull_IsNotToReadAgain()
    {
        await ReadAsync(Page);
        const string text = "---\ntitle: 'Code'\napplies_to:\n  - 'src/**'\n---\n\n# Réécrit\n";
        Git.Write(Concept, text);
        await RunAsync(ToolEvent("PostToolUse", "Write", new() { ["file_path"] = Full(Concept), ["content"] = text }, response: new() { ["content"] = text }));

        Assert.Null(await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task ReadingAGovernedFile_AnnouncesEachDocumentOnce_AndNeverBlocks()
    {
        Assert.Equal($"À lire avant de modifier {Code} : {Concept}, {Page}", Context(await ReadAsync(Code)));
        Assert.Null(await ReadAsync(Code));
        Assert.Null(await ReadAsync("src/Lib.cs"));
        // Another agent has its own context, where nothing was announced.
        Assert.NotNull(await ReadAsync("src/Lib.cs", agent: "sub"));
    }

    [Fact]
    public async Task ReadingADocument_AnnouncesNothing()
    {
        Assert.Null(await ReadAsync(Concept));
        Assert.Null(await ReadAsync(Page));
    }

    // A failure that let the change through would leave the lock silently absent.
    [Fact]
    public async Task Failure_RefusesTheChange_AndSaysWhy()
    {
        var readings = Directory.CreateDirectory(Path.Combine(Scratchpad, "documentation-reads", "agents", "session", "readings")).FullName;
        File.WriteAllText(Path.Combine(readings, "broken.json"), "{ broken");

        Assert.StartsWith("Contrôle de la lecture de la documentation en échec : ", await ChangeRefusalAsync(Code), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachOutput_IsRecorded_ForTheConsumptionReport()
    {
        await ReadAsync(Code);
        await ChangeRefusalAsync(Code);
        await ReadAsync(Concept);

        var records = Directory.GetFiles(Path.Combine(Scratchpad, "consumption"), "*.json").Order(StringComparer.Ordinal)
            .Select(file => JsonDocument.Parse(File.ReadAllText(file)).RootElement).ToList();
        Assert.Equal(2, records.Count);
        Assert.All(records, record => Assert.Equal("HookOutput", record.GetProperty("event").GetString()));
        Assert.All(records, record => Assert.True(record.GetProperty("bytes").GetInt32() > 0));
        // The attempt that was refused is written again: its text weighs in the context for nothing.
        Assert.Equal(0, records[0].GetProperty("refused").GetInt32());
        Assert.Equal("new text".Length, records[1].GetProperty("refused").GetInt32());
    }
}
