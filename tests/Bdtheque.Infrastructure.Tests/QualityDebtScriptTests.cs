namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The scripts of the quality debt along the way as the CI runs them (gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md):
/// .github/scripts/Test-QualityDebtHandled.ps1 fails while an entry along the way on a file a pull request changes is not
/// handled in its description, .github/scripts/Remove-QualityDebt.ps1 removes at its merge the entries it fixed or
/// rejected and sets aside the ones it deferred, and .github/scripts/Format-DebtAlongTheWay.ps1 writes, for the weekly
/// audit, the sections of the debt along the way by the age of each entry. GitHub is replaced by a fake gh, first on the
/// path, that serves the tracking issue, the changed files, the description and the state of a ticket from files, and
/// records the description written.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class QualityDebtScriptTests : IAsyncLifetime
{
    private const string AlbumMutant = "mutant src/Bdtheque.Domain/Entities/Album.cs Statement mutation: EnsureOwnIntent(intent); → ;";
    private const string AlbumStyle = "style IDE0005 src/Bdtheque.Domain/Entities/Album.cs";
    private const string SeriesMutant = "mutant src/Bdtheque.Domain/Entities/Series.cs Statement mutation: MergeGuard.EnsureDistinct(other, this); → ;";
    private const string GenreStyle = "style IDE0300 src/Bdtheque.Domain/Entities/Genre.cs";
    private const string GenreMutant = "mutant src/Bdtheque.Domain/Entities/Genre.cs String mutation: \"Genre\" → \"\"";
    private const string EditionSonar = "sonar csharpsquid:S3776 src/Bdtheque.Domain/Entities/Edition.cs";

    // The form the weekly audit writes (.github/workflows/quality-audit.yml), a priority entry on a changed file included:
    // only the entries along the way, overdue or not, are a chantier's to handle, never a deferred one. Each line along
    // the way starts with the date the audit first saw its entry, a deferred one goes on with its ticket.
    private static readonly string IssueBody = string.Join('\n',
        "Dette qualité du code de `main`.",
        "",
        "Dernier contrôle : 2026-11-26",
        "",
        "## Prioritaire",
        "",
        "<!-- to-treat -->",
        "```text",
        EditionSonar,
        "```",
        "<!-- end-to-treat -->",
        "",
        "## Hors délai",
        "",
        "<!-- overdue -->",
        "```text",
        $"2026-10-20 {AlbumMutant}",
        "```",
        "<!-- end-overdue -->",
        "",
        "## Au fil de l'eau",
        "",
        "<!-- list -->",
        "```text",
        $"2026-11-20 {SeriesMutant}",
        $"2026-11-20 {AlbumStyle}",
        $"2026-11-21 {GenreStyle}",
        "```",
        "<!-- end -->",
        "",
        "## Reportées",
        "",
        "<!-- deferred -->",
        "```text",
        $"2026-10-01 #690 {GenreMutant}",
        "```",
        "<!-- end-deferred -->");

    private string _gitHub = null!;

    public async Task InitializeAsync()
    {
        _gitHub = Path.Combine(Path.GetTempPath(), $"bdtheque-gh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_gitHub);
        await File.WriteAllTextAsync(Path.Combine(_gitHub, "issue.md"), IssueBody);
        await File.WriteAllTextAsync(Path.Combine(_gitHub, "merged.txt"), "682\n");
        WriteFakeGh();
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_gitHub, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task UnhandledEntriesOfChangedFiles_FailTheCheckWithTheLinesToAdd()
    {
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Album.cs", "src/Bdtheque.Domain/Entities/Edition.cs"]);
        await DescribeAsync("Une description sans dette traitée.");

        var result = await CheckAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "Quality debt along the way on a file this pull request changes, each fixed in it, or rejected or deferred:",
                $"  NOT HANDLED: {AlbumMutant}",
                $"  NOT HANDLED: {AlbumStyle}",
                "Handle each entry, then say what was done with it in the description of the pull request, between these",
                "markers, by \"fixed\", \"rejected\" or \"deferred #<ticket>\" in place of the placeholder:",
                "<!-- quality-debt -->",
                "```text",
                $"<fixed|rejected|deferred #ticket> {AlbumMutant}",
                $"<fixed|rejected|deferred #ticket> {AlbumStyle}",
                "```",
                "<!-- end-quality-debt -->",
                "Editing the description runs this check again.",
            ],
            Lines(result.Output));
    }

    [Fact]
    public async Task EntriesHandledInTheDescription_PassTheCheck()
    {
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Album.cs", "src/Bdtheque.Domain/Entities/Genre.cs"]);
        await DescribeAsync($"## Description\n\n<!-- quality-debt -->\n```text\nfixed {AlbumMutant}\nrejected {AlbumStyle}\ndeferred #712 {GenreStyle}\n```\n<!-- end-quality-debt -->\n");

        var result = await CheckAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "Quality debt along the way on a file this pull request changes, each fixed in it, or rejected or deferred:",
                $"  fixed: {AlbumMutant}",
                $"  rejected: {AlbumStyle}",
                $"  deferred #712: {GenreStyle}",
            ],
            Lines(result.Output));
    }

    [Fact]
    public async Task DeferredEntryOfAChangedFile_IsNotAChantiersToHandle()
    {
        // Set aside explicitly with its ticket, it is that ticket's to fix: no chantier handles it by mistake.
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Genre.cs"]);
        await DescribeAsync($"<!-- quality-debt -->\nfixed {GenreStyle}\n<!-- end-quality-debt -->");

        var result = await CheckAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain(GenreMutant, result.Output);
    }

    [Fact]
    public async Task UndatedEntry_IsStillAnEntryAlongTheWay()
    {
        // A line without its date, as a description edited by hand may hold it, keeps its entry.
        await File.WriteAllTextAsync(Path.Combine(_gitHub, "issue.md"), IssueBody.Replace($"2026-11-21 {GenreStyle}", GenreStyle));
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Genre.cs"]);
        await DescribeAsync("");

        var result = await CheckAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains($"  NOT HANDLED: {GenreStyle}", Lines(result.Output));
    }

    [Fact]
    public async Task PlaceholderCopiedAsIs_HandlesNothing()
    {
        // The lines the check gives must be completed with what was done: copied unchanged, they say nothing.
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Genre.cs"]);
        await DescribeAsync($"<!-- quality-debt -->\n```text\n<fixed|rejected|deferred #ticket> {GenreStyle}\n```\n<!-- end-quality-debt -->\n");

        var result = await CheckAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains($"  NOT HANDLED: {GenreStyle}", Lines(result.Output));
    }

    [Fact]
    public async Task MovedFile_BringsTheEntriesOfItsFormerPath()
    {
        // The files of a pull request give a moved file at its new path, then at its former one.
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Serie.cs", "src/Bdtheque.Domain/Entities/Series.cs"]);
        await DescribeAsync("");

        var result = await CheckAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains($"  NOT HANDLED: {SeriesMutant}", Lines(result.Output));
    }

    [Fact]
    public async Task NoEntryOnAChangedFile_IsSaidExplicitly()
    {
        await ChangeAsync(["README.md"]);
        await DescribeAsync("");

        var result = await CheckAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["No quality debt along the way on a file this pull request changes."], Lines(result.Output));
    }

    [Fact]
    public async Task OccasionalRefusalOfGitHub_IsRetried()
    {
        // GitHub answers a call now and then with a 504, which a second attempt passes (PR #695): the required check must
        // not fail for it.
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Genre.cs"]);
        await DescribeAsync($"<!-- quality-debt -->\nfixed {GenreStyle}\n<!-- end-quality-debt -->");
        await File.WriteAllTextAsync(Path.Combine(_gitHub, "refusals.txt"), "1");

        var result = await CheckAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal("0", (await File.ReadAllTextAsync(Path.Combine(_gitHub, "refusals.txt"))).Trim());
    }

    [Fact]
    public async Task UnreadableTrackingIssue_FailsInsteadOfListingNothing()
    {
        await ChangeAsync(["src/Bdtheque.Domain/Entities/Album.cs"]);
        await DescribeAsync("");
        File.Delete(Path.Combine(_gitHub, "issue.md"));

        var result = await CheckAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.DoesNotContain("No quality debt", result.Output);
    }

    [Fact]
    public async Task Merge_RemovesTheFixedAndRejectedEntries_SetsAsideTheDeferredOnes_AndLeavesEveryOtherLine()
    {
        await DescribeAsync($"<!-- quality-debt -->\n```text\nfixed {AlbumMutant}\nrejected {AlbumStyle}\ndeferred #712 {GenreStyle}\n```\n<!-- end-quality-debt -->\n");

        var result = await RemoveAsync();

        Assert.True(result.Succeeded, result.Output);
        // The deferred entry keeps the date it was first seen, and goes on with its ticket.
        var expected = IssueBody
            .Replace($"2026-10-20 {AlbumMutant}\n", "")
            .Replace($"2026-11-20 {AlbumStyle}\n", "")
            .Replace($"2026-11-21 {GenreStyle}\n", "")
            .Replace($"2026-10-01 #690 {GenreMutant}\n", $"2026-10-01 #690 {GenreMutant}\n2026-11-21 #712 {GenreStyle}\n");
        Assert.Equal(expected, await File.ReadAllTextAsync(Path.Combine(_gitHub, "edited.md")));
    }

    [Fact]
    public async Task MergeThatFixesADeferredEntry_RemovesIt()
    {
        // The pull request of the ticket that carries the correction.
        await DescribeAsync($"<!-- quality-debt -->\nfixed {GenreMutant}\n<!-- end-quality-debt -->");

        var result = await RemoveAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            IssueBody.Replace($"2026-10-01 #690 {GenreMutant}\n", ""),
            await File.ReadAllTextAsync(Path.Combine(_gitHub, "edited.md")));
    }

    [Fact]
    public async Task MergeThatDefersAnEntryAgain_KeepsItsLineWithTheNewTicket()
    {
        await DescribeAsync($"<!-- quality-debt -->\ndeferred #712 {GenreMutant}\n<!-- end-quality-debt -->");

        var result = await RemoveAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            IssueBody.Replace($"2026-10-01 #690 {GenreMutant}", $"2026-10-01 #712 {GenreMutant}"),
            await File.ReadAllTextAsync(Path.Combine(_gitHub, "edited.md")));
    }

    [Fact]
    public async Task Audit_SortsTheEntriesAlongTheWayByAge_AndKeepsTheDateTheyWereFirstSeen()
    {
        // Today 2026-11-20: an entry first seen a month ago or more, and neither fixed nor deferred since, is overdue.
        await TicketStateAsync(690, "OPEN");
        await AlongTheWayAsync([GenreMutant, SeriesMutant, AlbumMutant, AlbumStyle, GenreStyle, EditionSonar.Replace("sonar csharpsquid:S3776", "style IDE0290")]);

        var result = await FormatAsync("2026-11-20", IssueBody.Replace("2026-11-20 ", "2026-10-20 "));

        Assert.True(result.Succeeded, result.Output);
        var sections = await File.ReadAllTextAsync(Path.Combine(_gitHub, "along-the-way.md"));
        Assert.Equal([$"2026-10-20 {SeriesMutant}", $"2026-10-20 {AlbumMutant}", $"2026-10-20 {AlbumStyle}"], Section(sections, "overdue", "end-overdue"));
        Assert.Equal([$"2026-11-21 {GenreStyle}", "2026-11-20 style IDE0290 src/Bdtheque.Domain/Entities/Edition.cs"], Section(sections, "list", "end"));
        Assert.Equal([$"2026-10-01 #690 {GenreMutant}"], Section(sections, "deferred", "end-deferred"));
    }

    [Fact]
    public async Task Audit_GivesADeferredEntryBack_OnceItsTicketIsClosed()
    {
        // Its ticket closed without fixing it, the entry is to treat again, from the date it was first seen.
        await TicketStateAsync(690, "CLOSED");
        await AlongTheWayAsync([GenreMutant]);

        var result = await FormatAsync("2026-11-26", IssueBody);

        Assert.True(result.Succeeded, result.Output);
        var sections = await File.ReadAllTextAsync(Path.Combine(_gitHub, "along-the-way.md"));
        Assert.Equal([$"2026-10-01 {GenreMutant}"], Section(sections, "overdue", "end-overdue"));
        Assert.Empty(Section(sections, "list", "end"));
        Assert.Empty(Section(sections, "deferred", "end-deferred"));
    }

    [Fact]
    public async Task Audit_DatesTodayAnEntryWithoutItsDate_AndEveryEntryOfTheFirstRun()
    {
        await AlongTheWayAsync([GenreStyle, SeriesMutant]);

        var undated = await FormatAsync("2026-11-26", IssueBody.Replace($"2026-11-21 {GenreStyle}", GenreStyle));
        var undatedSections = await File.ReadAllTextAsync(Path.Combine(_gitHub, "along-the-way.md"));
        var first = await FormatAsync("2026-11-26", null);
        var firstSections = await File.ReadAllTextAsync(Path.Combine(_gitHub, "along-the-way.md"));

        Assert.True(undated.Succeeded, undated.Output);
        Assert.Equal([$"2026-11-26 {GenreStyle}", $"2026-11-20 {SeriesMutant}"], Section(undatedSections, "list", "end"));
        Assert.True(first.Succeeded, first.Output);
        Assert.Equal([$"2026-11-26 {GenreStyle}", $"2026-11-26 {SeriesMutant}"], Section(firstSections, "list", "end"));
    }

    [Fact]
    public async Task MergeWithoutHandledDebt_LeavesTheIssueUntouched()
    {
        await DescribeAsync("Une description sans dette traitée.");

        var result = await RemoveAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.False(File.Exists(Path.Combine(_gitHub, "edited.md")));
    }

    [Fact]
    public async Task CommitOfNoMergedPullRequest_LeavesTheIssueUntouched()
    {
        await File.WriteAllTextAsync(Path.Combine(_gitHub, "merged.txt"), "");

        var result = await RemoveAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.False(File.Exists(Path.Combine(_gitHub, "edited.md")));
    }

    // gh as the scripts call it, the --jq filters already applied: the changed files one per line, the description as
    // text, the numbers of the merged pull requests, the tracking issue as JSON, its description edited from a file. A
    // failure stops the fake and, run as its own process outside Windows, exits non-zero, as gh does. PowerShell finds a
    // script of the path by its name, gh.ps1 on Windows, an executable gh elsewhere, before the gh installed further on.
    private void WriteFakeGh()
    {
        const string script = """
            $ErrorActionPreference = 'Stop'
            $state = $env:FAKE_GH_STATE
            $call = $args -join ' '
            # GitHub refusing a call now and then (504): the number of calls still to refuse, whichever they are.
            $refusals = "$state/refusals.txt"
            if ((Test-Path $refusals) -and [int](Get-Content $refusals) -gt 0) {
                Set-Content $refusals ([int](Get-Content $refusals) - 1)
                throw 'HTTP 504: Gateway Timeout'
            }
            # Each call is matched in full, arguments included, as gh would read them.
            switch -Regex ($call) {
                '^api --paginate repos/\{owner\}/\{repo\}/pulls/\d+/files\?per_page=100 --jq \.\[\] \| \.filename, \(\.previous_filename // empty\)$' { Get-Content "$state/files.txt"; break }
                '^api repos/\{owner\}/\{repo\}/commits/\w+/pulls --jq \.\[\] \| select\(\.merged_at != null\) \| \.number$' { Get-Content "$state/merged.txt"; break }
                '^api repos/\{owner\}/\{repo\}/pulls/\d+ --jq \.body // ""$' { [IO.File]::ReadAllText("$state/pull-request.md"); break }
                '^issue list --label quality-audit --label harness --state all --limit 1 --json number,body$' { @(@{ number = 381; body = [IO.File]::ReadAllText("$state/issue.md") }) | ConvertTo-Json -AsArray; break }
                '^issue edit 381 --body-file \S+$' { Copy-Item $args[-1] "$state/edited.md"; break }
                '^issue view (\d+) --json state --jq \.state$' { Get-Content "$state/ticket-$($Matches[1]).txt"; break }
                default { throw "Unexpected gh call: $call" }
            }
            """;
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(_gitHub, "gh.ps1"), script);
            return;
        }
        var gh = Path.Combine(_gitHub, "gh");
        File.WriteAllText(gh, $"#!/usr/bin/env pwsh\n{script}\n");
        File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private Task ChangeAsync(string[] files) =>
        File.WriteAllTextAsync(Path.Combine(_gitHub, "files.txt"), string.Join('\n', files) + "\n");

    private Task DescribeAsync(string body) => File.WriteAllTextAsync(Path.Combine(_gitHub, "pull-request.md"), body);

    private Task TicketStateAsync(int ticket, string state) =>
        File.WriteAllTextAsync(Path.Combine(_gitHub, $"ticket-{ticket}.txt"), state + "\n");

    // The entries along the way the audit finds this run, one per line, as its report job hands them over.
    private Task AlongTheWayAsync(string[] entries) =>
        File.WriteAllTextAsync(Path.Combine(_gitHub, "debt.txt"), string.Join('\n', entries) + "\n");

    // The lines between two markers of a description, the code fence they hold excepted.
    private static string[] Section(string body, string start, string end) =>
    [
        .. body.Split('\n')
            .SkipWhile(line => line != $"<!-- {start} -->").Skip(1)
            .TakeWhile(line => line != $"<!-- {end} -->")
            .Where(line => line.Length > 0 && !line.StartsWith("```", StringComparison.Ordinal)),
    ];

    private Dictionary<string, string> Environment() => new()
    {
        ["PATH"] = _gitHub + Path.PathSeparator + System.Environment.GetEnvironmentVariable("PATH"),
        ["FAKE_GH_STATE"] = _gitHub,
        // No real wait between two attempts of a gh call in the tests.
        ["GITHUB_RETRY_SECONDS"] = "0",
    };

    // The indentation of an entry is kept; blank lines are not part of the report.
    private static string[] Lines(string output) =>
        [.. output.Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0)];

    private Task<ProcessResult> CheckAsync() => RunAsync("Test-QualityDebtHandled.ps1", ["-PullRequest", "682"]);

    private Task<ProcessResult> RemoveAsync() => RunAsync("Remove-QualityDebt.ps1", ["-Commit", "0559e003"]);

    // The previous description of the tracking issue, none at the first run.
    private async Task<ProcessResult> FormatAsync(string today, string? previous)
    {
        string[] arguments = ["-Debt", Path.Combine(_gitHub, "debt.txt"), "-Output", Path.Combine(_gitHub, "along-the-way.md"), "-Today", today];
        if (previous is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(_gitHub, "previous.md"), previous);
            arguments = [.. arguments, "-Previous", Path.Combine(_gitHub, "previous.md")];
        }
        return await RunAsync("Format-DebtAlongTheWay.ps1", arguments);
    }

    private Task<ProcessResult> RunAsync(string script, string[] arguments) =>
        Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".github", "scripts", script), arguments, _gitHub, TimeSpan.FromMinutes(1),
            Environment());
}
