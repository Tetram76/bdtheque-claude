using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The watch of the sessions of a batch on the machine (scripts/Watch-BatchSessions.ps1,
/// gestion-projet/gouvernance/chantiers-en-parallele.md): it ends, and so wakes the orchestrator, only when a session
/// becomes inactive after the moment the orchestrator last examined them, or at its bound. Claude Code is replaced by
/// transcripts written here, in a folder of projects of their own, their last write dated by the test: what the script
/// decides depends on those dates, never on the time a run takes.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class BatchSessionsWatchScriptTests : IDisposable
{
    private static readonly string Script = Path.Combine(RepositoryFiles.Root, "scripts", "Watch-BatchSessions.ps1");

    private static readonly string EndedTurn = Line(new { type = "assistant", message = new { stop_reason = "end_turn", content = new[] { new { type = "text" } } } });

    private static readonly string ToolCall = Line(new { type = "assistant", message = new { stop_reason = "tool_use", content = new[] { new { type = "tool_use" } } } });

    private static readonly string ToolResult = Line(new { type = "user", message = new { content = new[] { new { type = "tool_result" } } } });

    private static readonly string StopHooks = Line(new { type = "system", subtype = "stop_hook_summary" });

    private static readonly string Title = Line(new { type = "custom-title", customTitle = "#1 chantier" });

    private readonly string _work = Path.Combine(Path.GetTempPath(), $"bdtheque-watch-{Guid.NewGuid():N}");

    private readonly DateTime _now = DateTime.UtcNow;

    public BatchSessionsWatchScriptTests() => Directory.CreateDirectory(Projects);

    private string Projects => Path.Combine(_work, "projects");

    public void Dispose() => Directory.Delete(_work, recursive: true);

    [Fact]
    public async Task ReportsASession_WhoseTurnEndedAfterTheLastExamination()
    {
        // Its turn ended while the orchestrator checked the other sessions, before the watch started: never judged.
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "session", _now.AddSeconds(-30), ToolCall, ToolResult, EndedTurn, StopHooks, Title);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-5));

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Inactive session: {worktree}", result.Output);
        Assert.Contains("turn ended", result.Output);
    }

    [Fact]
    public async Task IgnoresASession_AlreadyInactiveWhenLastExamined_UntilItWritesAgain()
    {
        // The orchestrator judged it at its last examination (waiting for the user, a run, a review): woken again for
        // the same state, it would only be woken in a loop.
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "session", _now.AddMinutes(-20), ToolCall, ToolResult, EndedTurn);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-1), timeoutSeconds: 3);

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("Inactive session", result.Output);
        Assert.Contains("No session became inactive within", result.Output);
    }

    [Fact]
    public async Task ReportsASession_SilentInTheMiddleOfATurn_BeyondTheStallDelay()
    {
        // A tool call that never ends, a question to the user that waits: the turn is not over, but nothing moves.
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "session", _now.AddMinutes(-20), ToolCall);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-10), stallSeconds: 900);

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Inactive session: {worktree}", result.Output);
        Assert.Contains("silent in the middle of a turn", result.Output);
    }

    [Fact]
    public async Task ReportsASession_WhenItBecomesInactiveDuringTheWatch()
    {
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "session", _now, ToolCall);

        var result = await WatchAsync([worktree], since: _now, stallSeconds: 2);

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Inactive session: {worktree}", result.Output);
    }

    [Fact]
    public async Task KeepsWatchingASession_WhoseSubagentStillWrites()
    {
        // The transcript of the session is silent while a subagent works: the subagent writes its own.
        var worktree = Worktree("chantier-1");
        var transcript = Transcript(worktree, "session", _now.AddMinutes(-20), ToolCall);
        var subagent = Path.Combine(Path.ChangeExtension(transcript, null), "subagents", "agent-1.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(subagent)!);
        File.WriteAllText(subagent, ToolCall);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-10), stallSeconds: 900, timeoutSeconds: 3);

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("Inactive session", result.Output);
    }

    [Fact]
    public async Task ReadsTheLatestTranscriptOfTheFolder()
    {
        // The app reuses the folders of the worktrees: the folder of a session may hold the transcript of an older one.
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "older", _now.AddHours(-2), ToolCall);
        Transcript(worktree, "current", _now.AddSeconds(-1), ToolCall);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-10), stallSeconds: 900, timeoutSeconds: 3);

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("Inactive session", result.Output);
    }

    [Fact]
    public async Task FindsTheEndOfTheTurn_BeforeALargeLine()
    {
        // The last lines of a transcript may be large (a request kept by Claude Code): the end of the turn lies before.
        var worktree = Worktree("chantier-1");
        var large = Line(new { type = "api-request-blob", message = new string('x', 300_000) });
        Transcript(worktree, "session", _now.AddSeconds(-30), ToolCall, EndedTurn, large);

        var result = await WatchAsync([worktree], since: _now.AddMinutes(-5));

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("turn ended", result.Output);
    }

    [Fact]
    public async Task ReportsOnlyTheInactiveSessions_AmongThoseWatched()
    {
        var idle = Worktree("chantier-1");
        var busy = Worktree("chantier-2");
        Transcript(idle, "idle", _now.AddSeconds(-30), EndedTurn);
        Transcript(busy, "busy", _now.AddSeconds(-1), ToolCall);

        var result = await WatchAsync([idle, busy], since: _now.AddMinutes(-5), stallSeconds: 900);

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains($"Inactive session: {idle}", result.Output);
        Assert.DoesNotContain($"Inactive session: {busy}", result.Output);
    }

    [Fact]
    public async Task Fails_ForAWorktreeWithoutTranscript_NamingIt()
    {
        var worktree = Worktree("chantier-1");

        var result = await WatchAsync([worktree], since: _now);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains(worktree, result.Output);
        Assert.Contains(ProjectName(worktree), result.Output);
    }

    [Fact]
    public async Task Fails_WithoutTheMomentOfTheLastExamination()
    {
        // Its start in its place would take a session that stopped during the examination as judged.
        var worktree = Worktree("chantier-1");
        Transcript(worktree, "session", _now.AddSeconds(-30), ToolCall, ToolResult, EndedTurn);

        var result = await Processes.RunAsync("pwsh",
            [
                "-NoLogo", "-NoProfile", "-NonInteractive", "-Command",
                // A missing parameter is not a terminating error of -Command, which would exit with 0.
                $"$ErrorActionPreference = 'Stop'; & {Quote(Script)} -Worktree {Quote(worktree)} -ProjectsRoot {Quote(Projects)}",
            ],
            _work, TimeSpan.FromSeconds(60));

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("Since", result.Output);
        Assert.DoesNotContain("Watching", result.Output);
    }

    private string Worktree(string name) => Path.Combine(_work, "worktrees", name);

    private string Transcript(string worktree, string session, DateTime lastWrite, params string[] lines)
    {
        var folder = Path.Combine(Projects, ProjectName(worktree));
        Directory.CreateDirectory(folder);
        var transcript = Path.Combine(folder, $"{session}.jsonl");
        File.WriteAllText(transcript, string.Concat(lines));
        File.SetLastWriteTimeUtc(transcript, lastWrite);
        return transcript;
    }

    // Called as the orchestrator calls it, from PowerShell: the worktrees are an array, which -File cannot pass.
    private Task<ProcessResult> WatchAsync(
        string[] worktrees, DateTime since, int stallSeconds = 900, int timeoutSeconds = 60) =>
        Processes.RunAsync("pwsh",
            [
                "-NoLogo", "-NoProfile", "-NonInteractive", "-Command",
                $"& {Quote(Script)} -Worktree {string.Join(',', worktrees.Select(Quote))} -ProjectsRoot {Quote(Projects)} " +
                $"-Since {Quote(since.ToString("O"))} -PollSeconds 1 -GraceSeconds 5 -StallSeconds {stallSeconds} " +
                $"-TimeoutSeconds {timeoutSeconds}; exit $LASTEXITCODE",
            ],
            _work, TimeSpan.FromSeconds(timeoutSeconds + 60));

    private static string Quote(string text) => $"'{text.Replace("'", "''")}'";

    private static string Line(object entry) => JsonSerializer.Serialize(entry) + "\n";

    private static string ProjectName(string path) => NonAlphanumeric().Replace(path, "-");

    [GeneratedRegex("[^A-Za-z0-9]")]
    private static partial Regex NonAlphanumeric();
}
