using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

[Trait("Category", RepositoryFiles.Category)]
public sealed partial class WorkflowEventsTests
{
    [Fact]
    public void Workflows_NeverRunOnPullRequestTarget()
    {
        // GitHub blocks this event in public repositories: the run fails at startup, without a job or a check on the pull
        // request to tell it (choix-implementation/outillage/tenue-des-tickets.md).
        var workflows = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, ".github", "workflows"), "*.yml");

        Assert.NotEmpty(workflows);
        Assert.Empty(workflows.Where(file => PullRequestTarget().IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));
    }

    // Outside the comments, which may name the event.
    [GeneratedRegex(@"^[^#\r\n]*\bpull_request_target\b", RegexOptions.Multiline)]
    private static partial Regex PullRequestTarget();
}
