using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The cost in dollars of a session (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md),
/// estimated from the usage its transcript and those of its subagents record for each request to the model, at the
/// prices of the API (scripts/consumption-prices.json); its share between the files of the repository the session
/// changed; and the data the treatment gathers from the reports for its analysis in dollars
/// (gestion-projet/gouvernance/traitement-des-releves-de-consommation.md).
/// </summary>
public sealed partial class ConsumptionScriptTests
{
    private string Transcript => Path.Combine(_work, "projects", "session.jsonl");

    [Fact]
    public async Task Hook_RecordsTheTranscriptOfTheSession()
    {
        // transcript_path, common to every hook (documentation of Claude Code, Hooks): where the usage of each request
        // to the model is.
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session", scratchpad_dir = Scratchpad, hook_event_name = "SessionStart", source = "startup",
            model = "claude-opus-5-5", transcript_path = Transcript,
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal(Transcript, record.GetProperty("transcript").GetString());
    }

    [Fact]
    public async Task Hook_RecordsWhatAWriteOrAnEditWrote()
    {
        // What a call writes is in its input, which stays in the context like its result: "é" takes two bytes.
        var payload = JsonSerializer.Serialize(new
        {
            session_id = "session",
            scratchpad_dir = Scratchpad,
            hook_event_name = "PostToolUse",
            tool_name = "Edit",
            tool_input = new { file_path = Path.Combine(Root, "src", "App.cs"), old_string = "abc", new_string = "défg" },
            tool_response = "ok",
        });

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Write-ConsumptionRecord.ps1"), [], _work,
            TimeSpan.FromMinutes(1), standardInput: payload);

