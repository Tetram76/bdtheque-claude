using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// A working copy with a file of code that a concept and a page govern, and the hook of the readings as Claude Code runs
/// it, for each event of a session.
/// </summary>
public abstract class DocumentationReadHookFixture : IAsyncLifetime
{
    private protected const string Code = "src/App.cs";
    private protected const string Concept = ".speckit/code.md";
    private protected const string Page = "docs/tech/app.md";
    private protected const string Maintenance = ".speckit/maintenance.md";

    private readonly List<(string? Agent, string Id)> _calls = [];

    private protected string Scratchpad { get; } = Directory.CreateTempSubdirectory("bdtheque-read-hook-").FullName;
    private protected GitFixture Git { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Git = await GitFixture.CreateAsync();
        Git.Write(Concept, "---\ntitle: 'Code'\napplies_to:\n  - 'src/**'\n---\n\n# Code\n\nRègle.\n");
        Git.Write(Maintenance, "---\ntitle: 'Maintenance'\napplies_to:\n  - '.speckit/**'\n---\n\n# Maintenance\n");
        // The link of a page describes a file for the impact of a change, never for the lock.
        Git.Write(Page, "---\ntitle: 'App'\ncode:\n  - 'src/App.cs'\n---\n\n# App\n\n[Lib](../../src/Lib.cs)\n");
        Git.Write(Code, "class App;\n");
        Git.Write("src/Lib.cs", "class Lib;\n");
        Git.Write("README.md", "# Projet\n");
        await Git.CommitAsync("base");
    }

    public async Task DisposeAsync()
    {
        await Git.DisposeAsync();
        Directory.Delete(Scratchpad, recursive: true);
    }

    private protected string Full(string path) => Path.GetFullPath(Path.Combine(Git.Root, path));

    // The Read tool numbers the lines a trailing newline separates, the last, empty one included.
    private protected Task<JsonElement?> ReadAsync(string path, int first = 1, int? count = null, string? agent = null)
    {
        var lines = File.ReadAllText(Full(path)).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var read = lines.Skip(first - 1).Take(count ?? lines.Length).ToArray();
        return RunAsync(ToolEvent("PostToolUse", "Read", new() { ["file_path"] = Full(path) }, agent, new()
        {
            ["type"] = "text",
            ["file"] = new JsonObject
            {
                ["filePath"] = Full(path),
                ["content"] = string.Join('\n', read),
                ["numLines"] = read.Length,
                ["startLine"] = first,
                ["totalLines"] = lines.Length,
            },
        }));
    }

    /// <summary>
    /// A compaction as Claude Code runs it: PostCompact first, then, in the transcript of the agent, the boundary that
    /// names the messages kept as they are, those of the last calls here.
    /// </summary>
    private protected async Task CompactAsync(int keptCalls, string? agent = null)
    {
        await RunPostCompactAsync(agent);
        AppendBoundary(keptCalls, agent);
    }

    private protected async Task RunPostCompactAsync(string? agent = null)
    {
        var payload = new JsonObject { ["hook_event_name"] = "PostCompact" };
        if (agent is not null)
            payload["agent_id"] = agent;
        Assert.Null(await RunAsync(payload));
    }

    private protected void AppendBoundary(int keptCalls, string? agent = null)
    {
        var kept = Calls(agent).TakeLast(keptCalls).SelectMany(call => new[] { $"{call}-use", $"{call}-result" });
        AppendToTranscript(agent, new()
        {
            ["type"] = "system",
            ["subtype"] = "compact_boundary",
            ["compactMetadata"] = new JsonObject
            {
                ["preservedMessages"] = new JsonObject { ["uuids"] = new JsonArray([.. kept.Select(uuid => JsonValue.Create(uuid))]) },
            },
        });
    }

    private protected void AppendToTranscript(string? agent, JsonObject entry) => File.AppendAllText(Transcript(agent), entry.ToJsonString() + "\n");

