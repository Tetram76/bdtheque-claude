using System.Globalization;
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

        var group = From(criteria);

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
            // A comparison between two data (#751), a link the schema does not describe, a link to several records without its
            // quantifier, one to a single record with one, the record itself within a linked record, which its link designates,
            // a data the schema does not describe, a comparison its type does not allow.
            new SearchDataComparison("title", EqualTo, new SearchOperand("summary")),
            new SearchLink("nowhere"),
            new SearchLink("editions"),
            new SearchLink("series", null, new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("editions", new SearchCriterion("record", Is, [Guid.Empty.ToString()]), new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchCriterion("nowhere", Contains, ["x"]),
            new SearchCriterion("editionCount", Contains, ["2"]),
        ]);

        var condition = From(criteria).ToCondition();

        Assert.Equal(new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["pirate"])]), condition, ConditionComparer.Instance);
    }

    [Fact]
    public void ASingleCriterion_IsAGroupOfAllAtTheRoot_AndNoCriteriaAnEmptyOne()
    {
        var single = From(new SearchCriterion("title", IsSet));
        var none = From(null);

        Assert.Equal((GroupMode.All, 1), (single.Mode, single.Children.Count));
        Assert.Equal((GroupMode.All, 0), (none.Mode, none.Children.Count));
    }

    [Fact]
    public void TheNotOfASingleCondition_IsNoneOfIt()
    {
        var group = From(new SearchNot(new SearchCriterion("title", IsSet)));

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
        var group = From(new SearchCriterion("firstPublicationDate", LessThan, ["2016-04"]));

        Assert.Equal(SearchDatePrecision.Month, Assert.IsType<CriteriaRule>(Assert.Single(group.Children)).Precision);
    }

    // « Album (la fiche elle-même) », first, for the entity searched only: within a linked record, its link designates it
    // (visuel/recherche-avancee/recherche-avancee.md); the data every entity has, last.
    [Fact]
    public void TheRecordItself_IsTheFirstData_OfTheEntitySearchedOnly()
    {
        Assert.Equal(
            ["record", "title", "firstPublicationDate", "rating", "possession", "editionCount", "specialIssue", "createdAt"],
            CriteriaFields.Of(SearchSchemas.Albums, designates: true).Select(f => f.Key));
        Assert.DoesNotContain(CriteriaFields.Of(SearchSchemas.Albums, designates: false), field => field.Type == SearchDataType.Record);
    }

    // Designated by « est l'un de » or « n'est aucun de », written « est » or « n'est pas » for a single one.
    [Theory]
    [InlineData(IsOneOf, 2, IsOneOf)]
    [InlineData(IsOneOf, 1, Is)]
    [InlineData(IsNoneOf, 2, IsNoneOf)]
    [InlineData(IsNoneOf, 1, IsNot)]
    public void TheRecordItself_IsDesignated_AsOneOfOrNoneOfSomeRecords(SearchComparison comparison, int count, SearchComparison written)
    {
        string[] records = [.. Enumerable.Range(1, count).Select(n => new Guid(n, 0, 0, new byte[8]).ToString())];
        var criteria = new SearchCriterion("record", written, records);

        var rule = Assert.IsType<CriteriaRule>(Assert.Single(From(criteria).Children));

        Assert.Equal(comparison, rule.Comparison);
        Assert.Equal([IsOneOf, IsNoneOf], rule.Comparisons);
        Assert.Equal(new SearchGroup(SearchOperator.And, [criteria]), From(criteria).ToCondition(), ConditionComparer.Instance);
    }

    // What a condition on a linked record tests: its records designated, for a record chosen by its name; whether it is set, for a
    // link to a single record that may not be; and conditions on its data, in a block of « toutes », « au moins une » or « aucune ».
    [Theory]
    [InlineData("genres", new[] { LinkTest.IsOneOf, LinkTest.IsNoneOf, LinkTest.All, LinkTest.Any, LinkTest.None })]
    [InlineData("series", new[] { LinkTest.IsOneOf, LinkTest.IsNoneOf, LinkTest.IsSet, LinkTest.IsNotSet, LinkTest.All, LinkTest.Any, LinkTest.None })]
    [InlineData("editions", new[] { LinkTest.All, LinkTest.Any, LinkTest.None })]
    public void ALink_ItsTests_ThoseItsTargetAndCardinalityAllow(string key, LinkTest[] tests) =>
        Assert.Equal(tests, CriteriaLink.Tests(SearchSchemas.Albums.Links.Single(l => l.Key == key)));

    [Fact]
    public void ALinkToARecordAlwaysSet_IsNeverTestedForBeingSet() =>
        Assert.DoesNotContain(LinkTest.IsSet, CriteriaLink.Tests(SearchSchemas.Editions.Links.Single()));

    public static TheoryData<SearchCondition> Links =>
    [
        new SearchLink("genres", new SearchCriterion("record", IsOneOf, [Guid.Empty.ToString(), Guid.AllBitsSet.ToString()]), new SearchQuantifier(SearchQuantifierKind.Any)),
        new SearchLink("genres", new SearchCriterion("record", IsNot, [Guid.Empty.ToString()]), new SearchQuantifier(SearchQuantifierKind.All)),
        new SearchLink("series", new SearchCriterion("record", Is, [Guid.Empty.ToString()])),
        new SearchLink("series"),
        new SearchNot(new SearchLink("series")),
        new SearchLink("series", new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["brume"])])),
        new SearchLink(
            "editions",
            new SearchGroup(SearchOperator.And,
                [new SearchCriterion("publicationYear", LessThan, ["2000"]), new SearchLink("album", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", IsSet)]))]),
            new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["2"])),
        new SearchLink(
            "editions", new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("acquisitionPrice", IsSet)])),
            new SearchQuantifier(SearchQuantifierKind.Count, Between, ["1", "3"])),
        // A block without condition: whatever linked record.
        new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.None)),
    ];

    // The conditions, records of the contracts, are not serializable by xUnit: the rows are enumerated when the test runs, not at
    // its discovery.
    [Theory]
    [MemberData(nameof(Links), DisableDiscoveryEnumeration = true)]
    public void TheConditionsOnALinkedRecord_AreBuiltBackAsTheScreenBuildsThem(SearchCondition link)
    {
        var criteria = new SearchGroup(SearchOperator.And, [link]);

        Assert.Equal(criteria, From(criteria).ToCondition(), ConditionComparer.Instance);
        Assert.IsType<CriteriaLink>(Assert.Single(From(criteria).Children));
    }

    [Fact]
    public void ABlock_IsTheGroupOfItsTest_OnTheDataOfTheLinkedRecord()
    {
        var link = Assert.IsType<CriteriaLink>(Assert.Single(From(new SearchLink(
            "editions", new SearchGroup(SearchOperator.Or, [new SearchCriterion("publicationYear", LessThan, ["2000"])]),
            new SearchQuantifier(SearchQuantifierKind.All))).Children));

        Assert.Equal((LinkTest.Any, GroupMode.Any, (SearchQuantifierKind?)SearchQuantifierKind.All), (link.Test, link.Block.Mode, link.Quantifier));
        Assert.Equal("publicationYear", Assert.IsType<CriteriaRule>(Assert.Single(link.Block.Children)).Field.Key);
    }

    [Fact]
    public void ANewConditionOnALink_DesignatesItsRecords_OrStartsItsBlockWithAConditionToFill()
    {
        var genres = CriteriaLink.On(Link("genres"), SearchSchemas.Schema);
        var editions = CriteriaLink.On(Link("editions"), SearchSchemas.Schema);

        Assert.Equal((LinkTest.IsOneOf, (SearchQuantifierKind?)SearchQuantifierKind.Any), (genres.Test, genres.Quantifier));
        Assert.Equal(LinkTest.All, editions.Test);
        Assert.Equal("publicationYear", Assert.IsType<CriteriaRule>(Assert.Single(editions.Block.Children)).Field.Key);

        genres.ChangeTest(LinkTest.None);

        Assert.Equal(GroupMode.None, genres.Block.Mode);
        Assert.Equal("label", Assert.IsType<CriteriaRule>(Assert.Single(genres.Block.Children)).Field.Key);
    }

    // « un nombre » is compared as any number, « supérieur ou égal à » first, its values kept as far as the comparison takes them.
    [Fact]
    public void ANumberOfLinkedRecords_IsComparedAsANumber()
    {
        var editions = CriteriaLink.On(Link("editions"), SearchSchemas.Schema);
        editions.ChangeQuantifier(SearchQuantifierKind.Count);
        Assert.Equal(GreaterThanOrEqualTo, editions.CountComparison);

        editions.ChangeCountComparison(Between);
        editions.CountValues[0] = "2";
        editions.CountValues[1] = "x";

        Assert.Equal(
            ConditionComparer.Json(new SearchLink("x", null, new SearchQuantifier(SearchQuantifierKind.Count, Between, ["2", ""]))),
            ConditionComparer.Json(new SearchLink("x", null, Assert.IsType<SearchLink>(editions.ToCondition()).Quantifier)));
    }

    // The least number of each comparison: one less says « au moins un » or « aucun » (fonctionnel/recherche-avancee/liens-entre-entites.md).
    [Theory]
    [InlineData(EqualTo, 0, 1)]
    [InlineData(NotEqualTo, 0, 1)]
    [InlineData(LessThan, 0, 2)]
    [InlineData(LessThanOrEqualTo, 0, 1)]
    [InlineData(GreaterThan, 0, 1)]
    [InlineData(GreaterThanOrEqualTo, 0, 2)]
    [InlineData(Between, 0, 0)]
    [InlineData(Between, 1, 1)]
    [InlineData(NotBetween, 0, 0)]
    [InlineData(NotBetween, 1, 1)]
    public void ANumberOfLinkedRecords_AdmitsNoNumberSayingAQuantifier(SearchComparison comparison, int position, int minimum)
    {
        var editions = CriteriaLink.On(Link("editions"), SearchSchemas.Schema);
        editions.ChangeQuantifier(SearchQuantifierKind.Count);
        editions.ChangeCountComparison(comparison);

        Assert.Equal(minimum, editions.CountMinimum(position));
        editions.CountValues[position] = (minimum - 1).ToString(CultureInfo.InvariantCulture);
        Assert.True(editions.IsCountTooSmall(position));
        editions.CountValues[position] = minimum.ToString(CultureInfo.InvariantCulture);
        Assert.False(editions.IsCountTooSmall(position));
        editions.CountValues[position] = "";
        Assert.False(editions.IsCountTooSmall(position));
    }

    private static SearchLinkDescription Link(string key) => SearchSchemas.Albums.Links.Single(l => l.Key == key);

    private static CriteriaGroup From(SearchCondition? criteria) => CriteriaGroup.From(criteria, SearchSchemas.Schema, SearchSchemas.Albums.Entity);

    private static CriteriaRule Rule(SearchFieldDescription field, SearchComparison comparison, params string[] values)
    {
        var rule = CriteriaRule.On(field);
        rule.ChangeComparison(comparison);
        rule.Values.Clear();
        rule.Values.AddRange(values);
        return rule;
    }
}
