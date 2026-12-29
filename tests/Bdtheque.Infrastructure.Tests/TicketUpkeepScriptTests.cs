using System.Text.Json;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The scripts of the ticket upkeep as the CI runs them (choix-implementation/outillage/tenue-des-tickets.md):
/// .github/scripts/Remove-ErgonomyPoint.ps1 removes the point of a closed ticket from the tracking issue of the
/// ergonomics harness, and .github/scripts/Sync-PullRequestTickets.ps1 gives a pull request the labels and the milestone
/// of the tickets it closes, without ever removing what the user put. GitHub is replaced by a fake gh, first on the path,
/// that serves its state from files and records each write.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class TicketUpkeepScriptTests : IAsyncLifetime
{
    private const string Repository = "Tetram76/bdtheque-claude";
    private const string User = "Tetram76";
    private const string Workflow = "github-actions[bot]";

    private static readonly Milestone Version2 = new(5, "v0.2.0");
    private static readonly Milestone Version9 = new(9, "v0.9.0");
    private static readonly Milestone Version10 = new(8, "v0.10.0");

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
    public async Task ClosedTicket_LosesItsPoint_AndEveryOtherLineIsKept(string lineEnding)
    {
        // #85 and #8570 share digits with #857, and another point names it in its title.
        string[] lines =
        [
            "État du contrôle, suivi depuis #857.", "", "Dernière prise en compte : 2026-12-28", "",
            "- #85 Fiche → liste", "- #857 Montant et devise", "- #8570 Suite de #857", "", "---", "_Generated_",
        ];
        await TrackAsync(string.Join(lineEnding, lines));

        var result = await RemovePointAsync(857);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(string.Join(lineEnding, lines.Where(line => line != "- #857 Montant et devise")), await EditedAsync());
    }

    [Fact]
    public async Task ClosedTicketOutsideTheHarness_LeavesTheTrackingIssueUntouched()
    {
        await TrackAsync("Suivi, voir #900.\n\n- #857 Montant et devise\n");

        var result = await RemovePointAsync(900);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task MissingTrackingIssue_FailsInsteadOfRemovingNothing()
    {
        var result = await RemovePointAsync(857);

        Assert.False(result.Succeeded, result.Output);
        Assert.Contains("No tracking issue", result.Output);
    }

    [Fact]
    public async Task PullRequest_ReceivesTheLabelsAndTheMilestoneOfItsTicket()
    {
        await PullRequestAsync(882, new PullRequest(["ui"], null, [new Ticket(856, ["ui", "agent", "good first issue"], Version9)]));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "api repos/{owner}/{repo}/issues/882/labels -f labels[]=agent -f labels[]=good first issue --silent",
                "api -X PATCH repos/{owner}/{repo}/issues/882 -F milestone=9 --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task PullRequestAlreadyLikeItsTicket_IsNotWritten()
    {
        await PullRequestAsync(882, new PullRequest(["agent", "ui"], Version9, [new Ticket(856, ["ui", "agent"], Version9)]));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task LabelTheTicketLost_IsRemoved_UnlessTheUserPutIt()
    {
        await PullRequestAsync(882, new PullRequest(["good first issue", "tests", "ci", "ui"], null, [new Ticket(856, ["ui"], null)]));
        // ci: put by the workflow, then taken off and put back by the user, whose choice it has become.
        await EventsAsync(
            882,
            Labeled("good first issue", Workflow), Labeled("tests", User), Labeled("ci", Workflow), Labeled("ci", User));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(["api -X DELETE repos/{owner}/{repo}/issues/882/labels/good%20first%20issue --silent"], Writes());
    }

    [Fact]
    public async Task MilestoneOfTheWorkflow_FollowsTheTicket()
    {
        await PullRequestAsync(882, new PullRequest([], Version2, [new Ticket(856, [], Version9)]));
        await PullRequestAsync(883, new PullRequest([], Version2, [new Ticket(857, [], null)]));
        await EventsAsync(882, Milestoned(Version2, Workflow));
        await EventsAsync(883, Milestoned(Version2, Workflow));

        var changed = await SyncPullRequestAsync(882);
        var removed = await SyncPullRequestAsync(883);

        Assert.True(changed.Succeeded, changed.Output);
        Assert.True(removed.Succeeded, removed.Output);
        Assert.Equal(
            [
                "api -X PATCH repos/{owner}/{repo}/issues/882 -F milestone=9 --silent",
                "api -X PATCH repos/{owner}/{repo}/issues/883 -F milestone=null --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task MilestoneOfTheUser_IsKept()
    {
        await PullRequestAsync(882, new PullRequest([], Version2, [new Ticket(856, [], Version9)]));
        await EventsAsync(882, Milestoned(Version9, Workflow), Milestoned(Version2, User));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task LinkedTickets_GiveAllTheirLabels_AndTheMilestoneOfTheCurrentVersion()
    {
        // The lowest open version, by its number: v0.9.0 comes before v0.10.0, listed first.
        await OpenMilestonesAsync(Version10, Version9);
        await PullRequestAsync(882, new PullRequest([], null, [new Ticket(856, ["ui"], Version10), new Ticket(867, ["ci", "ui"], null)]));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "api repos/{owner}/{repo}/issues/882/labels -f labels[]=ci -f labels[]=ui --silent",
                "api -X PATCH repos/{owner}/{repo}/issues/882 -F milestone=9 --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task LinkedTicketsWithoutMilestone_GiveNone()
    {
        await OpenMilestonesAsync(Version9);
        await PullRequestAsync(882, new PullRequest([], null, [new Ticket(856, [], null), new Ticket(867, [], null)]));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task PullRequestThatNoLongerClosesATicket_LosesOnlyWhatTheWorkflowPut()
    {
        await PullRequestAsync(882, new PullRequest(["ui", "ci"], Version9, []));
        await EventsAsync(882, Labeled("ui", Workflow), Labeled("ci", User), Milestoned(Version9, Workflow));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "api -X DELETE repos/{owner}/{repo}/issues/882/labels/ui --silent",
                "api -X PATCH repos/{owner}/{repo}/issues/882 -F milestone=null --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task TicketOfAnotherRepository_GivesNothing()
    {
        // Its milestone and its labels are those of its own repository.
        await PullRequestAsync(882, new PullRequest([], null, [new Ticket(1, ["bug"], Version2, "Tetram76/other")]));

        var result = await SyncPullRequestAsync(882);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    [Fact]
    public async Task ChangedTicket_IsFollowedByEachOpenPullRequestOfTheRepositoryThatClosesIt()
    {
        // #881 is a pull request of another repository, whose number designates here one that must not be touched.
        await ClosingPullRequestsAsync(
            856, new(880, "MERGED"), new(881, "OPEN", "Tetram76/other"), new(882, "OPEN"), new(883, "OPEN"));
        await PullRequestAsync(881, new PullRequest([], null, [new Ticket(855, ["ci"], null)]));
        await PullRequestAsync(882, new PullRequest([], null, [new Ticket(856, ["ui"], null)]));
        await PullRequestAsync(883, new PullRequest([], null, [new Ticket(856, ["ui"], null)]));

        var result = await RunAsync("Sync-PullRequestTickets.ps1", ["-Issue", "856"]);

        Assert.True(result.Succeeded, result.Output);
        Assert.Equal(
            [
                "api repos/{owner}/{repo}/issues/882/labels -f labels[]=ui --silent",
                "api repos/{owner}/{repo}/issues/883/labels -f labels[]=ui --silent",
            ],
            Writes());
    }

    [Fact]
    public async Task ChangedTicketWithoutPullRequest_WritesNothing()
    {
        await ClosingPullRequestsAsync(856);

        var result = await RunAsync("Sync-PullRequestTickets.ps1", ["-Issue", "856"]);

        Assert.True(result.Succeeded, result.Output);
        Assert.Empty(Writes());
    }

    private sealed record Milestone(int Number, string Title);

    private sealed record Ticket(int Number, string[] Labels, Milestone? Milestone, string Repository = Repository);

    private sealed record PullRequest(string[] Labels, Milestone? Milestone, Ticket[] Tickets);

    private sealed record ClosingPullRequest(int Number, string State, string Repository = Repository);

    // gh as the scripts call it, the --jq filters already applied. Each write is recorded in writes.txt, whole. A failure
    // stops the fake and, run as its own process outside Windows, exits non-zero, as gh does. PowerShell finds a script of
    // the path by its name, gh.ps1 on Windows, an executable gh elsewhere, before the gh installed further on.
    private void WriteFakeGh()
    {
        const string script = """
            $ErrorActionPreference = 'Stop'
            [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
            $state = $env:FAKE_GH_STATE
            $call = $args -join ' '
            switch -Regex ($call) {
                '^issue list --label ergonomy-audit --label harness --state all --limit 1 --json number,body,state$' {
                    if (Test-Path "$state/issue.md") { @(@{ number = 371; body = [IO.File]::ReadAllText("$state/issue.md"); state = 'OPEN' }) | ConvertTo-Json -AsArray } else { '[]' }
                    break
                }
                '^issue edit 371 --body-file \S+$' { Copy-Item $args[-1] "$state/edited.md"; Add-Content "$state/writes.txt" 'issue edit 371'; break }
                '(?s)^api graphql -f query=.*closedByPullRequestsReferences.* -F owner=\{owner\} -F repo=\{repo\} -F number=(\d+)$' { Get-Content "$state/closing-$($Matches[1]).json"; break }
                '(?s)^api graphql -f query=.*closingIssuesReferences.* -F owner=\{owner\} -F repo=\{repo\} -F number=(\d+)$' { Get-Content "$state/pull-request-$($Matches[1]).json"; break }
                '^api repos/\{owner\}/\{repo\}/milestones\?state=open&per_page=100$' { Get-Content "$state/milestones.json"; break }
                '^api --paginate repos/\{owner\}/\{repo\}/issues/(\d+)/events\?per_page=100 --jq ' { Get-Content "$state/events-$($Matches[1]).txt"; break }
                '^api (-X (PATCH|DELETE) )?repos/\{owner\}/\{repo\}/issues/\d+.* --silent$' { Add-Content "$state/writes.txt" $call; break }
                default { throw "Unexpected gh call: $call" }
            }
            """;
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(StatePath("gh.ps1"), script);
            return;
        }
        var gh = StatePath("gh");
        File.WriteAllText(gh, $"#!/usr/bin/env pwsh\n{script}\n");
        File.SetUnixFileMode(gh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private string StatePath(string file) => Path.Combine(_gitHub, file);

    private Task TrackAsync(string body) => File.WriteAllTextAsync(StatePath("issue.md"), body);

    private Task<string> EditedAsync() => File.ReadAllTextAsync(StatePath("edited.md"));

    private string[] Writes() => File.Exists(StatePath("writes.txt")) ? File.ReadAllLines(StatePath("writes.txt")) : [];

    private static string Answer(object repository) => JsonSerializer.Serialize(new { data = new { repository } });

    private static object? Node(Milestone? milestone) =>
        milestone is null ? null : new { number = milestone.Number, title = milestone.Title };

    private static object Nodes(string[] labels) => new { nodes = labels.Select(name => new { name }) };

    private Task PullRequestAsync(int number, PullRequest pullRequest) =>
        File.WriteAllTextAsync(
            StatePath($"pull-request-{number}.json"),
            Answer(new
            {
                nameWithOwner = Repository,
                pullRequest = new
                {
                    milestone = Node(pullRequest.Milestone),
                    labels = Nodes(pullRequest.Labels),
                    closingIssuesReferences = new
                    {
                        nodes = pullRequest.Tickets.Select(ticket => new
                        {
                            number = ticket.Number,
                            repository = new { nameWithOwner = ticket.Repository },
                            milestone = Node(ticket.Milestone),
                            labels = Nodes(ticket.Labels),
                        }),
                    },
                },
            }));

    private Task ClosingPullRequestsAsync(int issue, params ClosingPullRequest[] pullRequests) =>
        File.WriteAllTextAsync(
            StatePath($"closing-{issue}.json"),
            Answer(new
            {
                nameWithOwner = Repository,
                issue = new
                {
                    closedByPullRequestsReferences = new
                    {
                        nodes = pullRequests.Select(pullRequest => new
                        {
                            number = pullRequest.Number,
                            state = pullRequest.State,
                            repository = new { nameWithOwner = pullRequest.Repository },
                        }),
                    },
                },
            }));

    private Task OpenMilestonesAsync(params Milestone[] milestones) =>
        File.WriteAllTextAsync(StatePath("milestones.json"), JsonSerializer.Serialize(milestones.Select(Node)));

    private static string Labeled(string label, string actor) =>
        JsonSerializer.Serialize(new { @event = "labeled", name = label, actor });

    private static string Milestoned(Milestone milestone, string actor) =>
        JsonSerializer.Serialize(new { @event = "milestoned", name = milestone.Title, actor });

    private Task EventsAsync(int number, params string[] events) =>
        File.WriteAllLinesAsync(StatePath($"events-{number}.txt"), events);

    private Task<ProcessResult> RemovePointAsync(int issue) => RunAsync("Remove-ErgonomyPoint.ps1", ["-Issue", $"{issue}"]);

    private Task<ProcessResult> SyncPullRequestAsync(int number) =>
        RunAsync("Sync-PullRequestTickets.ps1", ["-PullRequest", $"{number}"]);

    private Task<ProcessResult> RunAsync(string script, string[] arguments) =>
        Processes.PowerShellAsync(
            Path.Combine(RepositoryFiles.Root, ".github", "scripts", script), arguments, _gitHub, TimeSpan.FromMinutes(1),
            new Dictionary<string, string>
            {
                ["PATH"] = _gitHub + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["FAKE_GH_STATE"] = _gitHub,
                // No real wait between two attempts of a gh call in the tests.
                ["GITHUB_RETRY_SECONDS"] = "0",
            });
}