        Assert.True(result.Succeeded, result.Output);
        var record = JsonDocument.Parse(await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Records)))).RootElement;
        Assert.Equal(5, record.GetProperty("written").GetInt32());
    }

    [Fact]
    public async Task Summary_EstimatesTheCost_FromTheUsageOfEachRequest_OnceEach_WithItsSubagents()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        // A message of the model is written on as many lines as it has blocks, each with its usage: counted once.
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 100_000, write1h: 200_000, read: 1_000_000, output: 50_000),
            Usage("m1", "claude-opus-5-5", input: 100_000, write1h: 200_000, read: 1_000_000, output: 50_000),
            """{"type":"user","message":{"role":"user","content":"x"}}""",
            "not json",
            Usage("m2", "claude-opus-5-5", write5m: 400_000, output: 100_000, webSearches: 10),
            // A message Claude Code makes up itself, without any request to the model.
            Usage("m0", "<synthetic>"));
        // A prompt of more than 100,000 tokens, cache included, is priced higher on Claude Haiku 5.5.
        await TranscriptAsync(SubagentTranscript("agent-a1"),
            Usage("s1", "claude-haiku-5-5", input: 20_000, read: 280_000, output: 38_000));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // m1: 0.4 + 1.6 + 0.2 + 1.0; m2: 2.0 + 2.0 + 0.1 for the searches; s1: 0.01 + 0.014 + 0.095.
        Assert.Contains("Coût estimé : 7.42 USD", result.Output);
        Assert.Contains("| `claude-opus-5-5` | standard | medium | 2 | 100000 | 400000 | 200000 | 1000000 | 150000 | 10 | 7.30 |", result.Output);
        Assert.Contains("| `claude-haiku-5-5` (sous-agents) | standard | medium | 1 | 20000 | 0 | 0 | 280000 | 38000 | 0 | 0.12 |", result.Output);
        Assert.DoesNotContain("synthetic", result.Output);
    }

    [Fact]
    public async Task Summary_PricesAFastRequest_AtTheRateOfTheFastMode()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000, speed: "fast"));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 8.00 USD", result.Output);
    }

    [Theory]
    [InlineData("claude-opus-5-6")]
    // The same version, by the date of its snapshot or by its context window.
    [InlineData("claude-opus-5-6-20261221")]
    [InlineData("claude-opus-5-6[1m]")]
    public async Task Summary_PricesAVersionOfAModel_AtItsOwnPrice(string model)
    {
        await RecordAsync("SessionStart", source: "startup", model: model, transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", model, input: 1_000_000, read: 10_000_000, at: "2026-12-28T10:00:00.000Z"));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 6.00 USD", result.Output);
    }

    [Fact]
    public async Task Summary_NeverPricesAVersionOfAModel_AtThePriceOfAnother()
    {
        // "claude-opus-5" begins the name of every later version of Opus 5, each of which has its own price.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-99", input: 1_000_000));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 0.00 USD", result.Output);
        Assert.Contains("1 requête(s) sans tarif connu (`claude-opus-5-99`)", result.Output);
    }

    [Theory]
    [InlineData("2026-10-06T23:59:59.000Z", "0.20")]
    [InlineData("2026-10-07T00:00:00.000Z", "0.10")]
    public async Task Summary_PricesARequest_AtThePriceInForceOnItsDay(string at, string cost)
    {
        // The cache reads of Claude Sonnet 5.5 went from 0.20 to 0.10 dollar per million tokens on 2026-10-07.
        await RecordAsync("SessionStart", source: "startup", model: "claude-sonnet-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-sonnet-5-5", read: 1_000_000, at: at));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Coût estimé : {cost} USD", result.Output);
    }

    [Fact]
    public async Task Summary_WithAFastRequestOfAModelWithoutAFastPrice_LeavesItOut_RatherThanAtTheStandardPrice()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-sonnet-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-sonnet-5-5", input: 1_000_000),
            Usage("m2", "claude-sonnet-5-5", input: 1_000_000, speed: "fast"));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 2.00 USD", result.Output);
        Assert.Contains("1 requête(s) sans tarif connu (`claude-sonnet-5-5` en mode rapide)", result.Output);
    }

    [Fact]
    public async Task Summary_SetsApartTheModesAndEffortLevels_WithTheirDefaults()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-6", transcript: Transcript);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-6", input: 1_000_000, effort: "high"),
            Usage("m2", "claude-opus-5-6", input: 1_000_000, speed: "fast", effort: "high"),
            // A request the transcript gives neither the mode nor the level of joins those of the defaults.
            Usage("m3", "claude-opus-5-6", input: 1_000_000),
            Usage("m4", "claude-opus-5-6", input: 1_000_000, speed: null, effort: null));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| Modèle | Mode | Niveau d'effort | Requêtes |", result.Output);
        Assert.Contains("| `claude-opus-5-6` | standard | high | 1 | 1000000 | 0 | 0 | 0 | 0 | 0 | 4.00 |", result.Output);
        Assert.Contains("| `claude-opus-5-6` | fast | high | 1 | 1000000 | 0 | 0 | 0 | 0 | 0 | 8.00 |", result.Output);
        Assert.Contains("| `claude-opus-5-6` | standard | medium | 2 | 2000000 | 0 | 0 | 0 | 0 | 0 | 8.00 |", result.Output);
        Assert.Contains("non indiqué par la transcription pour 1 requête(s)", result.Output);
    }

    [Fact]
    public async Task Summary_TakesTheModelFromTheTranscript_WhenTheStartOfTheSessionLacksIt()
    {
        // Claude Code may omit the model of SessionStart: the last request of the session gives it, never one of a
        // subagent, and the tier of its images with it.
        await RecordAsync("SessionStart", source: "startup", transcript: Transcript);
        await RecordAsync("Read", Path.Combine(Root, "capture.png"), 10, images: [(1920, 1080)]);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-6", input: 10),
            Usage("m2", "claude-haiku-4-5", input: 10),
            Usage("m0", "<synthetic>"));
        await TranscriptAsync(SubagentTranscript("agent-a1"), Usage("s1", "claude-opus-5-5", input: 10));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Modèle : claude-haiku-4-5.", result.Output);
        Assert.Contains($"| Découvert | Images | 1 | {52 * 30 + 4} | 0 |", result.Output);
    }

    [Fact]
    public async Task Prices_EachHaveTheirEffectiveDate_AndTheirCause()
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "consumption-prices.json")));

        Assert.All(document.RootElement.GetProperty("models").EnumerateObject(), model =>
        {
            var entries = model.Value.EnumerateArray().ToList();
            var dates = entries.Select(entry => entry.GetProperty("from").GetString()!).ToList();
            Assert.NotEmpty(dates);
            Assert.All(dates, date => Assert.True(DateOnly.TryParseExact(date, "yyyy-MM-dd", out _), $"{model.Name}: {date}"));
            // The price in force on a day is the last entry that began by then: they go from the oldest, each once.
            Assert.Equal(dates.Distinct().Order(StringComparer.Ordinal), dates);
            Assert.All(entries, entry =>
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("cause").GetString()), model.Name);
                Assert.True(entry.GetProperty("causeBasis").GetString() is "stated" or "assumed" or "unknown", model.Name);
            });
        });
    }

    [Fact]
    public async Task Summary_WithAModelWithoutPrice_SaysTheCostLeavesItOut()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000),
            Usage("m2", "claude-future-9", input: 1_000_000));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 4.00 USD", result.Output);
        Assert.Contains("`claude-future-9`", result.Output);
        Assert.Contains("sans tarif connu", result.Output);
    }

    [Fact]
    public async Task Summary_WithoutTheTranscript_SaysTheCostIsUnavailable()
    {
        // No hook gave the transcript, or Claude Code no longer writes it where it said: the rest of the report stands.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Path.Combine(_work, "missing.jsonl"));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé indisponible", result.Output);
        Assert.Contains("| Découvert | Code et tests | 1 | 40 | 0 |", result.Output);
    }

    [Fact]
    public async Task Summary_SharesTheCost_BetweenTheFilesTheSessionChanged()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", write5m: 400_000, output: 100_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Edit", Path.Combine(Root, "src", "App.cs"), 5, written: 50);
        await RecordAsync("Write", Path.Combine(Root, ".claude", "worktrees", "topic", "src", "New.cs"), 0, written: 250);
        // A file only read shares nothing when the session changed others: they are what it worked on.
        await RecordAsync("Read", Path.Combine(Root, "src", "Other.cs"), 1000);
        await EventAsync("PostToolBatch");
        await EventAsync("PostToolBatch");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // Each call weighs its tokens, read and written, times the requests that read them, its own included:
        // App.cs 40 × 3 + (2 + 20) × 3 = 186, New.cs 100 × 3 = 300, of 4.00 USD.
        Assert.Contains("### Répartition du coût entre fichiers", result.Output);
        Assert.Contains("| `src/App.cs` | 186 | 1.53 |", result.Output);
        Assert.Contains("| `src/New.cs` | 300 | 2.47 |", result.Output);
        Assert.DoesNotContain("src/Other.cs", Distribution(result.Output));
    }

    [Fact]
    public async Task Summary_SharesTheCost_WithTheFilesAMultiEditChanged()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("MultiEdit", Path.Combine(Root, "src", "App.cs"), 5, written: 50);
        await RecordAsync("Read", Path.Combine(Root, "src", "Other.cs"), 1000);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // The file it changed bears the whole cost, the file only read none of it: (2 + 20) × 1 = 22.
        Assert.Contains("| `src/App.cs` | 22 | 4.00 |", result.Output);
        Assert.DoesNotContain("src/Other.cs", Distribution(result.Output));
        Assert.Contains("| Écrit | Écritures | 1 |", result.Output);
    }

    [Fact]
    public async Task Summary_TakesAFailedWrite_ForNoChange()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Edit", Path.Combine(Root, "src", "App.cs"), 0, written: 50, eventName: "PostToolUseFailure");
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // The file stayed as read: the cost goes to the files read, and the second reading is a rereading.
        Assert.Contains("fichiers du dépôt lus, aucun n'ayant été modifié", result.Output);
        Assert.Contains("| `src/App.cs` | 2 | 40 |", result.Output);
    }

    [Fact]
    public async Task Summary_WeighsTheFilesOfASubagent_ByTheRequestsOfItsOwnContext()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Read", Path.Combine(Root, "src", "Sub.cs"), 100, agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");
        await EventAsync("PostToolBatch", agentId: "a1");

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        // Sub.cs stayed in the context of the subagent for its 3 requests that followed, besides its own: 40 × 4;
        // App.cs, in that of the session, which made none since.
        Assert.Contains("| `src/App.cs` | 40 | 0.80 |", result.Output);
        Assert.Contains("| `src/Sub.cs` | 160 | 3.20 |", result.Output);
    }

    [Fact]
    public async Task Summary_OfASessionThatChangedNothing_SharesTheCostBetweenTheFilesItRead()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));
        await RecordAsync("Read", Path.Combine(Root, "src", "App.cs"), 100);
        await RecordAsync("Read", Path.Combine(Root, "src", "Other.cs"), 300);
        await RecordAsync("Read", Path.Combine(Scratchpad, "notes.md"), 1000);

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("| `src/App.cs` | 40 | 1.00 |", result.Output);
        Assert.Contains("| `src/Other.cs` | 120 | 3.00 |", result.Output);
        Assert.DoesNotContain("notes.md", Distribution(result.Output));
    }

    [Fact]
    public async Task Submission_LeavesTheRequestsItPriced_ToNoOtherReport()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));

        var first = await SubmitAsync(await JudgementAsync(Judgement));
        Assert.True(first.Succeeded, first.Output);
        Assert.Contains("Coût estimé : 4.00 USD", DispatchedReport());
        await File.AppendAllTextAsync(Transcript, Usage("m2", "claude-opus-5-5", output: 100_000) + "\n");
        var next = await SummaryAsync();

        Assert.True(next.Succeeded, next.Output);
        Assert.Contains("Coût estimé : 2.00 USD", next.Output);
    }

    [Fact]
    public async Task Submission_LeavesTheRequestsOfAModelWithoutPrice_ToTheNextReport()
    {
        // Once its price is added, the report that follows counts them: the submission did not.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000),
            Usage("m2", "claude-future-9", input: 1_000_000));

        var first = await SubmitAsync(await JudgementAsync(Judgement));
        Assert.True(first.Succeeded, first.Output);
        Assert.Contains("`claude-future-9`", DispatchedReport());
        var next = await SummaryAsync();

        Assert.True(next.Succeeded, next.Output);
        Assert.Contains("`claude-future-9`", next.Output);
        Assert.Contains("sans tarif connu", next.Output);
    }

    [Fact]
    public async Task Summary_SetsTheCostOfTheReportApart_FromTheRequestThatStartedIt()
    {
        // The report started with its first summary, at 10:05: the request that ran it, the last of the session before,
        // and every request after it, a subagent's included, are the cost of the report; the others, that of the work.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await File.WriteAllTextAsync(ReportStart, "2026-11-29T10:05:00.0000000Z");
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000, at: "2026-11-29T10:00:00.000Z"),
            Usage("m2", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:04:59.000Z"),
            Usage("m3", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:06:00.000Z"));
        await TranscriptAsync(SubagentTranscript("agent-a1"),
            Usage("s1", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:01:00.000Z"),
            Usage("s2", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:07:00.000Z"));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 8.00 USD", result.Output);
        Assert.Contains("Coût du relevé : 3.00 USD, pour 3 requête(s) au modèle", result.Output);
        Assert.Contains("coût du travail : 5.00 USD ; surcoût du relevé : 60 % du coût du travail.", result.Output);
    }

    [Fact]
    public async Task Summary_TakesTheRequestThatStartedTheReport_EvenWithoutAPrice()
    {
        // The request that ran the summary is of a model without a price: it is still the one that started the
        // report, and the last priced request before it stays a request of the work.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await File.WriteAllTextAsync(ReportStart, "2026-11-29T10:05:00.0000000Z");
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000, at: "2026-11-29T10:00:00.000Z"),
            Usage("m2", "claude-future-9", input: 250_000, at: "2026-11-29T10:04:59.000Z"),
            Usage("m3", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:06:00.000Z"));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût du relevé : 1.00 USD, pour 2 requête(s) au modèle", result.Output);
        Assert.Contains("coût du travail : 4.00 USD ; surcoût du relevé : 25 % du coût du travail.", result.Output);
    }

    [Fact]
    public async Task Summary_WithoutAStartOfTheReport_StartsItWithItsOwnRequest()
    {
        // The first summary of a report marks its start: the request that ran it is the last of the session so far.
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000, at: Timestamp(DateTime.UtcNow.AddHours(-2))),
            Usage("m2", "claude-opus-5-5", input: 250_000, at: Timestamp(DateTime.UtcNow.AddHours(-1))));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.True(File.Exists(ReportStart));
        Assert.Contains("Coût du relevé : 1.00 USD, pour 1 requête(s) au modèle", result.Output);
        Assert.Contains("surcoût du relevé : 25 % du coût du travail.", result.Output);
    }

    [Fact]
    public async Task Summary_WithoutTheTimeOfTheRequests_SaysTheCostOfTheReportIsUnavailable()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await TranscriptAsync(Transcript, Usage("m1", "claude-opus-5-5", input: 1_000_000));

        var result = await SummaryAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût estimé : 4.00 USD", result.Output);
        Assert.Contains("Coût du relevé indisponible", result.Output);
    }

    [Fact]
    public async Task Submission_EndsTheReport_TheNextOneStartingAnew()
    {
        await RecordAsync("SessionStart", source: "startup", model: "claude-opus-5-5", transcript: Transcript);
        await File.WriteAllTextAsync(ReportStart, "2026-11-29T10:05:00.0000000Z");
        await TranscriptAsync(Transcript,
            Usage("m1", "claude-opus-5-5", input: 1_000_000, at: "2026-11-29T10:00:00.000Z"),
            Usage("m2", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:04:59.000Z"),
            Usage("m3", "claude-opus-5-5", input: 250_000, at: "2026-11-29T10:06:00.000Z"));

        var result = await SubmitAsync(await JudgementAsync(Judgement));

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Coût du relevé : 2.00 USD, pour 2 requête(s) au modèle", DispatchedReport());
        Assert.False(File.Exists(ReportStart));
    }

    [Fact]
    public async Task Gathering_WritesTheDataOfTheCostAnalysis_WithTheAxesOfEachFile()
    {
        await File.WriteAllTextAsync(Path.Combine(State, "artifacts.json"), """
            [{"artifacts": [
              {"id": 1, "name": "consumption-report-11", "created_at": "2026-11-25T09:00:00Z", "expired": false, "workflow_run": {"id": 11}},
              {"id": 2, "name": "consumption-report-12", "created_at": "2026-11-26T09:00:00Z", "expired": false, "workflow_run": {"id": 12}},
              {"id": 3, "name": "consumption-report-13", "created_at": "2026-11-27T09:00:00Z", "expired": false, "workflow_run": {"id": 13}}
            ]}]
            """);
        Directory.CreateDirectory(Path.Combine(State, "reports"));
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-11.md"), ChantierReport("first", 5, """
            Coût estimé : 7.42 USD, au prix de l'API.

            Coût du relevé : 0.42 USD, pour 3 requête(s) au modèle depuis celle qui a lancé sa première synthèse ; coût du travail : 7.00 USD ; surcoût du relevé : 6 % du coût du travail.

            ### Répartition du coût entre fichiers

            | Fichier | Poids | Coût estimé (USD) |
            | --- | ---: | ---: |
            | `src/Bdtheque.Api/Endpoints/AlbumEndpoints.cs` | 300 | 4.00 |
            | `src/Bdtheque.Frontend/Components/Merge/MergePanel.razor` | 200 | 2.42 |
            | `.speckit/fonctionnel/regles-metier/fusion-des-fiches.md` | 100 | 1.00 |
            """));
        // The second report of the same pull request: its state of the pull request is the latest.
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-12.md"), ChantierReport("second", 6,
            "Coût estimé indisponible : aucune transcription relevée."));
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-13.md"), """
            # Relevé de consommation d'une session

            - Relevé : third
            - Date : 2026-11-27T09:00:00Z
            - Nature : orchestrateur
            - Tickets : —
            - Pull Request : —
            - Environnement : poste

            ### Coût estimé

            Coût estimé : 1.25 USD, au prix de l'API.
            """);
        var output = Path.Combine(_work, "reports.md");
        var data = Path.Combine(_work, "costs.json");

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"),
            ["-Since", "2026-11-24", "-Output", output, "-CostData", data], _work, TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.True(result.Succeeded, result.Output);
        var costs = JsonDocument.Parse(await File.ReadAllTextAsync(data)).RootElement;
        var sessions = costs.GetProperty("sessions").EnumerateArray().ToDictionary(s => s.GetProperty("id").GetString()!);
        Assert.Equal(7.42m, sessions["first"].GetProperty("cost").GetDecimal());
        Assert.Equal(0.42m, sessions["first"].GetProperty("reportCost").GetDecimal());
        Assert.Equal("chantier", sessions["first"].GetProperty("kind").GetString());
        Assert.Equal(34, sessions["first"].GetProperty("pullRequest").GetInt32());
        Assert.Equal([12, 13], sessions["first"].GetProperty("issues").EnumerateArray().Select(i => i.GetInt32()));
        var files = sessions["first"].GetProperty("files").EnumerateArray().ToDictionary(f => f.GetProperty("path").GetString()!);
        Assert.Equal(4.00m, files["src/Bdtheque.Api/Endpoints/AlbumEndpoints.cs"].GetProperty("cost").GetDecimal());
        Assert.Equal("API", files["src/Bdtheque.Api/Endpoints/AlbumEndpoints.cs"].GetProperty("layer").GetString());
        Assert.Equal("Albums", files["src/Bdtheque.Api/Endpoints/AlbumEndpoints.cs"].GetProperty("part").GetString());
        Assert.Equal("Frontend", files["src/Bdtheque.Frontend/Components/Merge/MergePanel.razor"].GetProperty("layer").GetString());
        Assert.Equal("Fusion des fiches", files["src/Bdtheque.Frontend/Components/Merge/MergePanel.razor"].GetProperty("part").GetString());
        Assert.Equal("Spécification", files[".speckit/fonctionnel/regles-metier/fusion-des-fiches.md"].GetProperty("layer").GetString());
        Assert.Equal(JsonValueKind.Null, sessions["second"].GetProperty("cost").ValueKind);
        // The orchestrators, a category of their own, change no file of the application.
        Assert.Equal("orchestrateur", sessions["third"].GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, sessions["third"].GetProperty("pullRequest").ValueKind);
        Assert.Equal(1.25m, sessions["third"].GetProperty("cost").GetDecimal());
        Assert.Equal(JsonValueKind.Null, sessions["third"].GetProperty("reportCost").ValueKind);
        var pull = Assert.Single(costs.GetProperty("pullRequests").EnumerateArray().ToList());
        Assert.Equal(34, pull.GetProperty("number").GetInt32());
        Assert.Equal("feat(albums): fiche d'un album", pull.GetProperty("title").GetString());
        Assert.Equal("v0.2.0", pull.GetProperty("milestone").GetString());
        Assert.Equal(7, pull.GetProperty("changedFiles").GetInt32());
        Assert.Equal(120, pull.GetProperty("additions").GetInt32());
        Assert.Equal(30, pull.GetProperty("deletions").GetInt32());
        Assert.Equal(6, pull.GetProperty("commits").GetInt32());
        Assert.Equal(3, pull.GetProperty("ciRuns").GetInt32());
        Assert.Equal(1, pull.GetProperty("ciFailures").GetInt32());
        Assert.Equal(2, pull.GetProperty("codexReviews").GetInt32());
    }

    [Fact]
    public async Task Gathering_AddsTheNewReports_ToTheDataOfThePreviousTreatments()
    {
        // The reports expire after 30 days: the data of the analysis keep, from one treatment to the next, those of the
        // whole project, each report once, and each pull request as its latest report gives it.
        await File.WriteAllTextAsync(Path.Combine(State, "artifacts.json"), """
            [{"artifacts": [
              {"id": 1, "name": "consumption-report-11", "created_at": "2026-11-25T09:00:00Z", "expired": false, "workflow_run": {"id": 11}}
            ]}]
            """);
        Directory.CreateDirectory(Path.Combine(State, "reports"));
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-11.md"),
            ChantierReport("first", 6, "Coût estimé : 3.00 USD, au prix de l'API."));
        var previous = Path.Combine(_work, "previous.json");
        await File.WriteAllTextAsync(previous, """
            {"sessions": [
              {"id": "old", "date": "2026-10-01T09:00:00Z", "kind": "question", "environment": "poste", "issues": [], "pullRequest": null, "cost": 2.5, "files": []},
              {"id": "first", "date": "2026-11-25T09:00:00Z", "kind": "chantier", "environment": "poste", "issues": [12, 13], "pullRequest": 34, "cost": 3.0, "files": []}
             ],
             "pullRequests": [
              {"number": 34, "date": "2026-11-20T09:00:00Z", "title": "feat(albums): fiche d'un album", "milestone": "v0.2.0", "changedFiles": 2,
               "additions": 10, "deletions": 1, "commits": 4, "ciRuns": 1, "ciFailures": 0, "codexReviews": 1, "state": "Ouverte"},
              {"number": 20, "date": "2026-10-01T09:00:00Z", "title": "fix: x", "milestone": "v0.1.0", "changedFiles": 1,
               "additions": 1, "deletions": 1, "commits": 1, "ciRuns": 1, "ciFailures": 0, "codexReviews": 0, "state": "Fusionnée"}
             ]}
            """);
        var data = Path.Combine(_work, "costs.json");

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"),
            ["-Since", "2026-11-24", "-Output", Path.Combine(_work, "reports.md"), "-CostData", data, "-PreviousCostData", previous],
            _work, TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.True(result.Succeeded, result.Output);
        var costs = JsonDocument.Parse(await File.ReadAllTextAsync(data)).RootElement;
        Assert.Equal(["old", "first"], costs.GetProperty("sessions").EnumerateArray().Select(s => s.GetProperty("id").GetString()));
        var pulls = costs.GetProperty("pullRequests").EnumerateArray().ToDictionary(p => p.GetProperty("number").GetInt32());
        Assert.Equal(6, pulls[34].GetProperty("commits").GetInt32());
        Assert.Equal(1, pulls[20].GetProperty("commits").GetInt32());
    }

    [Fact]
    public async Task Gathering_BreaksTheCostDown_ByModelEffortAndMode()
    {
        var sessions = await GatherSessionsAsync(ChantierReport("first", 5, """
            Coût estimé : 13.00 USD, au prix de l'API.

            | Modèle | Mode | Niveau d'effort | Requêtes | Entrée | Écriture du cache (5 min) | Écriture du cache (1 h) | Lecture du cache | Sortie | Recherches web | Coût estimé (USD) |
            | --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
            | `claude-opus-5-6[1m]` | fast | high | 1 | 1000000 | 0 | 0 | 0 | 0 | 0 | 8.00 |
            | `claude-opus-5-6` (sous-agents) | standard | low | 1 | 1250000 | 0 | 0 | 0 | 0 | 0 | 5.00 |
            | `claude-future-9` | standard | low | 1 | 10 | 0 | 0 | 0 | 0 | 0 | — |
            """));

        // A model is named by its version, whatever the suffix; a request without a price has no cost to break down.
        Assert.Equal(
            [("claude-opus-5-6", false, "high", "fast", 8.00m), ("claude-opus-5-6", true, "low", "standard", 5.00m)],
            Models(sessions["first"]));
        Assert.Equal(13.00m, sessions["first"].GetProperty("cost").GetDecimal());
    }

    [Fact]
    public async Task Gathering_CorrectsAPublishedReport_ThatCountedAModelAtThePriceOfAnotherVersion()
    {
        // The reports published before the price of Claude Opus 5.6 was known counted it at that of Claude Opus 5, and
        // gave neither the mode nor the level: the analysis prices it again from its tokens, and brings what the report
        // derived from its cost to the same proportion.
        var sessions = await GatherSessionsAsync(ChantierReport("first", 5, """
            Coût estimé : 14.00 USD, au prix de l'API.

            | Modèle | Requêtes | Entrée | Écriture du cache (5 min) | Écriture du cache (1 h) | Lecture du cache | Sortie | Recherches web | Coût estimé (USD) |
            | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
            | `claude-opus-5-6` | 2 | 1000000 | 0 | 0 | 10000000 | 0 | 0 | 10.00 |
            | `claude-opus-5-5` (sous-agents) | 1 | 1000000 | 0 | 0 | 0 | 0 | 0 | 4.00 |

            Coût du relevé : 1.40 USD, pour 1 requête(s) au modèle.

            ### Répartition du coût entre fichiers

            | Fichier | Poids | Coût estimé (USD) |
            | --- | ---: | ---: |
            | `src/App.cs` | 300 | 14.00 |
            """, date: "2026-12-28T09:00:00Z"));

        Assert.Equal(
            [("claude-opus-5-6", false, "medium", "standard", 6.00m), ("claude-opus-5-5", true, "medium", "standard", 4.00m)],
            Models(sessions["first"]));
        Assert.Equal(10.00m, sessions["first"].GetProperty("cost").GetDecimal());
        Assert.Equal(1.00m, sessions["first"].GetProperty("reportCost").GetDecimal());
        Assert.Equal(10.00m, Assert.Single(sessions["first"].GetProperty("files").EnumerateArray().ToList()).GetProperty("cost").GetDecimal());
    }

    [Fact]
    public async Task Gathering_ClassesAReportNoLongerAccessible_UnderTheDefaults()
    {
        var sessions = await GatherSessionsAsync(ChantierReport("first", 5, "Coût estimé indisponible : aucune transcription relevée."), """
            {"sessions": [
              {"id": "expired", "date": "2026-10-01T09:00:00Z", "kind": "question", "environment": "poste", "issues": [], "pullRequest": null, "cost": 2.5, "files": []},
              {"id": "uncosted", "date": "2026-10-01T09:00:00Z", "kind": "question", "environment": "poste", "issues": [], "pullRequest": null, "cost": null, "files": []},
              {"id": "treated", "date": "2026-10-01T09:00:00Z", "kind": "question", "environment": "poste", "issues": [], "pullRequest": null, "cost": 3.0, "files": [],
               "models": [{"model": "claude-haiku-5-5", "subagent": false, "effort": "low", "speed": "standard", "cost": 3.0}]}
             ], "pullRequests": []}
            """);

        Assert.Equal([("claude-opus-5-5", false, "medium", "standard", 2.5m)], Models(sessions["expired"]));
        Assert.Empty(Models(sessions["uncosted"]));
        Assert.Equal([("claude-haiku-5-5", false, "low", "standard", 3.0m)], Models(sessions["treated"]));
        Assert.Empty(Models(sessions["first"]));
    }

    [Fact]
    public async Task Gathering_ReadsThePreviousData_FromTheDocumentsOfTheirArchive()
    {
        // Beyond some size, the agent cannot read the JSON back from the artifact: the documents of the archive, as the
        // database of the artifact saves them, one per line, give the same data.
        await GatherSessionsAsync(ChantierReport("first", 5, "Coût estimé : 3.00 USD, au prix de l'API."));
        var archive = await ArchiveAsync();

        var sessions = await GatherSessionsAsync(ChantierReport("second", 5, "Coût estimé : 1.00 USD, au prix de l'API."), archive);

        Assert.Equal(["first", "second"], sessions.Keys.Order());
        Assert.Equal(3.00m, sessions["first"].GetProperty("cost").GetDecimal());
    }

    [Theory]
    // A part of the archive missing, then one of another treatment: the previous reports would be lost without a word.
    [InlineData("\"parts\":1", "\"parts\":2", "Only 1 of the 2 parts")]
    [InlineData("\"sha256\":\"", "\"sha256\":\"0", "does not give back the data")]
    public async Task Gathering_RefusesAnArchiveThatDoesNotGiveItsDataBack(string original, string altered, string expected)
    {
        await GatherSessionsAsync(ChantierReport("first", 5, "Coût estimé : 3.00 USD, au prix de l'API."));
        var previous = Path.Combine(_work, "previous.txt");
        await File.WriteAllTextAsync(previous, (await ArchiveAsync()).Replace(original, altered));

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"),
            ["-Since", "2026-12-24", "-Output", Path.Combine(_work, "reports.md"), "-CostData", Path.Combine(_work, "costs.json"),
                "-PreviousCostData", previous], _work, TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains(expected, result.Output);
    }

    // The documents of the archive written beside the data, as the database of the artifact saves them in a file.
    private async Task<string> ArchiveAsync()
    {
        var documents = Directory.GetFiles(_work, "costs.archive-*.json");
        Assert.NotEmpty(documents);
        var lines = await Task.WhenAll(documents.Select(async file => $$"""{"id":"1","data":{{await File.ReadAllTextAsync(file)}},"version":1}"""));
        return string.Join('\n', lines) + "\n";
    }

    // The breakdown of the cost of a session: model, whether of its subagents, effort level, mode and cost.
    private static List<(string, bool, string, string, decimal)> Models(JsonElement session) =>
        [.. session.GetProperty("models").EnumerateArray().Select(entry => (
            entry.GetProperty("model").GetString()!, entry.GetProperty("subagent").GetBoolean(),
            entry.GetProperty("effort").GetString()!, entry.GetProperty("speed").GetString()!,
            entry.GetProperty("cost").GetDecimal()))];

    // The sessions of the data of the analysis, by identifier, once a report is gathered over the previous data.
    private async Task<Dictionary<string, JsonElement>> GatherSessionsAsync(string report, string? previousData = null)
    {
        await File.WriteAllTextAsync(Path.Combine(State, "artifacts.json"), """
            [{"artifacts": [
              {"id": 1, "name": "consumption-report-11", "created_at": "2026-12-28T09:00:00Z", "expired": false, "workflow_run": {"id": 11}}
            ]}]
            """);
        Directory.CreateDirectory(Path.Combine(State, "reports"));
        await File.WriteAllTextAsync(Path.Combine(State, "reports", "consumption-report-11.md"), report);
        var data = Path.Combine(_work, "costs.json");
        List<string> arguments = ["-Since", "2026-12-24", "-Output", Path.Combine(_work, "reports.md"), "-CostData", data];
        if (previousData is not null)
        {
            var previous = Path.Combine(_work, "previous.json");
            await File.WriteAllTextAsync(previous, previousData);
            arguments.AddRange(["-PreviousCostData", previous]);
        }

        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Get-ConsumptionReports.ps1"), [.. arguments], _work,
            TimeSpan.FromMinutes(1), GhEnvironment());

        Assert.True(result.Succeeded, result.Output);
        return JsonDocument.Parse(await File.ReadAllTextAsync(data)).RootElement.GetProperty("sessions").EnumerateArray()
            .ToDictionary(session => session.GetProperty("id").GetString()!);
    }

    // The section of a summary that shares the cost between the files.
    private static string Distribution(string output) =>
        output.Split("### Répartition du coût entre fichiers")[1].Split("###")[0];

    // A report of a chantier as the submission writes it, its cost section given.
    private static string ChantierReport(string id, int commits, string cost, string date = "2026-11-25T09:00:00Z") => $"""
        # Relevé de consommation d'une session

        - Relevé : {id}
        - Date : {date}
        - Nature : chantier
        - Tickets : #12, #13
        - Pull Request : #34
        - Environnement : poste

        ## Relevé chiffré

        ### Coût estimé

        {cost}

        ### Coût de la Pull Request

        - Fusionnée 3 h 30 min après son ouverture
        - Titre : feat(albums): fiche d'un album
        - Jalon : v0.2.0
        - Complexité : 7 fichier(s) modifié(s), +120 / -30 ligne(s)
        - Commits : {commits}
        - Exécutions du CI : 3, dont 1 en échec
        - Revues de Codex avec retours : 2

        ## Utile

        - Rien.
        """;

    // The transcript of a subagent, in the folder of the session named after its transcript (documentation of Claude
    // Code, Sessions).
    private string SubagentTranscript(string name) =>
        Path.Combine(Path.GetDirectoryName(Transcript)!, Path.GetFileNameWithoutExtension(Transcript), "subagents", $"{name}.jsonl");

    // The start of the report under way, which its first summary marks.
    private string ReportStart => Path.Combine(Records, "report-start.txt");

    // A time as the transcript writes it.
    private static string Timestamp(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task TranscriptAsync(string path, params string[] lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllLinesAsync(path, lines);
    }

    // A line of a transcript for a message of the model, with its usage as Claude Code records it.
    private static string Usage(
        string id, string model, int input = 0, int write5m = 0, int write1h = 0, int read = 0, int output = 0,
        int webSearches = 0, string? speed = "standard", string? at = null, string? effort = "medium") => JsonSerializer.Serialize(new
        {
            type = "assistant",
            timestamp = at,
            effort,
            message = new
            {
                id, model, role = "assistant",
                usage = new
                {
                    input_tokens = input,
                    cache_creation_input_tokens = write5m + write1h,
                    cache_read_input_tokens = read,
                    output_tokens = output,
                    server_tool_use = new { web_search_requests = webSearches, web_fetch_requests = 0 },
                    cache_creation = new { ephemeral_1h_input_tokens = write1h, ephemeral_5m_input_tokens = write5m },
                    inference_geo = "global",
                    speed,
                },
            },
        });
}
