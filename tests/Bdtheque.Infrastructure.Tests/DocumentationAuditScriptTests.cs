using System.Text;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The two steps of .github/workflows/documentation-audit.yml as the CI runs them
/// (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md): .github/scripts/Measure-Speckit.ps1 measures the
/// .speckit and AGENTS.md and lists what exceeds its budget, and .github/scripts/Update-DocumentationAudit.ps1 writes that
/// list in the tracking issue. GitHub is replaced by a fake gh, first on the path, that serves and records the tracking
/// issue from files.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class DocumentationAuditScriptTests : IAsyncLifetime
{
    private string _work = null!;

    public async Task InitializeAsync()
    {
        _work = Path.Combine(Path.GetTempPath(), $"bdtheque-documentation-audit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_work);
        await WriteAsync("AGENTS.md", Text(100));
        await WriteAsync(".speckit/index.md", Text(50));
        await WriteAsync(".speckit/gestion/index.md", Text(50));
        await WriteAsync(".speckit/gestion/socle.md", Concept("Socle", "Lu à chaque conversation.", socle: true, 300));
        await WriteAsync(".speckit/gestion/chantier.md", Concept("Chantier", "Lu pour un chantier.", socle: false, 300));
        WriteFakeGh();
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_work, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task EverythingWithinItsBudget_ListsNothing_AndReportsTheMandatoryReading()
    {
        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal("", await File.ReadAllTextAsync(Findings));
        var summary = await File.ReadAllTextAsync(Summary);
        // AGENTS.md, the two maps and the socle concept: what every conversation reads, its tokens estimated at 2.5
        // bytes each, against its budget.
        var startup = 100 + 50 + 50 + Bytes(".speckit/gestion/socle.md");
        Assert.Contains($"| Lecture imposée | {startup} | {Math.Round(startup / 2.5, MidpointRounding.ToEven)} | 800 |", summary);
    }

    [Fact]
    public async Task ConceptOverItsBudget_IsAnEntry()
    {
        await WriteAsync(".speckit/gestion/chantier.md", Concept("Chantier", "Lu pour un chantier.", socle: false, 1200));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["size .speckit/gestion/chantier.md"], await FindingsAsync());
    }

    [Fact]
    public async Task SocleConceptOverTheSocleBudget_IsAnEntry_ThoughWithinTheBudgetOfAConcept()
    {
        await WriteAsync(".speckit/gestion/socle.md", Concept("Socle", "Lu à chaque conversation.", socle: true, 600));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["socle .speckit/gestion/socle.md"], await FindingsAsync());
    }

    [Fact]
    public async Task MapOverTheSocleBudget_IsAnEntry_ThoughWithinTheBudgetOfAConcept()
    {
        // A map is read at every conversation, as a concept of the socle is: it weighs on the mandatory reading too.
        await WriteAsync(".speckit/gestion/index.md", Text(550));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["map .speckit/gestion/index.md", "startup"], await FindingsAsync());
    }

    [Fact]
    public async Task MapOfASubfolder_IsNotPartOfTheMandatoryReading_ButUnderGestionProjet()
    {
        // The map of a subfolder is read when the chantier touches the subject its parent map gives it (AGENTS.md);
        // those of gestion-projet/, which rules every chantier, are read at every conversation.
        await WriteAsync(".speckit/gestion/ecran/index.md", Text(400));
        await WriteAsync(".speckit/gestion-projet/index.md", Text(50));
        await WriteAsync(".speckit/gestion-projet/gouvernance/index.md", Text(60));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(await FindingsAsync());
        var startup = 100 + 50 + 50 + 50 + 60 + Bytes(".speckit/gestion/socle.md");
        Assert.Contains($"| Lecture imposée | {startup} | ", await File.ReadAllTextAsync(Summary));
    }

    [Fact]
    public async Task Log_IsNeverAnEntryForItsSize()
    {
        // A journal, read by its head only, where an entry is added (maintenance-du-speckit.md): its size costs no
        // session (controle-documentaire-hebdomadaire.md, rejet).
        await WriteAsync(".speckit/log.md", Text(1200));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(await FindingsAsync());
    }

    [Fact]
    public async Task RejectedSocleConcept_IsNoEntry_UntilItOutgrowsTheSizeItWasJudgedAt()
    {
        // Rejected because every session uses all of it: judged at a size, beyond which it is to judge again.
        const string path = ".speckit/gestion-projet/gouvernance/gouvernance-documentaire.md";
        await WriteAsync(path, Concept("Gouvernance", "Lu à chaque conversation.", socle: true, 8900));

        var within = await MeasureAsync(startupBudget: 100_000, socleBudget: 8000, conceptBudget: 20_000);
        Assert.True(within.Succeeded, within.Output);
        Assert.Empty(await FindingsAsync());

        await WriteAsync(path, Concept("Gouvernance", "Lu à chaque conversation.", socle: true, 9100));
        var beyond = await MeasureAsync(startupBudget: 100_000, socleBudget: 8000, conceptBudget: 20_000);
        Assert.True(beyond.Succeeded, beyond.Output);
        Assert.Equal([$"socle {path}"], await FindingsAsync());
    }

    [Fact]
    public async Task FileOtherThanAConcept_IsMeasured_WithoutBudgetNorTokens()
    {
        // A mockup is content the user decides on, which the treatment cannot shrink, and the ratio of bytes per
        // token was measured on Markdown only: counted in the reading, never an entry, its tokens not estimated.
        await WriteAsync(".speckit/visuel/maquettes/ecran/mockup.html", Text(3000));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(await FindingsAsync());
        var summary = await File.ReadAllTextAsync(Summary);
        Assert.Contains("| `.speckit/visuel/maquettes/ecran/mockup.html` | 3000 | — |", summary);
        Assert.Contains("| Autres fichiers (1 fichiers) | 3000 | — | |", summary);
    }

    [Fact]
    public async Task DescriptionTooLong_IsAnEntry()
    {
        await WriteAsync(".speckit/gestion/chantier.md", Concept("Chantier", new string('d', 81), socle: false, 300));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["description .speckit/gestion/chantier.md"], await FindingsAsync());
    }

    [Fact]
    public async Task MandatoryReadingOverItsBudget_IsAnEntry()
    {
        await WriteAsync("AGENTS.md", Text(900));

        var result = await MeasureAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["startup"], await FindingsAsync());
    }

    [Fact]
    public async Task FirstRun_CreatesTheTrackingIssue_WithoutFailing()
    {
        await File.WriteAllTextAsync(Findings, "size .speckit/a.md\nstartup\n");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        var created = await File.ReadAllTextAsync(Path.Combine(_work, "gh", "created.md"));
        Assert.Contains("<!-- list -->\n```text\nsize .speckit/a.md\nstartup\n```\n<!-- end -->", created);
        Assert.Contains("Dernier contrôle : ", created);
    }

    [Fact]
    public async Task NewEntry_RewritesTheIssue_AndListsItToNotify_WithoutFailing()
    {
        // The run's own job notifies a new entry; this step fails only on a technical problem, which the user tells
        // apart from findings to treat at a glance.
        await IssueAsync("size .speckit/a.md");
        await File.WriteAllTextAsync(Findings, "size .speckit/a.md\nstartup\n");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["startup"], await File.ReadAllLinesAsync(New));
        var edited = await File.ReadAllTextAsync(Path.Combine(_work, "gh", "edited.md"));
        Assert.Contains("<!-- list -->\n```text\nsize .speckit/a.md\nstartup\n```\n<!-- end -->", edited);
        // The rewrite drops the date of the last treatment, which makes the next one due.
        Assert.DoesNotContain("Dernière prise en compte", edited);
    }

    [Fact]
    public async Task KnownEntriesOnly_RewritesTheIssue_WithoutFailing()
    {
        await IssueAsync("size .speckit/a.md\nstartup");
        await File.WriteAllTextAsync(Findings, "startup\n");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Contains("<!-- list -->\n```text\nstartup\n```\n<!-- end -->", await File.ReadAllTextAsync(Path.Combine(_work, "gh", "edited.md")));
        // Not even an empty line: the notification job counts the lines of this file.
        Assert.Equal("", await File.ReadAllTextAsync(New));
    }

    [Fact]
    public async Task SeveralNewEntries_AreListedOnePerLine()
    {
        await IssueAsync("startup");
        await File.WriteAllTextAsync(Findings, "size .speckit/a.md\nstartup\nmap .speckit/index.md\n");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["size .speckit/a.md", "map .speckit/index.md"], await File.ReadAllLinesAsync(New));
    }

    [Fact]
    public async Task NoEntryLeft_KeepsTheIssueOpen()
    {
        // A tracking issue is never closed, even with nothing left to follow (gestion-projet/revue-tickets/issues.md): the
        // fake gh refuses any close.
        await IssueAsync("startup");
        await File.WriteAllTextAsync(Findings, "");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.False(File.Exists(Path.Combine(_work, "gh", "reopened")));
    }

    [Fact]
    public async Task ClosedIssue_IsReopened_EvenWithoutEntry()
    {
        // Closed by hand, or before the rule: the run puts it back open, whatever its entries.
        await IssueAsync("startup");
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "closed"), "");
        await File.WriteAllTextAsync(Findings, "");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.True(File.Exists(Path.Combine(_work, "gh", "reopened")));
    }

    [Fact]
    public async Task OccasionalRefusalOfGitHub_IsRetried()
    {
        // GitHub answers a call now and then with a 504, which a second attempt passes (PR #695).
        await IssueAsync("startup");
        await File.WriteAllTextAsync(Findings, "startup\n");
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "refusals.txt"), "1");

        var result = await UpdateAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal("0", (await File.ReadAllTextAsync(Path.Combine(_work, "gh", "refusals.txt"))).Trim());
    }

    [Fact]
    public async Task RefusedCreation_IsNotRetried()
    {
        // A creation refused after GitHub made it would be made twice by a new attempt: the run fails instead, and the
        // next one, finding no issue, creates it.
        await File.WriteAllTextAsync(Findings, "startup\n");
        await File.WriteAllTextAsync(Path.Combine(_work, "gh", "refuse-creation.txt"), "");

        var result = await UpdateAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Equal("1", (await File.ReadAllTextAsync(Path.Combine(_work, "gh", "creations.txt"))).Trim());
    }

    private string Findings => Path.Combine(_work, "findings.txt");

    private string Summary => Path.Combine(_work, "summary.md");

    private string New => Path.Combine(_work, "new.txt");

    private static string Text(int length) => new('x', length);

    // A concept of the given size in bytes, its header in UTF-8 included.
    private static string Concept(string title, string description, bool socle, int bytes)
    {
        var header = $"---\ntype: Gouvernance\ntitle: '{title}'\ndescription: '{description}'\n{(socle ? "tags: [socle]\n" : "")}---\n\n# {title}\n\n";
        return header + Text(Math.Max(0, bytes - Encoding.UTF8.GetByteCount(header)));
    }

    private int Bytes(string path) => Encoding.UTF8.GetByteCount(File.ReadAllText(Path.Combine(_work, path)));

    private async Task WriteAsync(string path, string content)
    {
        var file = Path.Combine(_work, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, content);
    }

    private async Task<string[]> FindingsAsync() =>
        [.. (await File.ReadAllLinesAsync(Findings)).Where(line => line.Length > 0)];

    private Task IssueAsync(string entries) => File.WriteAllTextAsync(
        Path.Combine(_work, "gh", "issue.md"),
        $"Optimisation du `.speckit/`.\n\nDernier contrôle : 2026-11-23\nDernière prise en compte : 2026-11-24\n\n<!-- list -->\n```text\n{entries}\n```\n<!-- end -->\n");

    // By default, budgets small enough for the files of the tests, in bytes; the description in characters.
    private Task<ProcessResult> MeasureAsync(int startupBudget = 800, int socleBudget = 500, int conceptBudget = 1000) =>
        Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".github", "scripts", "Measure-Speckit.ps1"),
            ["-Root", _work, "-Findings", Findings, "-Summary", Summary,
                "-StartupBudget", $"{startupBudget}", "-ConceptBudget", $"{conceptBudget}", "-SocleBudget", $"{socleBudget}",
                "-DescriptionLimit", "80"],
            _work, TimeSpan.FromMinutes(1));

    private Task<ProcessResult> UpdateAsync() => Processes.PowerShellAsync(
        Path.Combine(RepositoryFiles.Root, ".github", "scripts", "Update-DocumentationAudit.ps1"),
        ["-Findings", Findings, "-New", New], _work, TimeSpan.FromMinutes(1),
        new Dictionary<string, string>
        {
            ["PATH"] = Path.Combine(_work, "gh") + Path.PathSeparator + System.Environment.GetEnvironmentVariable("PATH"),
            ["FAKE_GH_STATE"] = Path.Combine(_work, "gh"),
            // No real wait between two attempts of a gh call in the tests.
            ["GITHUB_RETRY_SECONDS"] = "0",
        });

    // gh as the script calls it: the labels created, the tracking issue listed as JSON (none while issue.md is missing),
    // closed while closed exists, created or edited from a file, reopened. Any other call fails, as an unexpected one
    // should: a close above all, a tracking issue never being closed.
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
            switch -Regex ($call) {
                '^label create (documentation-audit|harness|agent) --color \w+ --description .+ --force$' { break }
                '^issue list --label documentation-audit --label harness --state all --limit 1 --json number,body,state$' {
                    if (Test-Path "$state/issue.md") { @(@{ number = 693; state = $(if (Test-Path "$state/closed") { 'CLOSED' } else { 'OPEN' }); body = [IO.File]::ReadAllText("$state/issue.md") }) | ConvertTo-Json -AsArray } else { '[]' }
                    break
                }
                '^api repos/\{owner\}/\{repo\}/issues -f title=.+ -F body=@\S+ -f type=Task -f labels\[\]=documentation-audit -f labels\[\]=harness -f labels\[\]=agent --jq \.number$' {
                    # Every attempt counted; a refusal of the creation, once asked for, refuses each of them.
                    $count = if (Test-Path "$state/creations.txt") { [int](Get-Content "$state/creations.txt") } else { 0 }
                    Set-Content "$state/creations.txt" ($count + 1)
                    if (Test-Path "$state/refuse-creation.txt") { throw 'HTTP 504: Gateway Timeout' }
                    Copy-Item ($args[5] -replace '^body=@', '') "$state/created.md"; '693'; break
                }
                '^issue edit 693 --body-file \S+$' { Copy-Item $args[-1] "$state/edited.md"; break }
                '^api -X PATCH repos/\{owner\}/\{repo\}/issues/693 -f state=open --silent$' { Move-Item "$state/closed" "$state/reopened"; break }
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
