using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The last step of .github/workflows/security-audit.yml, as the CI runs it
/// (gestion-projet/depot/mises-a-jour-des-dependances.md): .github/scripts/Update-SecurityAudit.ps1 writes the known
/// vulnerabilities in the tracking issue, with the points that make the treatment due. A treatment costs a session of an
/// agent: these tests fix that nothing to apply asks for none, and that a doubt always does. GitHub is replaced by a fake
/// gh, first on the path, that serves and records the tracking issue from files.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class SecurityAuditScriptTests : IDisposable
{
    private const string KnownDb = "image db: CVE-2025-0001";
    private const string KnownNuGet = "nuget Acme.Tool: https://github.com/advisories/GHSA-aaaa-bbbb-cccc";

    private static readonly object OldEnough = Version("NuGet Acme.Other", "2.1.0", "minor", tooRecent: false);

    private readonly string _work = Directory.CreateTempSubdirectory("bdtheque-security-audit-").FullName;

    public SecurityAuditScriptTests()
    {
        Directory.CreateDirectory(Findings);
        WriteFakeGh();
        // A run where every job succeeded and found nothing.
        foreach (var source in (string[])["nuget", "actions", "api", "frontend", "db"])
        {
            Vulnerabilities(source);
        }
        Corrections("nuget");
        Corrections("actions");
        Versions();
    }

    public void Dispose() => Directory.Delete(_work, recursive: true);

    [Fact]
    public async Task NothingNew_NothingToTreat_AndTheKnownVulnerabilitiesStayFollowed()
    {
        Issue(asked: "2027-01", vulnerabilities: [KnownDb]);
        Vulnerabilities("db", KnownDb);
        Versions(OldEnough);

        var body = await UpdateAsync();

        Assert.Empty(List(body, "to-treat"));
        Assert.Equal([KnownDb], List(body, "list"));
        Assert.Contains("Dernier contrôle : 2027-01-15\nDernière montée mensuelle demandée : 2027-01\n", body);
        Assert.Equal("", Notified);
    }

    [Fact]
    public async Task NewVulnerability_IsToTreat_AndNotified()
    {
        Issue(vulnerabilities: [KnownDb]);
        Vulnerabilities("db", KnownDb, "image db: CVE-2027-0002");

        var body = await UpdateAsync();

        Assert.Equal(["vulnerability image db: CVE-2027-0002"], List(body, "to-treat"));
        Assert.Equal([KnownDb, "image db: CVE-2027-0002"], List(body, "list"));
        Assert.Equal("image db: CVE-2027-0002", Notified.Trim());
    }

    [Fact]
    public async Task CorrectionThatBecameAvailable_IsToTreat_WithoutANewNotification()
    {
        Issue(vulnerabilities: [KnownNuGet]);
        Vulnerabilities("nuget", KnownNuGet);
        Corrections("nuget", "nuget Acme.Tool: 1.2.3 (GHSA-aaaa-bbbb-cccc)");

        var body = await UpdateAsync();

        Assert.Equal(["correction nuget Acme.Tool: 1.2.3 (GHSA-aaaa-bbbb-cccc)"], List(body, "to-treat"));
        Assert.Equal(["nuget Acme.Tool: 1.2.3 (GHSA-aaaa-bbbb-cccc)"], List(body, "corrections"));
        Assert.Equal("", Notified);
    }

    [Fact]
    public async Task NewerImage_IsACorrection_OfAVulnerableImageOnly()
    {
        // The database image is vulnerable, the application images are not: a newer .NET corrects nothing there. Another
        // major version of PostgreSQL is a chantier, not a correction.
        Issue(vulnerabilities: [KnownDb]);
        Vulnerabilities("db", KnownDb);
        Versions(
            Version("Image postgres", "18.9-alpine3.24", "minor", tooRecent: true),
            Version("Image postgres", "19.2-alpine3.24", "major", tooRecent: true),
            Version("Image dotnet/aspnet", "10.0.17", "patch", tooRecent: true));

        var body = await UpdateAsync();

        Assert.Equal(["correction image db: postgres 18.9-alpine3.24"], List(body, "to-treat"));
    }

    [Fact]
    public async Task NewerRuntime_IsACorrection_OfAVulnerableApplicationImage()
    {
        Issue(vulnerabilities: ["image api: CVE-2027-0003"]);
        Vulnerabilities("api", "image api: CVE-2027-0003");
        Versions(Version("Image dotnet/aspnet", "10.0.17", "patch", tooRecent: true));

        Assert.Equal(["correction image api: dotnet/aspnet 10.0.17"], List(await UpdateAsync(), "to-treat"));
    }

    [Fact]
    public async Task CorrectionAlreadyExamined_IsNotToTreatAgain()
    {
        // Examined and set aside by the agent, which took it out of the points to treat.
        Issue(vulnerabilities: [KnownDb], corrections: ["image db: postgres 18.9-alpine3.24"]);
        Vulnerabilities("db", KnownDb);
        Versions(Version("Image postgres", "18.9-alpine3.24", "minor", tooRecent: true));

        var body = await UpdateAsync();

        Assert.Empty(List(body, "to-treat"));
        Assert.Equal(["image db: postgres 18.9-alpine3.24"], List(body, "corrections"));
    }

    [Fact]
    public async Task PointNotTreatedYet_StaysToTreat_UntilItNoLongerHolds()
    {
        Issue(asked: "2027-01", vulnerabilities: [KnownDb, KnownNuGet],
            toTreat: ["check nuget failed", $"vulnerability {KnownDb}", $"vulnerability {KnownNuGet}", "upgrade 2027-01"]);
        Vulnerabilities("db", KnownDb);
        Versions(OldEnough);

        // The NuGet vulnerability is corrected since, and its job succeeds again.
        Assert.Equal([$"vulnerability {KnownDb}", "upgrade 2027-01"], List(await UpdateAsync(), "to-treat"));
    }

    [Fact]
    public async Task UpgradeWithNothingLeftToUpgrade_IsNoLongerToTreat()
    {
        Issue(asked: "2027-01", toTreat: ["upgrade 2027-01"]);

        Assert.Empty(List(await UpdateAsync(), "to-treat"));
    }

    [Fact]
    public async Task FirstAvailableVersionOfAMonth_AsksForItsUpgrade_InsteadOfThePreviousOne()
    {
        Issue(asked: "2026-12", toTreat: ["upgrade 2026-12"]);
        Versions(OldEnough);

        var body = await UpdateAsync();

        Assert.Equal(["upgrade 2027-01"], List(body, "to-treat"));
        Assert.Contains("\nDernière montée mensuelle demandée : 2027-01\n", body);
    }

    [Fact]
    public async Task VersionsTooRecentOrOfUnknownAge_AskForNoUpgradeYet()
    {
        Issue(asked: "2026-12");
        Versions(
            Version("NuGet Acme.Other", "2.1.0", "minor", tooRecent: true),
            Version("Action acme/setup", "v1.1.0", "minor", tooRecent: "unknown"));

        var body = await UpdateAsync();

        Assert.Empty(List(body, "to-treat"));
        // Still to be asked, on the first day one of them is old enough.
        Assert.Contains("\nDernière montée mensuelle demandée : 2026-12\n", body);
    }

    [Fact]
    public async Task FailedJobs_AreToTreat_AndTheirKnownEntriesAreKept()
    {
        Issue(asked: "2026-12", vulnerabilities: [KnownDb, KnownNuGet],
            corrections: ["image db: postgres 18.9-alpine3.24", "nuget Acme.Tool: 1.2.3 (GHSA-aaaa-bbbb-cccc)"]);
        File.Delete(Path.Combine(Findings, "vulnerabilities-nuget.txt"));
        File.Delete(Path.Combine(Findings, "corrections-nuget.txt"));
        File.Delete(Path.Combine(Findings, "updates.json"));
        Vulnerabilities("db", KnownDb);

        var body = await UpdateAsync();

        Assert.Equal(["check versions failed", "check nuget failed"], List(body, "to-treat"));
        // Neither lost nor new again, hence notified again, once the job succeeds.
        Assert.Equal([KnownDb, KnownNuGet], List(body, "list"));
        Assert.Equal(["image db: postgres 18.9-alpine3.24", "nuget Acme.Tool: 1.2.3 (GHSA-aaaa-bbbb-cccc)"], List(body, "corrections"));
        Assert.Equal("", Notified);
    }

    [Fact]
    public async Task NoResultAtAll_IsToTreat()
    {
        Issue();
        Directory.Delete(Findings, recursive: true);

        Assert.Equal(
            ["check versions failed", "check nuget failed", "check actions failed", "check api failed", "check frontend failed", "check db failed"],
            List(await UpdateAsync(), "to-treat"));
    }

    [Fact]
    public async Task BodyWithoutItsPointsToTreat_MakesEverythingToTreat()
    {
        // Nothing says what was treated: the known vulnerabilities are to examine, without being notified again.
        await File.WriteAllTextAsync(IssueFile, $"Dernier contrôle : 2027-01-14\n\n<!-- list -->\n```text\n{KnownDb}\n```\n<!-- end -->\n");
        Vulnerabilities("db", KnownDb);
        Versions(OldEnough);

        var body = await UpdateAsync();

        Assert.Equal([$"vulnerability {KnownDb}", "upgrade 2027-01"], List(body, "to-treat"));
        Assert.Equal("", Notified);
    }

    [Fact]
    public async Task FirstRun_CreatesTheTrackingIssue_WithEverythingToTreat()
    {
        Vulnerabilities("db", KnownDb);

        var body = await UpdateAsync("created.md");

        Assert.Equal([$"vulnerability {KnownDb}"], List(body, "to-treat"));
        Assert.Equal(KnownDb, Notified.Trim());
    }

    [Fact]
    public async Task ClosedIssue_IsReopened()
    {
        Issue();
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "closed"), "");

        await UpdateAsync();

        Assert.True(File.Exists(Path.Combine(_work, "gh", "reopened")));
    }

    [Fact]
    public async Task RefusedReopening_StillNotifiesTheNewVulnerability()
    {
        // Written in the issue, it is known at the next run, which would no longer notify it.
        Issue();
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "closed"), "");
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "refuse-reopening"), "");
        Vulnerabilities("db", KnownDb);

        await UpdateAsync();

        Assert.Equal(KnownDb, Notified.Trim());
    }

    private string Findings => Path.Combine(_work, "findings");

    private string IssueFile => Path.Combine(_work, "gh", "issue.md");

    private string Notified => File.ReadAllText(Path.Combine(_work, "new.txt"));

    private void Vulnerabilities(string source, params string[] entries) =>
        File.WriteAllLines(Path.Combine(Findings, $"vulnerabilities-{source}.txt"), entries);

    private void Corrections(string source, params string[] entries) =>
        File.WriteAllLines(Path.Combine(Findings, $"corrections-{source}.txt"), entries);

    private void Versions(params object[] versions) =>
        File.WriteAllText(Path.Combine(Findings, "updates.json"), JsonSerializer.Serialize(versions));

    // A version as scripts/Get-DependencyUpdates.ps1 writes it, whose TooRecent is a boolean or 'unknown'.
    private static object Version(string component, string latest, string kind, object tooRecent) => new
    {
        Component = component,
        Current = "1.0.0",
        Latest = latest,
        Kind = kind,
        Published = "2027-01-01",
        TooRecent = tooRecent,
    };

    // The body the previous run left, after the agent took the treated points out of it.
    private void Issue(string? asked = null, string[]? vulnerabilities = null, string[]? corrections = null, string[]? toTreat = null) =>
        File.WriteAllText(IssueFile, string.Join('\n',
        [
            "Vulnérabilités connues.",
            "",
            "Dernier contrôle : 2027-01-14",
            .. asked is null ? Array.Empty<string>() : [$"Dernière montée mensuelle demandée : {asked}"],
            "Dernière prise en compte : 2027-01-14",
            "",
            "<!-- to-treat -->", "```text", .. toTreat ?? [], "```", "<!-- end-to-treat -->",
            "<!-- corrections -->", "```text", .. corrections ?? [], "```", "<!-- end-corrections -->",
            "<!-- list -->", "```text", .. vulnerabilities ?? [], "```", "<!-- end -->",
            "",
        ]));

    // The entries of a list of the body, which its markers delimit.
    private static string[] List(string body, string name)
    {
        var start = $"<!-- {name} -->\n```text\n";
        var end = $"```\n<!-- {(name == "list" ? "end" : $"end-{name}")} -->";
        var from = body.IndexOf(start, StringComparison.Ordinal) + start.Length;
        return body[from..body.IndexOf(end, from, StringComparison.Ordinal)].Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private async Task<string> UpdateAsync(string written = "edited.md")
    {
        var gh = Path.Combine(_work, "gh");
        var result = await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".github", "scripts", "Update-SecurityAudit.ps1"),
            ["-Findings", Findings, "-New", Path.Combine(_work, "new.txt"), "-Now", "2027-01-15T06:11:00"], _work, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = gh + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["FAKE_GH_STATE"] = gh,
                // No real wait between two attempts of a gh call in the tests.
                ["GITHUB_RETRY_SECONDS"] = "0",
            });
        Assert.True(result.Succeeded, result.Output);
        return await File.ReadAllTextAsync(Path.Combine(gh, written));
    }

    // gh as the script calls it: the labels created, the tracking issue listed as JSON (none while issue.md is missing),
    // closed while closed exists, created or edited from a file, reopened. Any other call fails.
    private void WriteFakeGh()
    {
        const string script = """
            $ErrorActionPreference = 'Stop'
            $state = $env:FAKE_GH_STATE
            $call = $args -join ' '
            switch -Regex ($call) {
                '^label create (security-audit|harness|agent) --color \w+ --description .+ --force$' { break }
                '^issue list --label security-audit --label harness --state all --limit 1 --json number,body,state$' {
                    if (Test-Path "$state/issue.md") { @(@{ number = 227; state = $(if (Test-Path "$state/closed") { 'CLOSED' } else { 'OPEN' }); body = [IO.File]::ReadAllText("$state/issue.md") }) | ConvertTo-Json -AsArray } else { '[]' }
                    break
                }
                '^api repos/\{owner\}/\{repo\}/issues -f title=.+ -F body=@\S+ -f type=Task -f labels\[\]=security-audit -f labels\[\]=harness -f labels\[\]=agent --jq \.number$' {
                    Copy-Item ($args[5] -replace '^body=@', '') "$state/created.md"; '227'; break
                }
                '^issue edit 227 --body-file \S+$' { Copy-Item $args[-1] "$state/edited.md"; break }
                '^api -X PATCH repos/\{owner\}/\{repo\}/issues/227 -f state=open --silent$' { if (Test-Path "$state/refuse-reopening") { throw 'HTTP 504' }; Move-Item "$state/closed" "$state/reopened"; break }
                default { throw "Unexpected gh call: $call" }
            }
            """;
        var directory = Path.Combine(_work, "gh");
        Directory.CreateDirectory(directory);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(directory, "gh.ps1"), script);
            return;
        }
        var gh = Path.Combine(directory, "gh");
        File.WriteAllText(gh, $"#!/usr/bin/env pwsh\n{script}\n");
        File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
