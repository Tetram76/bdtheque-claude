using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The scripts of the validation environment are never silent (#690): they say at once what they start doing, then each
/// step, and, when they do not start or stop anything, why and what to do. A fake <c>docker</c> comes first on the path,
/// and the scripts get a temporary folder of their own: neither Docker nor the environment of the machine is reached.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class ValidationEnvironmentMessagesTests : IDisposable
{
    private const string DockerDown =
        "echo 'Cannot connect to the Docker daemon at unix:///var/run/docker.sock. Is the docker daemon running?' >&2; exit 1";

    // A temporary folder of its own, as the scripts see it: the lock, its holder and the sources are there.
    private readonly string _temp = Directory.CreateTempSubdirectory("bdtheque-messages-tests-").FullName;

    [UnixFact]
    public async Task Start_SaysWhatItStarts_ThenWhyDockerStopsIt_AndWhatToDo()
    {
        var result = await RunAsync("Start-Validation.ps1", ["-Ref", "HEAD"], version: DockerDown);

        Assert.False(result.Succeeded, result.Output);
        Assert.StartsWith("Starting the validation environment with 'HEAD'.", result.Output);
        AssertDockerDoesNotAnswer(result, "started");
        Assert.False(Directory.Exists(Path.Combine(_temp, "bdtheque-validation")), "No source is extracted.");
    }

    [UnixFact]
    public async Task Stop_SaysWhatItStops_ThenWhyDockerStopsIt_AndWhatToDo()
    {
        var result = await RunAsync("Stop-Validation.ps1", [], version: DockerDown);

        Assert.False(result.Succeeded, result.Output);
        Assert.StartsWith("Stopping the validation environment.", result.Output);
        AssertDockerDoesNotAnswer(result, "stopped");
    }

    [UnixFact]
    public async Task Stop_GivesUpOnDocker_WhenItDoesNotAnswerWithinItsBound()
    {
        // A Docker service that hangs, as a frozen virtual machine does: the script neither waits for it without end nor
        // says nothing.
        var watch = Stopwatch.StartNew();
        var result = await RunAsync("Stop-Validation.ps1", [], version: "sleep 60");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("The validation environment was not stopped: the Docker service did not answer within 15 seconds.", Plain(result));
        Assert.Contains("Check that Docker Desktop or Rancher Desktop is running, then run this command again.", Plain(result));
        Assert.InRange(watch.Elapsed, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45));
    }

    [UnixFact]
    public async Task Stop_SaysThereWasNothingToStop_WhenTheEnvironmentDoesNotRun()
    {
        var result = await RunAsync("Stop-Validation.ps1", []);

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("Nothing to stop: the validation environment was not running.", result.Output);
    }

    [UnixFact]
    public async Task Start_NamesTheStepThatFailed_AndWhatToDo()
    {
        var result = await RunAsync("Start-Validation.ps1", ["-Ref", "HEAD"], containers: "echo 'permission denied' >&2; exit 1");

        Assert.False(result.Succeeded, result.Output);
        var plain = Plain(result);
        Assert.Contains("- Checking the Docker service", plain);
        Assert.Contains("- Checking the version that the environment runs", plain);
        Assert.Contains("permission denied", plain);
        Assert.Contains(
            "The validation environment was not started: the step \"Checking the version that the environment runs\" failed.", plain);
        Assert.Contains("Once the cause above is fixed, run this command again.", plain);
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private static void AssertDockerDoesNotAnswer(ProcessResult result, string outcome)
    {
        var plain = Plain(result);
        Assert.Contains(
            $"The validation environment was not {outcome}: the Docker service does not answer: Cannot connect to the Docker daemon", plain);
        Assert.Contains("Start Docker Desktop or Rancher Desktop, then run this command again.", plain);
    }

    // PowerShell wraps the message of an error at the width of its output.
    private static string Plain(ProcessResult result) => Whitespace().Replace(result.Output, " ");

    // A fake docker: `docker version` runs the shell commands given (the server answers by default), `docker ps` those
    // given for the containers (none by default), and Compose succeeds without doing anything.
    private async Task<ProcessResult> RunAsync(
        string script, string[] arguments, string version = "echo 29.0.0", string containers = "exit 0")
    {
        var bin = Directory.CreateDirectory(Path.Combine(_temp, "bin")).FullName;
        var docker = Path.Combine(bin, "docker");
        await File.WriteAllTextAsync(docker,
            $"#!/bin/sh\ncase \"$1\" in\n  version) {version} ;;\n  ps) {containers} ;;\n  *) exit 0 ;;\nesac\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(docker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", script), arguments, RepositoryFiles.Root, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = $"{bin}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}",
                ["TMPDIR"] = _temp,
            });
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
