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
        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".claude", "hooks", "Confirm-DocumentationRead.ps1"), [], Git.Root,
            TimeSpan.FromMinutes(1), standardInput: payload.ToJsonString());

        Assert.True(result.Succeeded, result.Output);
        return string.IsNullOrWhiteSpace(result.Output)
            ? null
            : JsonDocument.Parse(result.Output).RootElement.GetProperty("hookSpecificOutput");
    }
}
