using Bdtheque.Api.Search;
using Bdtheque.Contracts.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Tests;

/// <summary>
/// The variable conditions designated by their pointers (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md):
/// each condition that takes a value is designated, left without values; a pointer that designates no such condition is a
/// technical error of the pointers sent.
/// </summary>
public sealed class VariableConditionsTests
{
    // An album whose title contains a text, with an edition, and at least two editions.
    private static readonly SearchGroup Criteria = new(SearchOperator.And,
    [
        new SearchCriterion("title", Contains, ["Tintin"]),
        new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Any)),
        new SearchLink("editions", new SearchCriterion("isbn", IsSet, null), new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["2"])),
    ]);

    [Fact]
    public void WithoutValues_LeavesTheDesignatedConditionsWithoutValues_AndGivesThemBack()
    {
        var (criteria, variables) = VariableConditions.WithoutValues(Criteria, ["/conditions/0", "/conditions/2/quantifier"]);

        var conditions = ((SearchGroup)criteria).Conditions;
        var title = Assert.IsType<SearchCriterion>(conditions[0]);
        var count = Assert.IsType<SearchLink>(conditions[2]).Quantifier!;
        Assert.Null(title.Values);
        Assert.Null(count.Values);
        Assert.Equal(["/conditions/0", "/conditions/2/quantifier"], VariableConditions.PointersOf(criteria, variables));
    }

    [Theory]
    [InlineData("/conditions/0", "/conditions/0")]
    [InlineData("", "The criteria designates no condition taking a value.")]
    [InlineData("/conditions/1", "/conditions/1 designates no condition taking a value.")]
    [InlineData("/conditions/2/condition", "The criterion at /conditions/2/condition takes no value.")]
    [InlineData("/conditions/1/quantifier", "The link at /conditions/1/quantifier counts no records")]
    [InlineData("/conditions/3", "Nothing of the criteria at /conditions/3 takes a value.")]
    public void APointerDesignatingNoConditionTakingAValue_IsATechnicalErrorOfThePointers(string pointer, string message)
    {
        // The first case designates a condition twice.
        string[] pointers = pointer == "/conditions/0" ? [pointer, pointer] : [pointer];

        var error = Assert.Throws<ArgumentException>(() => VariableConditions.WithoutValues(Criteria, pointers));

        Assert.Equal("pointers", error.ParamName);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePointerRefused_IsTheFirstInTheOrderOfTheCriteria()
    {
        var error = Assert.Throws<ArgumentException>(() => VariableConditions.Of(Criteria, ["/conditions/2/condition", "/conditions/1"]));

        Assert.StartsWith("/conditions/1 designates no condition", error.Message, StringComparison.Ordinal);
    }
}
