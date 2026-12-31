namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The page of a functional validation presents each point as it is in the launched commit
/// (gestion-projet/revue-tickets/validation-fonctionnelle.md): what a later commit adds or corrects changes nothing of it.
/// The rule is the marked part of the script of the page, run as it is written there.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed class ValidationPageTests
{
    private const string RuleStart = "// ---- What a commit gives to judge";
    private const string RuleEnd = "// ---- End of the rule";

    [NodeFact]
    public async Task PointAddedByACommit_IsPresentedFromThisCommitOn()
    {
        Assert.Equal("false true true", await OnEachCommitAsync("pointOn({ since: 'bbb' }, commit, commits) !== null"));
        // A commit that is not listed yet cannot be the launched one.
        Assert.Equal("false false false", await OnEachCommitAsync("pointOn({ since: 'ddd' }, commit, commits) !== null"));
    }

    [NodeFact]
    public async Task PointChangedByACommit_IsDescribedAsTheLaunchedCommitMakesIt() =>
        Assert.Equal("first second third", await OnEachCommitAsync(
            "pointOn({ expected: 'first', changes: [{ since: 'bbb', expected: 'second' }, { since: 'ccc', expected: 'third' }] }, commit, commits).expected"));

    [NodeFact]
    public async Task ProblemCorrectedByALaterCommit_KeepsItsStateOnTheEarlierOnes() =>
        Assert.Equal("ko fixed fixed", await OnEachCommitAsync("stateOn({ states: { aaa: 'ko', bbb: 'fixed' } }, commit, commits)"));

    [NodeFact]
    public async Task ValidationOnACommit_HoldsOnTheNextOnes_UntilACorrection_AndNeverOnTheEarlierOnes()
    {
        Assert.Equal("ok ok fixed", await OnEachCommitAsync("stateOn({ states: { aaa: 'ok', ccc: 'fixed' } }, commit, commits)"));
        Assert.Equal("todo ok ok", await OnEachCommitAsync("stateOn({ states: { bbb: 'ok' } }, commit, commits)"));
    }

    [NodeFact]
    public async Task PointNeverJudged_IsToSee() =>
        Assert.Equal("todo todo todo", await OnEachCommitAsync("stateOn(undefined, commit, commits)"));

    // The value of the expression with each of the listed commits launched in turn, oldest first.
    private static async Task<string> OnEachCommitAsync(string expression)
    {
        var page = RepositoryFiles.Read(".claude/skills/validation-fonctionnelle/validation-page.html");
        var start = page.IndexOf(RuleStart, StringComparison.Ordinal);
        var end = page.IndexOf(RuleEnd, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "The page no longer marks its rule.");

        var script = $$"""
            {{page[start..end]}}
            const commits = ['aaa', 'bbb', 'ccc'];
            console.log(commits.map(commit => {{expression}}).join(' '));
            """;
        var run = await Processes.RunAsync("node", ["--eval", script], RepositoryFiles.Root, TimeSpan.FromSeconds(30));

        Assert.True(run.Succeeded, run.Output);
        return run.Output.Trim();
    }
}
