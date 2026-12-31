using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The scripts of the cycle of a pull request (choix-implementation/outillage/cycle-d-une-pull-request.md), as the agent
/// runs them: scripts/Test-PushReadiness.ps1, scripts/Test-PullRequestReadiness.ps1, scripts/Get-CodexBudget.ps1 and
/// scripts/Complete-PullRequest.ps1. What they must never do is present as favourable a state that is not, or that could
/// not be read. GitHub and SonarQube Cloud are replaced by a fake gh and a fake curl, first on the path, that serve the
/// answers of the test, the --jq filters already applied, refuse any other call, and record each write.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class PullRequestCycleScriptTests : IAsyncLifetime
{
    private const string Head = "1111111111111111111111111111111111111111";
    private const string Other = "2222222222222222222222222222222222222222";
    private const string Codex = "chatgpt-codex-connector[bot]";
    private const string Repo = "repos/{owner}/{repo}";
    private const string Budget = $"{Repo}/issues/comments";
    private const string Tracking = $"{Repo}/issues?labels=quality-audit,harness&state=all";
    // Written in two parts: the whole mention must stand nowhere in what the repository publishes.
    private const string Mention = "@" + "codex";

    private readonly Dictionary<string, object?> _answers = [];
    private string _state = null!;

    public Task InitializeAsync()
    {
        _state = Path.Combine(Path.GetTempPath(), $"bdtheque-cycle-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_state);
        // Found by PowerShell under their name alone on every system, and run in the process of the script under test.
        File.WriteAllText(StatePath("gh.ps1"), """
            $arguments = @($args)
            $jq = [array]::IndexOf($arguments, '--jq')
            if ($jq -ge 0) { $arguments = @($arguments[0..($jq - 1)]) }
            $call = ($arguments -join ' ') -replace '[?&]per_page=100(&page=1)?$' -replace '\?since=[^&]+$'
            if ($call -match ' (-X|--silent)') {
                foreach ($argument in $arguments) { if ("$argument" -match '^body=@(.+)$') { $call += " <- $((Get-Content $Matches[1] -Raw).Trim())" } }
                Add-Content (Join-Path $env:FAKE_STATE 'writes.txt') $call
                return
            }
            $answers = Get-Content (Join-Path $env:FAKE_STATE 'answers.json') -Raw | ConvertFrom-Json -AsHashtable
            $key = $call -replace '^api '
            if (-not $answers.ContainsKey($key)) { throw "Unexpected gh call: $call" }
            $answer = $answers[$key]
            # A string is what a filter gives as raw text, one line per item; any other value is JSON.
            if ($answer -is [string]) { $answer -split "`n" } else { ConvertTo-Json -InputObject $answer -Depth 9 }
            """);
        File.WriteAllText(StatePath("curl.ps1"), """
            $answers = Get-Content (Join-Path $env:FAKE_STATE 'answers.json') -Raw | ConvertFrom-Json -AsHashtable
            $key = "$($args[-1])" -replace '^https://sonarcloud.io/api/' -replace '\?.*$'
            if (-not $answers.ContainsKey($key)) { $global:LASTEXITCODE = 22; return 'HTTP 503' }
            ConvertTo-Json -InputObject $answers[$key] -Depth 9
            """);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_state, recursive: true);
        return Task.CompletedTask;
    }

    // --- Test-PullRequestReadiness.ps1 ---

    [Theory]
    [InlineData("Review")]
    [InlineData("Merge")]
    public async Task PullRequestThatMeetsEveryCondition_IsReady(string moment)
    {
        ReadyPullRequest();

        var result = await ReadinessAsync(moment);

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("[unreadable]", result.Output);
    }

    [Fact]
    public async Task EachUnmetCondition_IsNamedWithWhatIsLeft()
    {
        ReadyPullRequest();
        _answers[$"{Repo}/pulls/7"] = Pull(mergeable: false, draft: true);
        _answers[$"{Repo}/compare/main...{Head}"] = "2";
        // Build passed once, then failed when run again; End-to-end never came; Extra is not required.
        _answers[Runs(Head)] = CheckRuns((1, "Build", "completed", "success"), (3, "Build", "completed", "failure"), (2, "Extra", "in_progress", null));
        _answers["qualitygates/project_status"] = new
        {
            projectStatus = new { status = "ERROR", conditions = new[] { new { status = "ERROR", metricKey = "new_coverage", actualValue = "50", errorThreshold = "80" } } },
        };
        _answers["issues/search"] = new
        {
            total = 1,
            issues = new[] { new { key = "K1", rule = "csharpsquid:S1", severity = "MAJOR", component = "p:src/A.cs", line = 4, message = "Fix it" } },
        };
        _answers["hotspots/search"] = new
        {
            paging = new { total = 1 },
            hotspots = new[] { new { key = "H1", ruleKey = "S2", vulnerabilityProbability = "HIGH", component = "p:src/B.cs", message = "Check it" } },
        };

        var result = await ReadinessAsync("Review");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("[to do] Conflict", result.Output);
        Assert.Contains("[to do] Branch up to date: 2 commit(s)", result.Output);
        Assert.Contains("missing: End-to-end", result.Output);
        Assert.Contains("failure: Build", result.Output);
        Assert.Contains("running: Extra (not required)", result.Output);
        Assert.Contains("new_coverage 50 (threshold 80)", result.Output);
        Assert.Contains("K1 csharpsquid:S1 MAJOR src/A.cs:4 Fix it", result.Output);
        Assert.Contains("H1 S2 HIGH src/B.cs: Check it", result.Output);
    }

    [Fact]
    public async Task StateThatCannotBeRead_IsNeverFavourable()
    {
        ReadyPullRequest();
        _answers[$"{Repo}/pulls/7"] = Pull(mergeable: null);
        // GitHub announces more check runs than it gave.
        _answers[Runs(Head)] = new { total = 101, runs = new[] { new { id = 1, name = "Build", status = "completed", conclusion = "success" } } };
        _answers.Remove("issues/search");
        _answers.Remove(Comments(7));

        var result = await ReadinessAsync("Merge");

        Assert.False(result.Succeeded, result.Output);
        foreach (var check in new[] { "Conflict", "Checks", "SonarQube Cloud", "Codex approval" })
            Assert.Contains($"[unreadable] {check}", result.Output);
    }

    [Fact]
    public async Task AnalysisOfAnEarlierCommit_AndDraft_BlockTheMerge()
    {
        ReadyPullRequest();
        _answers[$"{Repo}/pulls/7"] = Pull(draft: true);
        _answers["project_pull_requests/list"] = Analysis(Other);

        var result = await ReadinessAsync("Merge");

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("[to do] Pull request: it is a draft", result.Output);
        Assert.Contains("[to do] SonarQube Cloud: the head commit is not analysed yet", result.Output);
    }

    [Theory]
    [InlineData("completed", Head, false, "+1", true)]
    [InlineData("completed", Head, false, "", false)]
    [InlineData("completed", Head, true, "+1", false)]
    [InlineData("completed", Other, false, "+1", false)]
    [InlineData("running", Head, false, "+1", false)]
    [InlineData("completed", Head, false, "+1 eyes", false)]
    public async Task ThumbsUpOfCodex_ApprovesOnlyTheCommitOfItsLastCompletedReview(
        string status, string reviewed, bool findings, string reactions, bool approved)
    {
        ReadyPullRequest();
        _answers[Comments(7)] = new[] { Summary(status, reviewed, findings) };
        _answers[Reactions(7)] = reactions.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(content => new { login = Codex, content });

        var result = await ReadinessAsync("Merge");

        Assert.Equal(approved, result.Output.Contains("[ok] Codex approval"));
        Assert.Equal(approved, result.Succeeded);
    }

    [Theory]
    [InlineData(Head, Codex, true)]
    [InlineData(Other, Codex, false)]
    [InlineData(Head, "someone", false)]
    public async Task ConclusionOfCodex_ApprovesTheCommitItNames(string reviewed, string author, bool approved)
    {
        ReadyPullRequest();
        // The summary still says that the review runs, as seen on a pull request approved by its conclusion.
        _answers[Comments(7)] = new[]
        {
            Summary("running", null, null),
            Comment($"<!-- codex-review-receipt:v1 -->\nDidn't find any major issues.\n\n**Reviewed commit:** `{reviewed[..10]}`", DateTimeOffset.UtcNow, author),
        };
        _answers[Reactions(7)] = Array.Empty<object>();

        var result = await ReadinessAsync("Merge");

        Assert.Equal(approved, result.Succeeded);
    }

    // --- Get-CodexBudget.ps1, on Thursday 2026-12-31 at 12:00 UTC; the week began on Tuesday 29 at 00:00 in Paris ---

    [Theory]
    [InlineData("", null, true, "no notice")]
    [InlineData("2026-12-31T09:00:00Z", null, false, "Codex budget: blocked until 2026-12-31 15:00")]
    // A review after the notice does not end its delay.
    [InlineData("2026-12-31T09:00:00Z", "2026-12-31T10:00:00Z", false, "Codex budget: blocked until 2026-12-31 15:00")]
    [InlineData("2026-12-31T04:00:00Z", null, false, "Codex budget: read https://notice/0")]
    [InlineData("2026-12-31T04:00:00Z", "2026-12-31T10:00:00Z", true, "reviewed since")]
    [InlineData("2026-12-30T05:00:00Z 2026-12-30T10:00:00Z", null, false, "Codex budget: blocked until 2027-01-05 00:00")]
    [InlineData("2026-12-30T05:00:00Z 2026-12-30T10:00:00Z", "2026-12-30T12:00:00Z", true, "reviewed since")]
    public async Task NoticesOfCodex_GiveTheEndOfTheDelay(string notices, string? review, bool clear, string expected)
    {
        var comments = notices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select((time, index) => Comment("You have reached your Codex usage limits.", DateTimeOffset.Parse(time), url: $"https://notice/{index}"))
            .ToList();
        if (review is not null) comments.Add(Comment("Didn't find any major issues.", DateTimeOffset.Parse(review)));
        _answers[Budget] = comments;

        var result = await RunAsync("Get-CodexBudget.ps1", ["-Now", "2026-12-31T12:00:00Z"]);

        Assert.Equal(clear, result.Succeeded);
        Assert.Contains(expected, result.Output);
    }

    [Fact]
    public async Task UnreadableNotices_DoNotAllowAReview()
    {
        var result = await RunAsync("Get-CodexBudget.ps1", []);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("[unreadable] Codex budget", result.Output);
    }

    // --- Complete-PullRequest.ps1 ---

    [Fact]
    public async Task MergedPullRequest_IsClosedOnceAndForAll()
    {
        MergedPullRequest("Closes #12\n\nVoir #13.");
        Closing(12, "Clôture de **#12**.");

        var result = await CompleteAsync();

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                $"api {Repo}/issues/12/comments -F body=@{StatePath(Path.Combine("closing", "12.md"))} --silent <- Clôture de **#12**.",
                $"api -X PUT {Repo}/issues/12/lock -f lock_reason=resolved --silent",
                $"api -X DELETE {Repo}/git/refs/heads/claude/topic --silent",
                $"api -X PUT {Repo}/issues/7/lock -f lock_reason=resolved --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task RunAgain_WritesNothingTwice()
    {
        MergedPullRequest("Closes #12");
        Closing(12, "Clôture.\nSuite.\n");
        _answers[Comments(12)] = new[] { new { body = "Clôture.\r\nSuite." } };
        _answers[$"{Repo}/issues/12"] = new { state = "closed", pull = false };
        _answers[$"{Repo}/issues/7"] = "true";
        _answers[Branch] = Array.Empty<object>();

        var result = await CompleteAsync();

        Assert.True(result.Succeeded, result.Output);
        // The fake gives one answer per address, that of the state here: the ticket reads as not locked yet.
        Assert.Equal([$"api -X PUT {Repo}/issues/12/lock -f lock_reason=resolved --silent"], Writes());
    }

    [Theory]
    [InlineData("still open")]
    [InlineData("no closing comment")]
    [InlineData("mention of Codex")]
    [InlineData("not merged")]
    public async Task IncompleteClosing_WritesNothing(string problem)
    {
        MergedPullRequest("Closes #12, closes #14");
        Closing(12, problem == "mention of Codex" ? Mention : "Clôture.");
        if (problem != "no closing comment") Closing(14, "Clôture.");
        if (problem == "still open") _answers[$"{Repo}/issues/14"] = new { state = "open", pull = false };
        if (problem == "not merged") _answers[$"{Repo}/pulls/7"] = Pull();

        var result = await CompleteAsync();

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains(problem, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task BranchWithCommitsOfItsOwn_IsKept()
    {
        MergedPullRequest("Sans ticket.");
        _answers[Branch] = new[] { new { @ref = "refs/heads/claude/topic", sha = Other } };

        var result = await RunAsync("Complete-PullRequest.ps1", ["-PullRequest", "7"]);

        Assert.False(result.Succeeded, result.Output);
        Assert.DoesNotContain(Writes(), write => write.Contains("DELETE"));
    }

    // --- Test-PushReadiness.ps1 ---

    [Fact]
    public async Task BranchWithNothingLeft_IsReadyToPush()
    {
        await using var git = await BranchAsync();
        git.Write("src/A.cs", "// changed\n");
        await git.CommitAsync("feat: change");

        var result = await PushAsync(git);

        Assert.True(result.Succeeded, result.Output);
        Assert.DoesNotContain("[unreadable]", result.Output);
    }

    [Fact]
    public async Task EachOmission_IsNamedBeforeThePush()
    {
        await using var git = await BranchAsync();
        await git.GitAsync("checkout", "--quiet", "main");
        git.Write("src/Other.cs", "// meanwhile\n");
        await git.CommitAsync("feat: meanwhile");
        await git.GitAsync("checkout", "--quiet", "claude/topic");
        git.Write("src/A.cs", "// changed\n");
        git.Write(".speckit/regle.md", Document("L''autre description"));
        await git.CommitAsync($"feat: change\n\n{Mention} review");
        git.Write("src/Forgotten.cs", "");
        const string entry = "style IDE0005 src/A.cs";
        _answers[Tracking] = new[] { new { number = 381, body = $"<!-- list -->\n2026-12-01 {entry}\n2026-12-01 style IDE0005 src/B.cs\n<!-- end -->" } };
        // Ready for review: the push would trigger a review while one is running.
        _answers[PullOfBranch] = new[] { new { number = 7, title = "feat: change", body = "Sans dette.", draft = false } };
        _answers[Reactions(7)] = new[] { new { login = Codex, content = "eyes" } };

        var result = await PushAsync(git);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("?? src/Forgotten.cs", result.Output);
        Assert.Contains("1 commit(s) of origin/main to integrate", result.Output);
        Assert.Contains("[to do] log.md", result.Output);
        Assert.Contains(".speckit/index.md: not the description of regle.md", result.Output);
        Assert.Contains(entry, result.Output);
        Assert.DoesNotContain("src/B.cs", result.Output);
        Assert.Contains("[to do] No mention of Codex", result.Output);
        Assert.Contains("[to do] Codex: a review is running", result.Output);
    }

    [Fact]
    public async Task DescriptionAboutToBePublished_AnswersForTheQualityDebt()
    {
        await using var git = await BranchAsync();
        git.Write("src/A.cs", "// changed\n");
        git.Write(".speckit/regle.md", Document("L''autre description"));
        git.Write(".speckit/index.md", "* [Règle](regle.md) - L'autre description\n");
        git.Write(".speckit/log.md", "# Journal\n\n## 2026-12-31\n\n* **Choix** : autre.\n");
        git.Write("docs/tech/page.md", "---\ndescription: 'Page'\ncode:\n  - 'src/**'\n---\nChanged\n");
        await git.CommitAsync("feat: change");
        _answers[Tracking] = new[] { new { number = 381, body = "<!-- list -->\n2026-12-01 style IDE0005 src/A.cs\n<!-- end -->" } };
        var description = StatePath("body.md");
        await File.WriteAllTextAsync(description, "<!-- quality-debt -->\nfixed style IDE0005 src/A.cs\n<!-- end-quality-debt -->\n");
        var comment = StatePath("comment.md");
        await File.WriteAllTextAsync(comment, "Rien.");

        var result = await PushAsync(git, description, comment);

        Assert.True(result.Succeeded, result.Output);
    }

    [Fact]
    public async Task PageLeftUnchanged_AndUnreachableGitHub_BlockThePush()
    {
        await using var git = await BranchAsync();
        git.Write("docs/tech/page.md", "---\ndescription: 'Page'\ncode:\n  - 'src/**'\n---\n");
        await git.CommitAsync("docs: page");
        await git.GitAsync("branch", "--force", "main", "HEAD");
        git.Write("src/A.cs", "// changed\n");
        await git.CommitAsync("feat: change");
        _answers.Clear();

        var result = await PushAsync(git);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("[to do] Technical documentation: These pages describe a changed file and are unchanged: docs/tech/page.md", result.Output);
        foreach (var check in new[] { "Quality debt", "No mention of Codex", "Codex" })
            Assert.Contains($"[unreadable] {check}:", result.Output);
    }

    private static string PullOfBranch => $"{Repo}/pulls?state=open&head={{owner}}:claude%2Ftopic";

    private static string Branch => $"{Repo}/git/matching-refs/heads/claude/topic";

    private static string Comments(int number) => $"{Repo}/issues/{number}/comments";

    private static string Reactions(int number) => $"{Repo}/issues/{number}/reactions";

    private static string Runs(string commit) => $"{Repo}/commits/{commit}/check-runs";

    private static object Pull(bool? mergeable = true, bool draft = false, bool merged = false, string body = "") => new
    {
        state = merged ? "closed" : "open",
        merged,
        draft,
        mergeable,
        body,
        merge_commit_sha = Other,
        head = new { sha = Head, @ref = "claude/topic", repo = new { full_name = "o/r" } },
        @base = new { @ref = "main", repo = new { full_name = "o/r" } },
    };

    private static object CheckRuns(params (int Id, string Name, string Status, string? Conclusion)[] runs) =>
        new { total = runs.Length, runs = runs.Select(run => new { id = run.Id, name = run.Name, status = run.Status, conclusion = run.Conclusion }) };

    private static object Analysis(string commit) =>
        new { pullRequests = new[] { new { key = "7", commit = new { sha = commit } } } };

    private static object Comment(string body, DateTimeOffset at, string login = Codex, string url = "https://comment") =>
        new { login, created_at = at, updated_at = at, html_url = url, body };

    private static object Summary(string status, string? commit, bool? findings)
    {
        var state = JsonSerializer.Serialize(new { code_review = new { commit_sha = commit, has_any_findings = findings, status }, other = new { status } });
        return Comment($"<!-- codex-pull-request-review-summary -->\n<!-- codex-review-state:v1 {state} -->", DateTimeOffset.UtcNow);
    }

    private void ReadyPullRequest()
    {
        _answers[$"{Repo}/pulls/7"] = Pull();
        _answers[$"{Repo}/compare/main...{Head}"] = "0";
        _answers[$"{Repo}/rules/branches/main"] = "Build\nEnd-to-end";
        // A run cancelled, then replaced by the one that passed.
        _answers[Runs(Head)] = CheckRuns(
            (4, "Build", "completed", "success"), (1, "Build", "completed", "cancelled"), (2, "End-to-end", "completed", "skipped"));
        _answers[$"{Repo}/commits/{Head}/status"] = Array.Empty<object>();
        _answers["project_pull_requests/list"] = Analysis(Head);
        _answers["qualitygates/project_status"] = new { projectStatus = new { status = "OK", conditions = Array.Empty<object>() } };
        _answers["issues/search"] = new { total = 0, issues = Array.Empty<object>() };
        _answers["hotspots/search"] = new { paging = new { total = 0 }, hotspots = Array.Empty<object>() };
        _answers[Budget] = Array.Empty<object>();
        _answers[Comments(7)] = new[] { Summary("completed", Head, false) };
        _answers[Reactions(7)] = new[] { new { login = Codex, content = "+1" } };
    }

    private void MergedPullRequest(string body)
    {
        _answers[$"{Repo}/pulls/7"] = Pull(mergeable: null, merged: true, body: body);
        foreach (var ticket in new[] { 12, 14 })
        {
            _answers[$"{Repo}/issues/{ticket}"] = new { state = "closed", pull = false };
            _answers[Comments(ticket)] = Array.Empty<object>();
        }
        _answers[$"{Repo}/issues/7"] = "false";
        _answers[Branch] = new[] { new { @ref = "refs/heads/claude/topic", sha = Head }, new { @ref = "refs/heads/claude/topic-2", sha = Other } };
    }

    private void Closing(int ticket, string comment)
    {
        Directory.CreateDirectory(StatePath("closing"));
        File.WriteAllText(StatePath(Path.Combine("closing", $"{ticket}.md")), comment);
    }

    private static string Document(string description) => $"---\ntype: Règle\ndescription: '{description}'\n---\n\n# Règle\n";

    // A branch at the point where it left main, on a repository that is its own remote.
    private async Task<GitFixture> BranchAsync()
    {
        var git = await GitFixture.CreateAsync();
        git.Write("src/A.cs", "");
        git.Write(".speckit/regle.md", Document("L''objet : la règle"));
        git.Write(".speckit/index.md", "* [Règle](regle.md) - L'objet : la règle\n");
        git.Write(".speckit/log.md", "# Journal\n");
        git.Write("docs/tech/index.md", "* [Page](page.md) - Page\n");
        git.Write("docs/tech/page.md", "---\ndescription: 'Page'\n---\n");
        await git.CommitAsync("chore: start");
        await git.GitAsync("remote", "add", "origin", ".");
        await git.GitAsync("checkout", "--quiet", "-b", "claude/topic");
        _answers[PullOfBranch] = Array.Empty<object>();
        _answers[Tracking] = new[] { new { number = 381, body = "" } };
        return git;
    }

    private Task<ProcessResult> ReadinessAsync(string moment) =>
        RunAsync("Test-PullRequestReadiness.ps1", ["-PullRequest", "7", "-For", moment]);

    private Task<ProcessResult> CompleteAsync() =>
        RunAsync("Complete-PullRequest.ps1", ["-PullRequest", "7", "-Comments", StatePath("closing")]);

    private Task<ProcessResult> PushAsync(GitFixture git, params string[] texts) => RunAsync("Test-PushReadiness.ps1", texts, git.Root);

    private string StatePath(string file) => Path.Combine(_state, file);

    private string[] Writes() => File.Exists(StatePath("writes.txt")) ? File.ReadAllLines(StatePath("writes.txt")) : [];

    private async Task<ProcessResult> RunAsync(string script, string[] arguments, string? workingDirectory = null)
    {
        await File.WriteAllTextAsync(StatePath("answers.json"), JsonSerializer.Serialize(_answers));
        return await Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, "scripts", script), arguments, workingDirectory ?? _state, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = _state + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["FAKE_STATE"] = _state,
                // No real wait between two attempts of a call in the tests.
                ["GITHUB_RETRY_SECONDS"] = "0",
            });
    }
}
