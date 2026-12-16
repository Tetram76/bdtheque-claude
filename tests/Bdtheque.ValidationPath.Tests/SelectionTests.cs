using Bdtheque.ValidationGuide;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>
/// The path shows what a theme changes: every contract of the base theme the screens read, in the fewest states, the screens of
/// the identity first; then, for each theme, what its own sheet draws and those states do not show.
/// </summary>
public sealed class SelectionTests
{
    private const string Component = "src/Bdtheque.Frontend/Components/Test.razor.css";
    private const string Magazine = "src/Bdtheque.Frontend/wwwroot/themes/magazine.css";

    private static readonly CssRule[] Shared =
    [
        Rule(Component, "a", "--ink"), Rule(Component, "b", "--paper"), Rule(Component, "c", "--paper", "--accent"),
        Rule(Component, "d", "--rule"), Rule(Component, "e:hover", "--hover"), Rule(Component, "g", "--local"),
        Rule(Component, "f", ["--motion"], "@media (prefers-reduced-motion: reduce)"),
    ];

    private static readonly IReadOnlySet<string> Contracts = new HashSet<string> { "--ink", "--paper", "--accent", "--rule", "--hover", "--motion" };

    // The contracts the rules of the identity alone leave unshown, in their order.
    private static readonly string[] Unshown = ["--accent", "--hover", "--paper", "--rule"];

    private static readonly CssRule[] MagazineRules = [Rule(Magazine, "[data-theme=\"magazine\"] .mast"), Rule(Magazine, "[data-theme=\"magazine\"] .spot")];

    private static readonly StateCatalog Catalog = new(
    [
        new ValidationState("home", "Accueil", "…", "/", Identity: true),
        new ValidationState("small", "Petit", "…", "/small"),
        new ValidationState("large", "Grand", "…", "/large"),
        new ValidationState("spot", "Une", "…", "/spot"),
        new ValidationState("empty", "Vide", "…", "/", Environment: StateEnvironment.Empty),
    ], []);

    [Fact]
    public void Choose_TakesTheIdentityFirst_ThenWhatShowsTheMostContracts_AndTheEmptyCollectionLast()
    {
        var path = Choose(
            Usage("home", ["a"]),
            Usage("small", ["b"]),
            Usage("large", ["b", "c"], forced: ["e:hover"]),
            Usage("spot", []),
            Usage("empty", ["d"]));

        Assert.Equal(["home", "large", "empty"], path.Steps.Select(step => step.State));
        Assert.Equal([1, 3, 1], path.Steps.Select(step => step.New));
        Assert.Equal(["small"], path.Steps[1].AlsoCovers);
        Assert.Equal([Interactions.Hover], path.Steps[1].InteractionsOrNone);
        Assert.Equal(5, path.ContractCount);
        Assert.Empty(path.Uncovered);
    }

    [Fact]
    public void Choose_CoversTheContractsOfTheBaseTheme_NotTheOtherCustomPropertiesNorTheRulesLeftOut()
    {
        var path = Choose(Usage("home", ["a", "g"]), Usage("small", []), Usage("large", []), Usage("spot", []), Usage("empty", []));

        Assert.Equal(Unshown.Select(name => Selection.ContractPrefix + name), path.Uncovered);
    }

    [Fact]
    public void Choose_GivesATheme_TheStatesThatShowWhatItsSheetDraws_AndThePathDoesNot()
    {
        var path = Choose(
            Usage("home", ["a", "b", "c", "d", "[data-theme=\"magazine\"] .mast"], forced: ["e:hover"]),
            Usage("small", []),
            Usage("large", []),
            Usage("spot", ["[data-theme=\"magazine\"] .spot"]),
            Usage("empty", []));

        Assert.Equal(["home"], path.Steps.Select(step => step.State));
        Assert.Equal(["spot"], path.StepsOf("magazine").Select(step => step.State));
        Assert.Equal([1], path.StepsOf("magazine").Select(step => step.New));
        Assert.Equal([Magazine], path.StepsOf("magazine")[0].Files);
        Assert.Empty(path.UncoveredOf("magazine"));
    }

    [Fact]
    public void Choose_GivesAStep_TheFilesOfTheRulesOfWhatItShowsFirst_WithTheirMarkup()
    {
        var path = Choose(Usage("home", ["a"]), Usage("small", []), Usage("large", []), Usage("spot", []), Usage("empty", []));

        Assert.Equal(["src/Bdtheque.Frontend/Components/Test.razor", Component], path.Steps[0].Files);
    }

    [Fact]
    public void Choose_RefusesMeasurements_ThatMissAState() =>
        Assert.Throws<InvalidOperationException>(() => Choose(Usage("home", ["a"])));

    [Fact]
    public void Fingerprint_ChangesWithTheContractsARuleReads_NotWithItsOtherDeclarations()
    {
        var themes = new Dictionary<string, IReadOnlyList<CssRule>>();
        var before = Selection.Fingerprint(Shared, Contracts, themes, Catalog);
        var reading = Shared.Select(rule => rule.Selector == "a" ? rule with { Contracts = ["--paper"] } : rule).ToList();
        var moved = Shared.Select(rule => rule.Selector == "a" ? rule with { Start = 42, End = 84 } : rule).ToList();

        Assert.NotEqual(before, Selection.Fingerprint(reading, Contracts, themes, Catalog));
        Assert.Equal(before, Selection.Fingerprint(moved, Contracts, themes, Catalog));
    }

    private static ThemePath Choose(params StateUsage[] usages) =>
        Selection.Choose(Shared, Contracts, new Dictionary<string, IReadOnlyList<CssRule>> { ["magazine"] = MagazineRules }, Catalog,
            [new Measurements(StateEnvironment.Data, usages, [])]);

    private static StateUsage Usage(string state, string[] used, string[]? forced = null) =>
        new("magazine", 1440, state, [.. used.Select(Key)], [.. (forced ?? []).Select(Key)]);

    private static CssRule Rule(string file, string selector, params string[] contracts) => Rule(file, selector, contracts, "");

    private static CssRule Rule(string file, string selector, string[] contracts, string context) =>
        new($"{file} :: {context} :: {selector}", file, selector, 0, 0, contracts);

    private static string Key(string selector) => Shared.Concat(MagazineRules).Single(rule => rule.Selector == selector).Key;
}
