using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The criteria the screen of the advanced search builds (fonctionnel/recherche-avancee/combinaison-des-criteres.md): groups of
/// « toutes », « au moins une » or « aucune » of their conditions, each a criterion on a data, written as the contract writes them.
/// </summary>
public sealed class CriteriaDraftTests
{
    // The two bounds of « est compris entre », kept as far as the comparison chosen after it takes values.
    private static readonly string[] Bounds = ["1", "3"];

    [Theory]
    [InlineData(GroupMode.All, "And", false)]
    [InlineData(GroupMode.Any, "Or", false)]
    [InlineData(GroupMode.None, "Or", true)]
    public void AGroup_IsTheCombinationOfItsMode_NoneBeingTheNotOfItsOr(GroupMode mode, string combination, bool negated)
    {
        var group = new CriteriaGroup { Mode = mode };
        group.Children.Add(Rule(SearchSchemas.Title, Contains, "pirate"));

        var condition = group.ToCondition();

        var inner = negated ? Assert.IsType<SearchNot>(condition).Condition : condition;
        var or = Assert.IsType<SearchGroup>(inner);
        Assert.Equal(Enum.Parse<SearchOperator>(combination), or.Operator);
        Assert.Equal(new SearchCriterion("title", Contains, ["pirate"]), Assert.Single(or.Conditions), ConditionComparer.Instance);
    }

