namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The readings .claude/hooks/Confirm-DocumentationRead.ps1 holds for made after a compaction: those of the messages the
/// compaction kept as they are, and, in doubt, none (choix-implementation/outillage/lecture-imposee.md).
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DocumentationReadCompactionTests : DocumentationReadHookFixture
{
    private const string EveryDocument = $"À lire avant cette modification : {Concept}, {Page}";

    [Fact]
    public async Task Compaction_ConcernsItsOwnContextOnly()
    {
        await ReadEveryDocumentAsync();
        await ReadEveryDocumentAsync("sub");

        await CompactAsync(keptCalls: 0);

        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));
        Assert.Null(await ChangeRefusalAsync(Code, agent: "sub"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sub")]
    public async Task ReadingKeptByTheCompaction_StillCounts(string? agent)
    {
        await ReadEveryDocumentAsync(agent);

        await CompactAsync(keptCalls: 1, agent);

        Assert.Equal($"À lire avant cette modification : {Concept}", await ChangeRefusalAsync(Code, agent));
        await ReadAsync(Concept, agent: agent);
        Assert.Null(await ChangeRefusalAsync(Code, agent));
    }

    [Fact]
    public async Task DocumentKeptInPart_IsToReadForItsOtherLinesOnly()
    {
        await ReadAsync(Concept, first: 1, count: 4);
        await ReadAsync(Concept, first: 5, count: 6);
        await ReadAsync(Page);

        await CompactAsync(keptCalls: 2);

        Assert.Equal($"À lire avant cette modification : {Concept} (lignes 1-4)", await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task ReadingKeptOnce_IsForgottenByTheCompactionThatDropsIt()
    {
        await ReadEveryDocumentAsync();
        await CompactAsync(keptCalls: 2);
        Assert.Null(await ChangeRefusalAsync(Code));

        await CompactAsync(keptCalls: 0);

        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));
    }

    // An edit holds what it replaced, never the rest of the document: the reading it relies on must be there too.
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public async Task DocumentTheAgentChanged_CountsWithTheReadingOfTheVersionItChanged(int keptCalls, bool known)
    {
        await ReadAsync(Concept);
        await ReadAsync(Page);
        await EditAsync(Concept, "Règle.", "Règle précisée.");

        await CompactAsync(keptCalls);

        Assert.Equal(known ? null : $"À lire avant cette modification : {Concept}", await ChangeRefusalAsync(Code));
    }

    // Each reading of the version it changed is enough: that a compaction drops one leaves the other.
    [Fact]
    public async Task DocumentTheAgentReadTwiceThenChanged_CountsWithTheReadingKept()
    {
        await ReadAsync(Page);
        await ReadAsync(Concept);
        await ReadAsync(Page);
        await ReadAsync(Concept);
        await EditAsync(Concept, "Règle.", "Règle précisée.");
        await EditAsync(Concept, "précisée", "bien précisée");

        await CompactAsync(keptCalls: 4);
        Assert.Null(await ChangeRefusalAsync(Code));

        // The changes alone, kept without any reading, do not hold the document.
        await CompactAsync(keptCalls: 2);
        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));
    }

    // Claude Code writes the boundary after the hook, and the transcript may lag.
    [Fact]
    public async Task BoundaryNotWrittenYet_LeavesTheReadingsAside_UntilItIs()
    {
        await ReadEveryDocumentAsync();
        await CompactAsync(keptCalls: 2);

        await RunPostCompactAsync();
        // The boundary of the previous compaction says nothing of this one.
        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));

        AppendBoundary(keptCalls: 2);
        Assert.Null(await ChangeRefusalAsync(Code));
    }

    // The format of the transcript is internal to Claude Code: whatever it becomes, no text gone is held for read.
    [Theory]
    [InlineData("""{ "subtype":"compact_boundary" }""")]
    [InlineData("""{ "subtype":"compact_boundary","compactMetadata":{ "preservedMessages":"all" } }""")]
    [InlineData("""{ "subtype":"compact_boundary",""")]
    public async Task BoundaryOfAnotherFormat_ForgetsEveryReading(string boundary)
    {
        await ReadEveryDocumentAsync();
        await RunPostCompactAsync();
        File.AppendAllText(Transcript(), boundary + "\n");

        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));
    }

    [Fact]
    public async Task BoundaryThatCannotBeRead_IsRecordedOnce_ForTheConsumptionReport()
    {
        await ReadEveryDocumentAsync();
        await RunPostCompactAsync();
        File.AppendAllText(Transcript(), """{ "subtype":"compact_boundary",""" + "\n");

        await ChangeRefusalAsync(Code);
        await ChangeRefusalAsync(Code);

        var records = Directory.GetFiles(Path.Combine(Scratchpad, "consumption"), "*.json").Select(File.ReadAllText);
        Assert.Contains("Compaction in the transcript: ", Assert.Single(records, record => record.Contains("\"error\"", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TranscriptMissing_ForgetsEveryReading()
    {
        await ReadEveryDocumentAsync();
        File.Delete(Transcript());

        await RunPostCompactAsync();

        Assert.Equal(EveryDocument, await ChangeRefusalAsync(Code));
    }

    private async Task ReadEveryDocumentAsync(string? agent = null)
    {
        await ReadAsync(Concept, agent: agent);
        await ReadAsync(Page, agent: agent);
    }
}
