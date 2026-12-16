using Bdtheque.ValidationGuide;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>The path is the smallest set of states that shows every rule, the screens of the identity first.</summary>
public sealed class SelectionTests
{
    private static readonly CssRule[] Rules =
    [
        Rule("a"), Rule("b"), Rule("c"), Rule("d"), Rule("e:hover"), Rule("@media (prefers-reduced-motion: reduce)", "f"),
    ];

    private static readonly StateCatalog Catalog = new(
    [
        new ValidationState("home", "Accueil", "…", "/", Identity: true),
        new ValidationState("small", "Petit", "…", "/small"),
        new ValidationState("large", "Grand", "…", "/large"),
        new ValidationState("empty", "Vide", "…", "/", Environment: StateEnvironment.Empty),
    ], []);

    [Fact]
    public void Choose_TakesTheIdentityFirst_ThenWhatShowsTheMost_AndTheEmptyCollectionLast()
    {
        var path = Choose(
            Usage("home", ["a"]),
            Usage("small", ["b"]),
            Usage("large", ["b", "c"], forced: ["e:hover"]),
            Usage("empty", ["d"])).Path;

        Assert.Equal(["home", "large", "empty"], path.Steps.Select(step => step.State));
        Assert.Equal([1, 3, 1], path.Steps.Select(step => step.NewRules));
        Assert.Equal(["small"], path.Steps[1].AlsoCovers);
        Assert.Equal([Interactions.Hover], path.Steps[1].InteractionsOrNone);
        Assert.Equal(5, path.RuleCount);
        Assert.Empty(path.Uncovered);
    }

    [Fact]
    public void Choose_ReportsTheRulesNoStateShows_ButNotThoseTheValidationLeavesOut()
    {
        var path = Choose(Usage("home", ["a"]), Usage("small", []), Usage("large", []), Usage("empty", [])).Path;

        Assert.Equal(["b", "c", "d", "e:hover"], path.Uncovered.Select(key => key.Split(" :: ")[2]));
    }

    [Fact]
    public void Choose_GivesAStep_TheFilesOfTheRulesItShowsFirst_WithTheirMarkup()
    {
        var path = Choose(Usage("home", ["a"]), Usage("small", []), Usage("large", []), Usage("empty", [])).Path;

        Assert.Equal(["src/Bdtheque.Frontend/Components/Test.razor", "src/Bdtheque.Frontend/Components/Test.razor.css"], path.Steps[0].Files);
    }

    [Fact]
    public void Choose_RefusesMeasurements_ThatMissAState() =>
        Assert.Throws<InvalidOperationException>(() => Choose(Usage("home", ["a"])));

    private static Selected Choose(params StateUsage[] usages) =>
        Selection.Choose(Catalog, Rules, new Dictionary<string, IReadOnlyList<CssRule>>(), [new Measurements(StateEnvironment.Data, usages, [])]);

    private static StateUsage Usage(string state, string[] used, string[]? forced = null) =>
        new("magazine", 1440, state, [.. used.Select(Key)], [.. (forced ?? []).Select(Key)]);

    private static CssRule Rule(string selector) => Rule("", selector);

    private static CssRule Rule(string context, string selector) =>
        new($"src/Bdtheque.Frontend/Components/Test.razor.css :: {context} :: {selector}", "src/Bdtheque.Frontend/Components/Test.razor.css", selector, 0, 0);

    private static string Key(string selector) => Rules.Single(rule => rule.Selector == selector).Key;
}