    private protected string Transcript(string? agent = null)
    {
        var session = Path.Combine(Scratchpad, "transcript");
        return agent is null
            ? $"{session}.jsonl"
            : Path.Combine(Directory.CreateDirectory(Path.Combine(session, "subagents")).FullName, $"agent-{agent}.jsonl");
    }

    private List<string> Calls(string? agent) => _calls.Where(call => call.Agent == agent).Select(call => call.Id).ToList();

    private void AppendCall(JsonObject payload)
    {
        var agent = (string?)payload["agent_id"];
        var id = (string)payload["tool_use_id"]!;
        _calls.Add((agent, id));
        AppendToTranscript(agent, Message("assistant", $"{id}-use", new() { ["type"] = "tool_use", ["id"] = id }));
        AppendToTranscript(agent, Message("user", $"{id}-result", new() { ["type"] = "tool_result", ["tool_use_id"] = id }));
    }

    private static JsonObject Message(string type, string uuid, JsonObject block) => new()
    {
        ["type"] = type,
        ["message"] = new JsonObject { ["role"] = type, ["content"] = new JsonArray(block) },
        ["uuid"] = uuid,
    };

    private protected async Task EditAsync(string path, string old, string text, string? agent = null)
    {
        var original = File.ReadAllText(Full(path));
        File.WriteAllText(Full(path), original.Replace(old, text, StringComparison.Ordinal));
        await RunAsync(ToolEvent("PostToolUse", "Edit",
            new() { ["file_path"] = Full(path), ["old_string"] = old, ["new_string"] = text }, agent,
            new() { ["filePath"] = Full(path), ["originalFile"] = original }));
    }

    private protected Task<string?> ChangeRefusalAsync(string path, string? agent = null) =>
        RefusalAsync("Edit", new() { ["file_path"] = Full(path), ["old_string"] = "old", ["new_string"] = "new text" }, agent);

    private protected Task<string?> CommitRefusalAsync(string command, string? directory = null) =>
        RefusalAsync("Bash", new() { ["command"] = command }, directory: directory);

    private protected async Task<string?> RefusalAsync(string tool, JsonObject input, string? agent = null, string? directory = null)
    {
        if (await RunAsync(ToolEvent("PreToolUse", tool, input, agent, directory: directory)) is not { } output)
            return null;
        Assert.Equal("PreToolUse", output.GetProperty("hookEventName").GetString());
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        return output.GetProperty("permissionDecisionReason").GetString();
    }

    private protected static string? Context(JsonElement? output) => output?.GetProperty("additionalContext").GetString();

    private protected JsonObject ToolEvent(
        string name, string tool, JsonObject input, string? agent = null, JsonObject? response = null, string? directory = null)
    {
        var payload = new JsonObject
        {
            ["hook_event_name"] = name,
            ["tool_name"] = tool,
            ["tool_input"] = input,
            ["tool_use_id"] = $"toolu_{Guid.NewGuid():N}",
            ["cwd"] = directory ?? Git.Root,
        };
        if (agent is not null)
            payload["agent_id"] = agent;
        if (response is not null)
            payload["tool_response"] = response;
        return payload;
    }

    // What the hook says to Claude Code, null when it writes nothing.
    private protected async Task<JsonElement?> RunAsync(JsonObject payload)
    {
        payload["session_id"] = "session";
        payload["scratchpad_dir"] = Scratchpad;
        payload["transcript_path"] = Transcript();
        if ((string?)payload["hook_event_name"] == "PostToolUse")
            AppendCall(payload);
        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Confirm-DocumentationRead.ps1"), [], Git.Root,
            TimeSpan.FromMinutes(1), standardInput: payload.ToJsonString());

        Assert.True(result.Succeeded, result.Output);
        return string.IsNullOrWhiteSpace(result.Output)
            ? null
            : JsonDocument.Parse(result.Output).RootElement.GetProperty("hookSpecificOutput");
    }
}
