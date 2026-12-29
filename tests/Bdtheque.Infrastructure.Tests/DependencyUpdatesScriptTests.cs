namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The version watch (gestion-projet/depot/mises-a-jour-des-dependances.md), as scripts/DependencyUpdates.psm1 reads
/// its releases for scripts/Get-DependencyUpdates.ps1. A technology of which the repository states only the series is
/// reported for a newer series, never for a patch, which its environment brings. For the GitHub Actions, the releases of an action are its
/// vX.Y.Z tags, each with the commit it designates, read by git, which a cloud session's proxy lets read any public
/// repository; the publication date of a release is read from the GitHub API, and a release whose date cannot be read
/// is never taken for an old one, which would let it escape the wait of 7 days. git and gh are replaced by fakes, first
/// on the path, that serve the tags and the releases from files.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DependencyUpdatesScriptTests : IDisposable
{
    private const string Repository = "acme/setup-tool";
    private const string LightweightCommit = "1111111111111111111111111111111111111111";
    private const string AnnotatedTagObject = "2222222222222222222222222222222222222222";
    private const string AnnotatedCommit = "3333333333333333333333333333333333333333";

    // git ls-remote --tags as GitHub answers it: an annotated tag gives its own object, then the commit it peels to.
    private static readonly string Tags = string.Join('\n',
        $"{LightweightCommit}\trefs/tags/v1.0.0",
        $"{AnnotatedTagObject}\trefs/tags/v1.1.0",
        $"{AnnotatedCommit}\trefs/tags/v1.1.0^{{}}",
        $"{AnnotatedCommit}\trefs/tags/v1",
        "4444444444444444444444444444444444444444\trefs/tags/v2.0.0-beta.1",
        "");

    private readonly string _state = Directory.CreateTempSubdirectory("bdtheque-dependency-updates-").FullName;

    public DependencyUpdatesScriptTests()
    {
        WriteFake("git", """
            if ($args.Count -eq 3 -and $args[0] -eq 'ls-remote' -and $args[1] -eq '--tags' -and $args[2] -match '^https://github\.com/(.+)\.git$') {
                $tags = Join-Path $env:FAKE_STATE ($Matches[1] -replace '/', '-')
                if (Test-Path $tags) { Get-Content $tags; exit 0 }
                [Console]::Error.WriteLine("fatal: repository '$($args[2])' not found")
                exit 128
            }
            [Console]::Error.WriteLine("Unexpected git call: $($args -join ' ')")
            exit 2
            """);
        WriteFake("gh", """
            if ($args.Count -eq 4 -and $args[0] -eq 'api' -and $args[1] -match '^repos/(.+)/releases/tags/(.+)$' -and $args[2] -eq '--jq' -and $args[3] -eq '.published_at') {
                $release = Join-Path $env:FAKE_STATE "$($Matches[1] -replace '/', '-')-$($Matches[2])"
                if (Test-Path $release) { Get-Content $release; exit 0 }
                # The refusal of a cloud session's proxy, or a tag without a release.
                [Console]::Error.WriteLine('gh: HTTP 403')
                exit 1
            }
            [Console]::Error.WriteLine("Unexpected gh call: $($args -join ' ')")
            exit 2
            """);
    }

    [Fact]
    public async Task Releases_AreTheVersionTags_EachWithTheCommitItDesignates()
    {
        await File.WriteAllTextAsync(Path.Combine(_state, "acme-setup-tool"), Tags);

        var result = await RunAsync(
            "Get-ActionReleases $repository | Sort-Object Version | ForEach-Object { \"$($_.Name) $($_.Version) $($_.Commit)\" }");

        Assert.True(result.Succeeded, result.Output);
        // An annotated tag stands for the commit it peels to, never for its own object; v1 and a pre-release are no
        // version of the watch.
        Assert.Equal([$"v1.0.0 1.0.0 {LightweightCommit}", $"v1.1.0 1.1.0 {AnnotatedCommit}"], Lines(result.Output));
    }

    [Fact]
    public async Task EachRelease_LooksUpItsOwnPublicationDate()
    {
        await File.WriteAllTextAsync(Path.Combine(_state, "acme-setup-tool"), Tags);
        await File.WriteAllTextAsync(Path.Combine(_state, "acme-setup-tool-v1.0.0"), "2026-10-01T08:00:00Z");
        await File.WriteAllTextAsync(Path.Combine(_state, "acme-setup-tool-v1.1.0"), "2026-11-20T08:00:00Z");

        var result = await RunAsync(
            "Get-ActionReleases $repository | Sort-Object Version | ForEach-Object { \"$($_.Name) $(& $_.Published)\" }");

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["v1.0.0 2026-10-01T08:00:00Z", "v1.1.0 2026-11-20T08:00:00Z"], Lines(result.Output));
    }

    [Fact]
    public async Task ReleaseWhosePublicationCannotBeRead_IsUnknown_NeverTakenForAnOldOne()
    {
        // The release API refused, as in a cloud session: the date of the tag or of its commit could be years older
        // than the publication of the release, so it cannot stand for it.
        await File.WriteAllTextAsync(Path.Combine(_state, "acme-setup-tool"), Tags);

        var result = await RunAsync("""
            $release = Get-ActionReleases $repository | Where-Object Name -EQ 'v1.1.0'
            $update = New-Update "Action $repository" 'v1.0.0' $release.Name ([version] '1.0.0') $release.Version (& $release.Published) -Now ([DateTimeOffset] '2026-12-02T00:00:00Z') -MinimumAgeDays 7
            "$($update.Kind)|$($update.Published)|$($update.TooRecent)"
            """);

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("minor||unknown", Lines(result.Output));
        Assert.Contains($"Action {Repository}: the publication date of v1.1.0 cannot be read", result.Output);
    }

    [Theory]
    [InlineData("2026-11-26T00:00:01Z", "True")]
    [InlineData("2026-11-25T00:00:00Z", "False")]
    public async Task ReleasePublishedWithinTheWait_IsTooRecent(string published, string tooRecent)
    {
        var result = await RunAsync($"""
            $update = New-Update 'Action x' 'v1.0.0' 'v1.0.1' ([version] '1.0.0') ([version] '1.0.1') '{published}' -Now ([DateTimeOffset] '2026-12-02T00:00:00Z') -MinimumAgeDays 7
            "$($update.Kind)|$($update.Published)|$($update.TooRecent)"
            """);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal([$"patch|{published[..10]}|{tooRecent}"], Lines(result.Output));
    }

    [Fact]
    public async Task FailedListingOfTheTags_StopsTheWatchWithItsCause()
    {
        // No tags served: git fails, as for an unknown repository or a refused network.
        var result = await RunAsync("Get-ActionReleases $repository");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains($"Action {Repository}: git ls-remote failed with exit code 128.", result.Output);
    }

    [Theory]
    [InlineData("7.4", "7.6.11", "7.6", "minor")]
    [InlineData("7", "7.6.11", "7.6", "minor")]
    [InlineData("21", "25.0.5.1+2", "25", "major")]
    // The environment brings the patches of the series: nothing to change in the repository.
    [InlineData("7.6", "7.6.11", "7.6", null)]
    [InlineData("25", "25.0.5.1+2", "25", null)]
    // A repository ahead of the long-term support is not sent back to it.
    [InlineData("7.7", "7.6.11", "7.6", null)]
    public async Task SeriesThatTheRepositoryFixes_IsReportedOnlyWhenANewerOneIsSupported(string current, string latest, string latestSeries, string? kind)
    {
        var result = await RunAsync($$"""
            $update = New-SeriesUpdate 'Tool' '{{current}}' '{{latest}}' '{{latestSeries}}' '2026-11-20T00:00:00Z' -Now ([DateTimeOffset] '2026-12-02T00:00:00Z') -MinimumAgeDays 7
            if ($update) { "$($update.Current)|$($update.Latest)|$($update.Kind)|$($update.TooRecent)" }
            """);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(kind is null ? [] : [$"{current}|{latest}|{kind}|False"], Lines(result.Output));
    }

    [Fact]
    public async Task UbuntuReleases_AreListedOldestFirst_WithTheirCodeNameDateAndSupport()
    {
        // As changelogs.ubuntu.com publishes it: the version bears its point release, and the form of the dates varies.
        await File.WriteAllTextAsync(Path.Combine(_state, "meta-release-lts"), """
            Dist: dapper
            Name: Dapper Drake
            Version: 6.06 LTS
            Date: Thu, 01 Jun 2006 9:00:00 UTC
            Supported: 0

            Dist: noble
            Name: Noble Numbat
            Version: 24.04.5 LTS
            Date: Thu, 25 April 2024 00:24:04 UTC
            Supported: 1

            Dist: resolute
            Name: Resolute Raccoon
            Version: 26.04.1 LTS
            Date: Thu, 23 April 2026 00:26:04 UTC
            Supported: 1
            """);

        var result = await RunAsync("""
            ConvertFrom-UbuntuMetaRelease (Get-Content (Join-Path $env:FAKE_STATE 'meta-release-lts') -Raw) |
                ForEach-Object { "$($_.Name)|$($_.Version)|$($_.Published.ToString('yyyy-MM-dd'))|$($_.Supported)" }
            """);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["dapper|6.06|2006-06-01|False", "noble|24.04|2024-04-25|True", "resolute|26.04|2026-04-23|True"], Lines(result.Output));
    }

    [Fact]
    public async Task UnreadableUbuntuReleases_StopTheWatchWithTheirCause()
    {
        var result = await RunAsync("ConvertFrom-UbuntuMetaRelease '<html>Sign in</html>'");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("No supported Ubuntu LTS", result.Output);
    }

    public void Dispose() => Directory.Delete(_state, recursive: true);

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

    // The module imported as the version watch imports it, then the statements of the test.
    private async Task<ProcessResult> RunAsync(string statements)
    {
        var driver = Path.Combine(_state, "driver.ps1");
        var module = Path.Combine(RepositoryFiles.Root, "scripts", "DependencyUpdates.psm1");
        await File.WriteAllTextAsync(driver, $"""
            $ErrorActionPreference = 'Stop'
            Import-Module '{module}' -Force
            $repository = '{Repository}'
            {statements}
            """);
        return await Processes.PowerShellAsync(driver, [], _state, TimeSpan.FromMinutes(1), new Dictionary<string, string>
        {
            ["PATH"] = _state + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
            ["FAKE_STATE"] = _state,
        });
    }

    private static string[] Lines(string output) =>
        [.. output.Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0)];
}