    [Fact]
    public void TheCriteriaOfAnAddress_AreBuiltBackAsTheScreenBuildsThem()
    {
        SearchCondition criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("firstPublicationDate", Between, ["2010", "2020"]),
            new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["pirate"], MatchCaseAndAccents: true)])),
            new SearchCriterion("rating", IsOneOf, ["VeryGood", "Excellent"]),
        ]);

        var group = CriteriaGroup.From(criteria, SearchSchemas.Albums);

        Assert.Equal(criteria, group.ToCondition(), ConditionComparer.Instance);
        var none = Assert.IsType<CriteriaGroup>(group.Children[1]);
        Assert.Equal(GroupMode.None, none.Mode);
        Assert.True(Assert.IsType<CriteriaRule>(Assert.Single(none.Children)).MatchCaseAndAccents);
    }

    [Fact]
    public void WhatTheScreenDoesNotBuild_IsLeftOut_SoThatTheCriteriaPresentedAreThoseSearched()
    {
        SearchCondition criteria = new SearchGroup(SearchOperator.Or,
        [
            new SearchCriterion("title", Contains, ["pirate"]),
            // A link (#750), a comparison between two data (#751), the record itself, a data the schema does not describe, a
            // comparison its type does not allow.
            new SearchLink("series"),
            new SearchDataComparison("title", EqualTo, new SearchOperand("summary")),
            new SearchCriterion("record", Is, [Guid.Empty.ToString()]),
            new SearchCriterion("nowhere", Contains, ["x"]),
            new SearchCriterion("editionCount", Contains, ["2"]),
        ]);

        var condition = CriteriaGroup.From(criteria, SearchSchemas.Albums).ToCondition();

        Assert.Equal(new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["pirate"])]), condition, ConditionComparer.Instance);
    }

    [Fact]
    public void ASingleCriterion_IsAGroupOfAllAtTheRoot_AndNoCriteriaAnEmptyOne()
    {
        var single = CriteriaGroup.From(new SearchCriterion("title", IsSet), SearchSchemas.Albums);
        var none = CriteriaGroup.From(null, SearchSchemas.Albums);

        Assert.Equal((GroupMode.All, 1), (single.Mode, single.Children.Count));
        Assert.Equal((GroupMode.All, 0), (none.Mode, none.Children.Count));
    }

    [Fact]
    public void TheNotOfASingleCondition_IsNoneOfIt()
    {
        var group = CriteriaGroup.From(new SearchNot(new SearchCriterion("title", IsSet)), SearchSchemas.Albums);

        Assert.Equal(GroupMode.None, group.Mode);
        Assert.Equal(new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", IsSet)])), group.ToCondition(), ConditionComparer.Instance);
    }

    [Theory]
    [InlineData(IsSet, 0)]
    [InlineData(Contains, 1)]
    [InlineData(Between, 2)]
    [InlineData(NotBetween, 2)]
    public void AComparison_TakesItsValues_KeptAsFarAsItTakesThem(SearchComparison comparison, int count)
    {
        var rule = Rule(SearchSchemas.EditionCount, Between, "1", "3");

        rule.ChangeComparison(comparison);

        Assert.Equal(Bounds.Take(count), rule.Values);
    }

    [Fact]
    public void SeveralMembers_StartWithThoseChosenOnly()
    {
        var rule = CriteriaRule.On(SearchSchemas.Rating);

        rule.ChangeComparison(IsOneOf);

        Assert.Empty(rule.Values);
    }

    [Fact]
    public void AnotherData_StartsAgain_WithItsFirstComparison()
    {
        var rule = Rule(SearchSchemas.Title, Contains, "pirate");
        rule.MatchCaseAndAccents = true;

        rule.ChangeField(SearchSchemas.Rating);

        Assert.Equal((Is, false), (rule.Comparison, rule.MatchCaseAndAccents));
        Assert.Equal([""], rule.Values);
    }

    [Fact]
    public void MatchingCaseAndAccents_IsSentForATextOnly()
    {
        var rule = Rule(SearchSchemas.EditionCount, EqualTo, "2");
        rule.MatchCaseAndAccents = true;

        Assert.False(Assert.IsType<SearchCriterion>(rule.ToCondition()).MatchCaseAndAccents);
    }

    [Theory]
    [InlineData("2", "2")]
    [InlineData(" -3 ", "-3")]
    [InlineData("1.5", "")]
    [InlineData("", "")]
    public void ANumber_IsSentAsAWholeNumber_OrEmpty(string entered, string sent)
    {
        var rule = Rule(SearchSchemas.EditionCount, EqualTo, entered);

        Assert.Equal([sent], Assert.IsType<SearchCriterion>(rule.ToCondition()).Values);
    }

    [Theory]
    [InlineData(SearchDatePrecision.Year, "987", "0987")]
    [InlineData(SearchDatePrecision.Year, "20", "0020")]
    [InlineData(SearchDatePrecision.Year, "", "")]
    [InlineData(SearchDatePrecision.Month, "2016-04", "2016-04")]
    [InlineData(SearchDatePrecision.Month, "-04", "")]
    [InlineData(SearchDatePrecision.Month, "2016-", "")]
    [InlineData(SearchDatePrecision.Day, "2016-04-31", "")]
    [InlineData(SearchDatePrecision.Day, "2016-04-30", "2016-04-30")]
    public void ADate_IsSentWhole_AtItsPrecision_OrEmpty(SearchDatePrecision precision, string entered, string sent) =>
        Assert.Equal(sent, DateValue.Written(entered, precision));

    [Theory]
    [InlineData("2016-04", SearchDatePrecision.Year, "2016")]
    [InlineData("2016", SearchDatePrecision.Month, "2016-01")]
    [InlineData("2016", SearchDatePrecision.Day, "2016-01-01")]
    [InlineData("2016-04-12", SearchDatePrecision.Month, "2016-04")]
    [InlineData("", SearchDatePrecision.Month, "-")]
    [InlineData("-04", SearchDatePrecision.Day, "")]
    public void AnotherPrecision_CutsOrCompletesTheDate(string value, SearchDatePrecision precision, string expected) =>
        Assert.Equal(expected, DateValue.ToPrecision(value, precision));

    [Fact]
    public void TheCriteriaOfADate_AreBuiltBackAtThePrecisionOfTheirValues()
    {
        var group = CriteriaGroup.From(new SearchCriterion("firstPublicationDate", LessThan, ["2016-04"]), SearchSchemas.Albums);

        Assert.Equal(SearchDatePrecision.Month, Assert.IsType<CriteriaRule>(Assert.Single(group.Children)).Precision);
    }

    [Fact]
    public void TheRecordItself_IsNoDataOfTheCriteria()
    {
        Assert.DoesNotContain(CriteriaFields.Of(SearchSchemas.Albums), field => field.Type == SearchDataType.Record);
    }

    private static CriteriaRule Rule(SearchFieldDescription field, SearchComparison comparison, params string[] values)
    {
        var rule = CriteriaRule.On(field);
        rule.ChangeComparison(comparison);
        rule.Values.Clear();
        rule.Values.AddRange(values);
        return rule;
    }
}
