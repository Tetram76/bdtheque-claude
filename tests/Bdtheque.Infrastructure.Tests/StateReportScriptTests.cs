using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// .github/scripts/Test-StateReport.ps1 as the CI runs it (choix-implementation/outillage/rapport-d-etat.md): it compares
/// the state report of an interrupted chantier with its template, the real one
/// (gestion-projet/gouvernance/interruption-et-reprise-d-un-chantier.md), and with the head of its pull request, then puts
/// its verdict on that commit. GitHub is replaced by a fake gh, first on the path, that serves the reports and the head
/// from files and records the verdict.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class StateReportScriptTests : IAsyncLifetime
{
    private const string Head = "0942f7f2c1d3e5a7b9081726354453627180a9bc";

    private const string Report = """
        <!-- state-report -->
        ## Rapport d'état du chantier

        ### Repères

        - Ticket : #812
        - Branche : `feat/fiche-serie`
        - Dernier commit poussé : 0942f7f2

        ### Limitation rencontrée

        - Tenté : `docker pull postgres`
        - Refus :
          ```text
          ## denied: <none>
          ```
        - Conséquence : les tests de l'API ne démarrent pas

        ### Fait

        - Modèle et migration ; vérifié par `dotnet build`, réussi

        ### Commencé, inachevé

        Aucun

        ### Reste à faire

        1. Endpoint de lecture
        2. Écran

        ### Décisions et validations de l'utilisateur

        Aucun

        ### En attente

        Aucun

        ### Constats utiles à la suite

        Aucun
        """;

    private string _gitHub = null!;

    public Task InitializeAsync()
    {
        _gitHub = Path.Combine(Path.GetTempPath(), $"bdtheque-gh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_gitHub);
        WriteFakeGh();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_gitHub, recursive: true);
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task CompleteReport_IsAccepted(string lineEnding)
    {
        var (state, description) = await VerdictAsync(Report.ReplaceLineEndings(lineEnding));

        Assert.Equal("success", state);
        Assert.Equal("complete", description);
    }

    [Theory]
    [InlineData("### En attente\n\nAucun\n\n", "", "missing section: En attente")]
    [InlineData("### Reste à faire\n\n1. Endpoint de lecture\n2. Écran", "### Reste à faire", "empty section: Reste à faire")]
    [InlineData("### Fait", "### Notes\n\nLibre\n\n### Fait", "sections added or out of order")]
    [InlineData("- Ticket : #812\n", "", "missing in Repères: Ticket")]
    [InlineData("- Conséquence : les tests de l'API ne démarrent pas", "- Conséquence :", "missing in Limitation rencontrée: Conséquence")]
    [InlineData("  ## denied: <none>\n", "", "missing in Limitation rencontrée: Refus")]
    [InlineData("- Modèle et migration ; vérifié par `dotnet build`, réussi", "```text\n```", "empty section: Fait")]
    [InlineData("#812", "#<numéro, ou « Aucun »>", "left as in the template: <numéro, ou « Aucun »>")]
    [InlineData("feat/fiche-serie", "feat/autre", "branch is not that of the pull request: feat/fiche-serie")]
    [InlineData("0942f7f2", "1111111", "commit is not the head of the pull request: 0942f7f2")]
    public async Task FaultyReport_IsRefused_WithItsFault(string text, string replacement, string fault)
    {
        var report = Report.ReplaceLineEndings("\n");
        Assert.Contains(text, report);

        var (state, description) = await VerdictAsync(report.Replace(text, replacement));

        Assert.Equal("failure", state);
        Assert.Equal(fault, description);
    }

    // An exact message may look like an entry of the report.
    [Fact]
    public async Task ListInACodeBlock_IsContent()
    {
        var report = Report.ReplaceLineEndings("\n");

        var (state, description) = await VerdictAsync(report.Replace("## denied: <none>", "- Conséquence :"));

        Assert.Equal(("success", "complete"), (state, description));
    }

    [Fact]
    public async Task PullRequestReadyForReview_IsRefused()
    {
        await ServeAsync(Report, draft: false);

        var result = await RunAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(("failure", "pull request is not a draft"), await WrittenAsync());
    }

    // Deleted, or edited into another comment: the verdict of a report must not outlive it.
    [Fact]
    public async Task ReportGone_IsRefused()
    {
        await ServeAsync(null);

        var result = await RunAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(("failure", "no state report"), await WrittenAsync());
    }

    [Fact]
    public async Task SeveralReports_TheLastOneIsJudged()
    {
        await ServeAsync(Report, earlier: "<!-- state-report -->\nPremière interruption.");

        var result = await RunAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(("success", "complete"), await WrittenAsync());
    }

    [Fact]
    public async Task ManyFaults_AreCutInTheVerdict_AndWholeInTheLog()
    {
        await ServeAsync("<!-- state-report -->\nTout est dit dans la Pull Request.");

        var result = await RunAsync();

        Assert.True(result.Succeeded, result.Output);
        var (state, description) = await WrittenAsync();
        Assert.Equal("failure", state);
        // The longest description GitHub takes.
        Assert.Equal(140, description.Length);
        Assert.Contains("missing section: Constats utiles à la suite", result.Output);
    }

    // The template is read, never copied in the script: one the script could not read must not accept every report.
    [Fact]
    public async Task UnreadableTemplate_FailsWithoutVerdict()
    {
        await ServeAsync(Report);
        var template = Path.Combine(_gitHub, "template.md");
        await File.WriteAllTextAsync(template, "# Interruption et reprise\n");

        var result = await RunAsync("-Template", template);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("No template", result.Output);
        Assert.False(File.Exists(Path.Combine(_gitHub, "verdict.json")));
    }

    private async Task<(string State, string Description)> VerdictAsync(string report)
    {
        await ServeAsync(report);
        var result = await RunAsync();
        Assert.True(result.Succeeded, result.Output);
        return await WrittenAsync();
    }

    private async Task<(string State, string Description)> WrittenAsync()
    {
        using var verdict = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(_gitHub, "verdict.json")));
        return (verdict.RootElement.GetProperty("state").GetString()!, verdict.RootElement.GetProperty("description").GetString()!);
    }

    private async Task ServeAsync(string? report, bool draft = true, string? earlier = null)
    {
        await File.WriteAllLinesAsync(
            Path.Combine(_gitHub, "reports.jsonl"),
            new[] { earlier, report }.OfType<string>().Select(body => JsonSerializer.Serialize(new { body })));
        await File.WriteAllTextAsync(
            Path.Combine(_gitHub, "pull-request.json"), JsonSerializer.Serialize(new { @ref = "feat/fiche-serie", sha = Head, draft }));
    }

    // gh as the script calls it, the --jq filters already applied. PowerShell finds a script of the path by its name, gh.ps1
    // on Windows, an executable gh elsewhere, before the gh installed further on.
    private void WriteFakeGh()
    {
        const string script = $$"""
            $ErrorActionPreference = 'Stop'
            [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
            $state = $env:FAKE_GH_STATE
            $call = $args -join ' '
            switch -Regex ($call) {
                '^api --paginate repos/\{owner\}/\{repo\}/issues/900/comments\?per_page=100 --jq ' { Get-Content "$state/reports.jsonl"; break }
                '^api repos/\{owner\}/\{repo\}/pulls/900 --jq ' { Get-Content "$state/pull-request.json"; break }
                '^api repos/\{owner\}/\{repo\}/statuses/{{Head}} -f context=State report -f state=(\w+) -f description=(.*) -f target_url=https://example\.test/run --silent$' {
                    @{ state = $Matches[1]; description = $Matches[2] } | ConvertTo-Json | Set-Content "$state/verdict.json"
                    break
                }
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

    private Task<ProcessResult> RunAsync(params string[] more) =>
        Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".github", "scripts", "Test-StateReport.ps1"),
            ["-PullRequest", "900", "-Run", "https://example.test/run", .. more],
            _gitHub, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = _gitHub + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["FAKE_GH_STATE"] = _gitHub,
                // No real wait between two attempts of a gh call in the tests.
                ["GITHUB_RETRY_SECONDS"] = "0",
            });
}
