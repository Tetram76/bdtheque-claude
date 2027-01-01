using System.Globalization;
using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The requests to the model that read a result again after a compaction: those of a result the compaction kept as it was
/// go on counting, those of a result its summary replaced stop
/// (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md).
/// </summary>
public sealed partial class ConsumptionScriptTests
{
    private const string UnknownKept = "compactage(s) dont la transcription ne donne pas les messages conservés";

    [Theory]
    [InlineData(null)]
    [InlineData("a1")]
    public async Task Summary_CountsTheRequestsAfterACompaction_OfTheResultsItKeptOnly(string? agent)
    {
        await TranscriptAsync(Transcript);
        await ReadAsync("Dropped", agent);
        await ReadAsync("Kept", agent);
        await CompactAsync(agent, "Kept");
        await EventAsync("PostToolBatch", agent);
        await EventAsync("PostToolBatch", agent);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        AssertRequests(result, "Dropped", 2);
        AssertRequests(result, "Kept", 1 + 2);
        Assert.DoesNotContain(UnknownKept, result.Output);
    }

    [Fact]
    public async Task Summary_CountsTheRequestsOfAResult_UntilTheCompactionThatDropsIt()
    {
        await TranscriptAsync(Transcript);
        await ReadAsync("KeptOnce");
        await ReadAsync("KeptTwice");
        await CompactAsync(null, "KeptOnce", "KeptTwice");
        await ReadAsync("Late");
        await CompactAsync(null, "KeptTwice");
        await EventAsync("PostToolBatch");
        await EventAsync("UserPromptSubmit");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        AssertRequests(result, "KeptOnce", 2 + 1);
        AssertRequests(result, "KeptTwice", 1 + 1 + 2);
        AssertRequests(result, "Late", 1);
        Assert.Contains("3 appels d'outils, 1 tour(s), 5 requête(s) au modèle, 2 compactage(s)", result.Output);
    }

    // A transcript may hold compactions that no record tells of: those of a session that began before the hook did.
    [Fact]
    public async Task Summary_MatchesACompactionWithItsOwnBoundary_WhateverTheOthersOfTheTranscript()
    {
        await TranscriptAsync(Transcript, Boundary("2026-11-29T08:00:00.000Z", "Dropped-result"));
        await ReadAsync("Dropped");
        await ReadAsync("Kept");
        await CompactAsync(null, "Kept");
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        AssertRequests(result, "Dropped", 2);
        AssertRequests(result, "Kept", 1 + 1);
    }

    // The format of the transcript is internal to Claude Code: whatever it becomes, the report stands, and says what it
    // could not tell.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("""{"subtype":"compact_boundary",""")]
    [InlineData("""{"subtype":"compact_boundary"}""")]
    [InlineData("""{"subtype":"compact_boundary","timestamp":"2026-11-29T10:00:03.500Z"}""")]
    [InlineData("""{"subtype":"compact_boundary","timestamp":"2026-11-29T10:00:03.500Z","compactMetadata":{"preservedMessages":"all"}}""")]
    [InlineData("""{"subtype":"compact_boundary","timestamp":"2026-11-29T08:00:00.000Z","compactMetadata":{"preservedMessages":{"uuids":["App-result"]}}}""")]
    public async Task Summary_WithoutTheMessagesACompactionKept_CountsThemAsGone_AndSaysSo(string? boundary)
    {
        if (boundary is not null)
            await TranscriptAsync(Transcript);
        await ReadAsync("App");
        await RecordAsync("SessionStart", source: "compact", transcript: Transcript);
        if (boundary is not null)
            await File.AppendAllTextAsync(Transcript, boundary + "\n");
        await EventAsync("PostToolBatch");
        await EventAsync("UserPromptSubmit");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        AssertRequests(result, "App", 1);
        Assert.Contains("1 appels d'outils, 1 tour(s), 3 requête(s) au modèle, 1 compactage(s)", result.Output);
        Assert.Contains($"1 {UnknownKept}", result.Output);
    }

    private static void AssertRequests(ProcessResult result, string name, int requests) =>
        Assert.Contains($"| `src/{name}.cs` | Read | Code et tests | 40 | {requests} |", result.Output);

    private string AgentTranscript(string? agent) => agent is null ? Transcript : SubagentTranscript($"agent-{agent}");

    // A file read, in a batch of its own, recorded by the hook and written in the transcript of its agent.
    private async Task ReadAsync(string name, string? agent = null)
    {
        await RecordAsync("Read", Path.Combine(Root, "src", $"{name}.cs"), 100, agentId: agent, toolUseId: name);
        await EventAsync("PostToolBatch", agent, [(name, 100)]);
        await AppendAsync(agent, JsonSerializer.Serialize(new
        {
            type = "user",
            message = new { role = "user", content = new[] { new { type = "tool_result", tool_use_id = name } } },
            uuid = $"{name}-result",
        }));
    }

    // Claude Code dates the boundary within a few seconds of the hook of the compaction, which the session records.
    private async Task CompactAsync(string? agent, params string[] kept)
    {
        await RecordAsync("SessionStart", source: "compact", transcript: Transcript, agentId: agent);
        var at = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc).AddSeconds(_records + 0.5);
        await AppendAsync(agent, Boundary(
            at.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture), [.. kept.Select(name => $"{name}-result")]));
    }

    private static string Boundary(string at, params string[] kept) => JsonSerializer.Serialize(new
    {
        type = "system",
        subtype = "compact_boundary",
        timestamp = at,
        compactMetadata = new { preservedMessages = new { uuids = kept } },
    });

    private async Task AppendAsync(string? agent, string line)
    {
        var transcript = AgentTranscript(agent);
        Directory.CreateDirectory(Path.GetDirectoryName(transcript)!);
        await File.AppendAllTextAsync(transcript, line + "\n");
    }
}
