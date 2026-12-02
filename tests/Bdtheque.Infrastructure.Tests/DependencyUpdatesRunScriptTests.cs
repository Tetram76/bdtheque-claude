namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// scripts/Invoke-DependencyUpdates.ps1 runs the version watch in GitHub Actions (gestion-projet/depot/
/// mises-a-jour-des-dependances.md), where the API dates the releases of every action, and prints its result from the
/// log of the job: it dispatches .github/workflows/dependency-updates.yml, waits for the run that dispatch created, never
/// one that existed before it, and fails with the log when the run fails or does not finish in time. GitHub is replaced
/// by a fake gh, first on the path, that serves the runs, the job and its log from files.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DependencyUpdatesRunScriptTests : IDisposable
{
    private const string Workflow = ".github/workflows/dependency-updates.yml";

    // A run of the same workflow from before the dispatch, already completed: never the one to read.
    private const string EarlierRun = """{"id":100,"path":".github/workflows/dependency-updates.yml","event":"workflow_dispatch","status":"completed","conclusion":"success"}""";

    // The log of the job as GitHub serves it: each line after its timestamp, the watch between its markers.
    private static readonly string Log = string.Join('\n',
        "2026-12-02T17:53:10.0000000Z Restored /home/runner/work/Bdtheque.slnx",
        "2026-12-02T17:53:20.0000000Z --- version watch ---",
        "2026-12-02T17:53:20.1000000Z Component Current Latest Kind Published TooRecent",
        "2026-12-02T17:53:20.2000000Z Action docker/scout-action v1.29.0 v1.30.0 minor 2026-11-20 False",
        "2026-12-02T17:53:21.0000000Z --- end of version watch ---",
        "2026-12-02T17:53:22.0000000Z Post job cleanup.",
        "");

    private readonly string _state = Directory.CreateTempSubdirectory("bdtheque-dependency-run-").FullName;

    public DependencyUpdatesRunScriptTests()
    {
        // The runs the API lists: before the dispatch, the earlier run only; after it, the earlier run and the new one,
        // whose state is that of runs-after.txt. The dispatch itself is recorded.
        WriteFake("gh", """
            $state = $env:FAKE_STATE
            $call = $args -join ' '
            switch -Regex ($call) {
                '^api -X POST repos/\{owner\}/\{repo\}/actions/workflows/dependency-updates\.yml/dispatches -f ref=(\S+)$' {
                    Set-Content "$state/dispatched.txt" $Matches[1]; exit 0
                }
                '^api repos/\{owner\}/\{repo\}/actions/runs\?per_page=30 --jq \.workflow_runs$' {
                    if (Test-Path "$state/dispatched.txt") { Get-Content "$state/runs-after.txt" -Raw } else { Get-Content "$state/runs-before.txt" -Raw }
                    exit 0
                }
                '^api repos/\{owner\}/\{repo\}/actions/runs/200/jobs --jq \.jobs\[0\]\.id$' { '300'; exit 0 }
                '^api repos/\{owner\}/\{repo\}/actions/jobs/300/logs$' { Get-Content "$state/log.txt" -Raw; exit 0 }
            }
            [Console]::Error.WriteLine("Unexpected gh call: $call")
            exit 2
            """);
        File.WriteAllText(Path.Combine(_state, "runs-before.txt"), $"[{EarlierRun}]");
        File.WriteAllText(Path.Combine(_state, "log.txt"), Log);
    }

    [Fact]
    public async Task CompletedRun_PrintsTheWatchFromItsLog()
    {
        await NewRunAsync("completed", "success");

        var result = await RunAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal("main", (await File.ReadAllTextAsync(Path.Combine(_state, "dispatched.txt"))).Trim());
        Assert.Equal(
            [
                "Component Current Latest Kind Published TooRecent",
                "Action docker/scout-action v1.29.0 v1.30.0 minor 2026-11-20 False",
            ],
            Lines(result.Output));
    }

    [Fact]
    public async Task FailedRun_FailsWithItsLog()
    {
        await NewRunAsync("completed", "failure");

        var result = await RunAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("The version watch run 200 ended with failure.", result.Output);
        Assert.Contains("Restored /home/runner/work/Bdtheque.slnx", result.Output);
    }

    [Fact]
    public async Task RunThatDoesNotFinishInTime_FailsInsteadOfWaitingForever()
    {
        await NewRunAsync("queued", "null");

        var result = await RunAsync(["-TimeoutSeconds", "1"]);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("The version watch did not finish within 1 seconds", result.Output);
    }

    public void Dispose() => Directory.Delete(_state, recursive: true);

    // The run the dispatch created, beside the earlier one and a run of another workflow.
    private Task NewRunAsync(string status, string conclusion) =>
        File.WriteAllTextAsync(Path.Combine(_state, "runs-after.txt"),
            $$"""[{"id":200,"path":"{{Workflow}}","event":"workflow_dispatch","status":"{{status}}","conclusion":{{(conclusion == "null" ? "null" : $"\"{conclusion}\"")}}},{"id":150,"path":".github/workflows/ci.yml","event":"workflow_dispatch","status":"in_progress","conclusion":null},{{EarlierRun}}]""");

    // A fake of a program, found by its name before the real one: an executable script elsewhere than on Windows, a
    // .ps1 there, which PowerShell runs as a command of the path.
    private void WriteFake(string name, string script)
    {
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(_state, $"{name}.ps1"), script);
            return;
        }
        var path = Path.Combine(_state, name);
        File.WriteAllText(path, $"#!/usr/bin/env pwsh\n{script}\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    // No real wait between two polls of the runs in the tests.
    private Task<ProcessResult> RunAsync(string[]? arguments = null) =>
        Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", "Invoke-DependencyUpdates.ps1"),
            [.. arguments ?? [], "-PollSeconds", "0"], _state, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = _state + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["FAKE_STATE"] = _state,
            });

    private static string[] Lines(string output) =>
        [.. output.Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0)];
}
