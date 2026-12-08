using System.Globalization;
using Bdtheque.Contracts.Enums;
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
            // A comparison to a data the schema does not describe, a link the schema does not describe, a link to several records without its
            // quantifier, one to a single record with one, the record itself within a linked record, which its link designates,
            // a data the schema does not describe, a comparison its type does not allow.
            new SearchDataComparison("title", EqualTo, new SearchOperand("summary")),
            new SearchLink("nowhere"),
            new SearchLink("editions"),
            new SearchLink("series", null, new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("editions", new SearchCriterion("record", Is, [Guid.Empty.ToString()]), new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchCriterion("nowhere", Contains, ["x"]),
            new SearchCriterion("volumeNumber", Contains, ["2"]),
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
        var rule = Rule(SearchSchemas.VolumeNumber, Between, "1", "3");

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
        var rule = Rule(SearchSchemas.VolumeNumber, EqualTo, "2");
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
        var rule = Rule(SearchSchemas.VolumeNumber, EqualTo, entered);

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
            ["record", "title", "firstPublicationDate", "rating", "possession", "volumeNumber", "specialIssue", "createdAt"],
            CriteriaFields.Of(SearchSchemas.Albums, designates: true).Select(f => f.Key));
        Assert.DoesNotContain(CriteriaFields.Of(SearchSchemas.Albums, designates: false), field => field.Type == SearchDataType.Record);
    }

    // The search of the editions retains those in the collection only (fonctionnel/recherche-avancee/entites-recherchees.md): their
    // possession, and the purchase intent that would target one, say nothing there, which the screen does not offer, one choice doing
    // nothing (visuel/charte-graphique/convivialite-et-efficacite.md); within the editions of an album, both remain.
    [Fact]
    public void TheEditionsSearched_AreOffered_NeitherTheirPossessionNorTheirPurchaseIntent()
    {
        var possession = SearchSchemas.Possession with { Enumeration = nameof(EditionCollectionState), Members = Enum.GetNames<EditionCollectionState>() };
        var editions = SearchSchemas.Editions with
        {
            Fields = [.. SearchSchemas.Editions.Fields, possession],
            Links = [.. SearchSchemas.Editions.Links, new("purchaseIntent", EntityKind.PurchaseIntent, false, IsOptional: true)],
        };
        var schema = new SearchSchema([SearchSchemas.Albums, editions]);

        var searched = CriteriaFields.Searched(schema, EntityKind.Edition);

        Assert.DoesNotContain(searched.Fields, f => f.Key == "possession");
        Assert.DoesNotContain(searched.Links, l => l.Key == "purchaseIntent");
        Assert.Equal(SearchSchemas.Albums, CriteriaFields.Searched(schema, EntityKind.Album));
        SearchCondition criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("possession", Is, [nameof(EditionCollectionState.PurchaseIntent)]),
            new SearchLink("purchaseIntent"),
            new SearchCriterion("publicationYear", LessThan, ["2000"]),
        ]);
        Assert.Equal(
            new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", LessThan, ["2000"])]),
            CriteriaGroup.From(criteria, schema, EntityKind.Edition).ToCondition(), ConditionComparer.Instance);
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

    // What a condition on a link to a single record tests: its record designated, for a record chosen by its name; whether it is
    // set, for a link that may not be; and conditions on its data, in a block of « toutes », « au moins une » or « aucune ».
    [Fact]
    public void ALinkToASingleRecord_ItsTests_ThoseItsTargetAndCardinalityAllow()
    {
        Assert.Equal(
            [LinkTest.IsOneOf, LinkTest.IsNoneOf, LinkTest.IsSet, LinkTest.IsNotSet, LinkTest.All, LinkTest.Any, LinkTest.None],
            CriteriaLink.Tests(Link("series")));
        Assert.Equal([LinkTest.IsOneOf, LinkTest.IsNoneOf, LinkTest.All, LinkTest.Any, LinkTest.None], CriteriaLink.Tests(SearchSchemas.Editions.Links.Single()));
    }

    private static readonly SearchCondition Recent = new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", LessThan, ["2000"])]);

    public static TheoryData<SearchCondition> Links =>
    [
        new SearchLink("series", new SearchCriterion("record", Is, [Guid.Empty.ToString()])),
        new SearchLink("series"),
        new SearchNot(new SearchLink("series")),
        new SearchLink("series", new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["brume"])])),
        // To several records: at least one, the records themselves designated in the conditions.
        new SearchLink("genres", new SearchGroup(SearchOperator.And, [new SearchCriterion("record", IsOneOf, [Guid.Empty.ToString(), Guid.AllBitsSet.ToString()])]), Any),
        new SearchLink("editions", null, Any),
        new SearchLink("genres", new SearchGroup(SearchOperator.And, [new SearchCriterion("record", Is, [Guid.Empty.ToString()])]), Count(EqualTo, "1")),
        new SearchLink(
            "editions",
            new SearchGroup(SearchOperator.And,
                [new SearchCriterion("publicationYear", LessThan, ["2000"]), new SearchLink("album", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", IsSet)]))]),
            Count(GreaterThanOrEqualTo, "2")),
        new SearchLink("editions", new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("acquisitionPrice", IsSet)])), Count(Between, "1", "3")),
        // Several numbers: any of them, the same conditions.
        new SearchGroup(SearchOperator.Or, [new SearchLink("editions", Recent, Count(EqualTo, "2")), new SearchLink("editions", Recent, Count(EqualTo, "4"))]),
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
    public void TheNumbersOfALink_AreASingleCondition_OnlyForTheSameLinkAndTheSameConditions()
    {
        var other = new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", LessThan, ["1990"])]);
        // A block of the screen, in the group of the root: the root itself is always read as the group written there.
        var link = Assert.IsType<CriteriaLink>(Assert.Single(From(new SearchGroup(SearchOperator.And, [new SearchGroup(
            SearchOperator.Or, [new SearchLink("editions", Recent, Count(EqualTo, "2")), new SearchLink("editions", Recent, Count(Between, "4", "6"))])])).Children));

        Assert.Equal([(EqualTo, "2"), (Between, "4")], link.Counts.Select(c => (c.Comparison, c.Values[0])));
        var apart = From(new SearchGroup(
            SearchOperator.Or, [new SearchLink("editions", Recent, Count(EqualTo, "2")), new SearchLink("editions", other, Count(EqualTo, "4"))]));
        Assert.Equal(GroupMode.Any, apart.Mode);
        Assert.All(apart.Children, child => Assert.Single(Assert.IsType<CriteriaLink>(child).Counts));
    }

    [Fact]
    public void ABlock_IsTheGroupOfItsTest_OnTheDataOfTheLinkedRecord()
    {
        var link = Assert.IsType<CriteriaLink>(Assert.Single(From(
            new SearchLink("series", new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["brume"])]))).Children));

        Assert.Equal((LinkTest.Any, GroupMode.Any), (link.Test, link.Block.Mode));
        Assert.Equal("title", Assert.IsType<CriteriaRule>(Assert.Single(link.Block.Children)).Field.Key);
    }

    [Fact]
    public void ANewConditionOnALinkToASingleRecord_DesignatesIt_OrStartsItsBlockWithAConditionToFill()
    {
        var series = CriteriaLink.On(Link("series"), SearchSchemas.Schema);

        Assert.Equal(LinkTest.IsOneOf, series.Test);

        series.ChangeTest(LinkTest.None);

        Assert.Equal(GroupMode.None, series.Block.Mode);
        Assert.Equal("title", Assert.IsType<CriteriaRule>(Assert.Single(series.Block.Children)).Field.Key);
    }

    // Nothing added that the user did not choose (decision of the user, #750): neither number nor condition, at least one record.
    [Fact]
    public void ANewConditionOnALinkToSeveralRecords_HasNeitherNumberNorCondition()
    {
        var editions = CriteriaLink.On(Link("editions"), SearchSchemas.Schema);

        Assert.Equal((0, null), (editions.Counts.Count, editions.Conditions));
        Assert.Equal(new SearchLink("editions", null, Any), editions.ToCondition(), ConditionComparer.Instance);

        editions.AddConditions();

        Assert.Equal("publicationYear", Assert.IsType<CriteriaRule>(Assert.Single(editions.Conditions!.Children)).Field.Key);
    }

    // A number is compared as any number, « égal à » first, its values kept as far as the comparison takes them; several are
    // joined by OR, each with the conditions.
    [Fact]
    public void TheNumbersOfLinkedRecords_AreComparedAsNumbers_AnyOfThemDoing()
    {
        var editions = CriteriaLink.On(Link("editions"), SearchSchemas.Schema);
        editions.AddCount();
        Assert.Equal(EqualTo, editions.Counts[0].Comparison);
        editions.Counts[0].Values[0] = "2";
        editions.AddCount();
        editions.Counts[1].ChangeComparison(Between);
        editions.Counts[1].Values[0] = "4";
        editions.Counts[1].Values[1] = "x";

        Assert.Equal(
            new SearchGroup(SearchOperator.Or, [new SearchLink("editions", null, Count(EqualTo, "2")), new SearchLink("editions", null, Count(Between, "4", ""))]),
            editions.ToCondition(), ConditionComparer.Instance);
    }

    // The least number of each comparison: one less says « au moins un », which the link without a number says, or « aucun »,
    // which its NOT says (fonctionnel/recherche-avancee/liens-entre-entites.md, decision of the user, #752).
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
    public void ANumberOfLinkedRecords_AdmitsNoNumberSayingAtLeastOneOrNone(SearchComparison comparison, int position, int minimum)
    {
        var count = new LinkCount();
        count.ChangeComparison(comparison);

        Assert.Equal(minimum, count.Minimum(position));
        count.Values[position] = (minimum - 1).ToString(CultureInfo.InvariantCulture);
        Assert.True(count.IsTooSmall(position));
        count.Values[position] = minimum.ToString(CultureInfo.InvariantCulture);
        Assert.False(count.IsTooSmall(position));
        count.Values[position] = "";
        Assert.False(count.IsTooSmall(position));
    }

    private static SearchQuantifier Any => new(SearchQuantifierKind.Any);

    private static SearchQuantifier Count(SearchComparison comparison, params string[] values) => new(SearchQuantifierKind.Count, comparison, values);

    private static SearchLinkDescription Link(string key) => SearchSchemas.Albums.Links.Single(l => l.Key == key);

    // A comparison between two data (visuel/recherche-avancee/recherche-avancee.md, #751): to a data of the record, or of a
    // record reached through links to a single one; dates at a precision both are known to, texts respecting case and accents.
    public static TheoryData<EntityKind, SearchCondition> DataComparisons => new()
    {
        { EntityKind.Edition, new SearchDataComparison("publicationYear", GreaterThan, new SearchOperand("firstPublicationDate", ["album"]), DatePrecision: SearchDatePrecision.Year) },
        { EntityKind.Album, new SearchDataComparison("firstPublicationDate", LessThan, new SearchOperand("createdAt"), DatePrecision: SearchDatePrecision.Month) },
        { EntityKind.Album, new SearchDataComparison("firstPublicationDate", GreaterThan, new SearchOperand("createdAt", ["series"]), DatePrecision: SearchDatePrecision.Year) },
        { EntityKind.Album, new SearchDataComparison("title", StartsWith, new SearchOperand("title", ["series"]), MatchCaseAndAccents: true) },
        { EntityKind.Edition, new SearchDataComparison("publicationYear", EqualTo, new SearchOperand("createdAt", ["album"]), DatePrecision: SearchDatePrecision.Year) },
    };

    [Theory]
    [MemberData(nameof(DataComparisons), DisableDiscoveryEnumeration = true)]
    public void AComparisonBetweenTwoData_IsBuiltBackAsTheScreenBuildsIt(EntityKind entity, SearchCondition comparison)
    {
        var criteria = new SearchGroup(SearchOperator.And, [comparison]);

        var group = CriteriaGroup.From(criteria, SearchSchemas.Schema, entity);

        Assert.Equal(criteria, group.ToCondition(), ConditionComparer.Instance);
        Assert.NotNull(Assert.IsType<CriteriaRule>(Assert.Single(group.Children)).Other);
    }

    // What the screen does not offer to compare: the data to itself, a data of another type or of another enumeration, through a
    // link to several records, by a comparison of several values, the record itself, a date without its precision or at one finer
    // than both dates are known to, case and accents of a date, a data or a link the schema does not describe.
    public static TheoryData<SearchCondition> DataComparisonsNotBuilt =>
    [
        new SearchDataComparison("title", EqualTo, new SearchOperand("title")),
        new SearchDataComparison("title", EqualTo, new SearchOperand("volumeNumber")),
        new SearchDataComparison("rating", Is, new SearchOperand("possession")),
        new SearchDataComparison("volumeNumber", EqualTo, new SearchOperand("publicationYear", ["editions"])),
        new SearchDataComparison("firstPublicationDate", Between, new SearchOperand("createdAt"), DatePrecision: SearchDatePrecision.Year),
        new SearchDataComparison("record", Is, new SearchOperand("record", ["series"])),
        new SearchDataComparison("firstPublicationDate", EqualTo, new SearchOperand("createdAt")),
        new SearchDataComparison("firstPublicationDate", EqualTo, new SearchOperand("createdAt"), DatePrecision: SearchDatePrecision.Day),
        new SearchDataComparison("firstPublicationDate", EqualTo, new SearchOperand("createdAt"), true, SearchDatePrecision.Year),
        new SearchDataComparison("title", EqualTo, new SearchOperand("summary")),
        new SearchDataComparison("title", EqualTo, new SearchOperand("title", ["nowhere"])),
    ];

    [Theory]
    [MemberData(nameof(DataComparisonsNotBuilt), DisableDiscoveryEnumeration = true)]
    public void AComparisonBetweenTwoData_TheScreenDoesNotOffer_IsLeftOut(SearchCondition comparison)
    {
        var group = From(new SearchGroup(SearchOperator.And, [comparison]));

        Assert.Empty(group.Children);
    }

    [Fact]
    public void TheDataOffered_AreThoseOfTheSameType_NeitherTheDataItselfNorTheRecord_ThenTheLinksToASingleRecordLeadingToSome()
    {
        var date = CriteriaOperand.For(SearchSchemas.FirstPublication, SearchSchemas.Schema, SearchSchemas.Albums)!;
        var text = CriteriaOperand.For(SearchSchemas.Title, SearchSchemas.Schema, SearchSchemas.Albums)!;

        // Any date to any date, the data compared excepted; the series, which carries a date, offered; the editions, several, not.
        Assert.Equal(["createdAt"], date.FieldsAt(0).Select(f => f.Key));
        Assert.Equal(["series"], date.LinksAt(0).Select(l => l.Key));
        Assert.Equal(["title"], text.FieldsAt(1).Select(f => f.Key));
        // An enumeration to one of the same enumeration only, the album having none; an amount to none.
        Assert.Null(CriteriaOperand.For(SearchSchemas.Rating, SearchSchemas.Schema, SearchSchemas.Albums));
        Assert.Null(CriteriaOperand.For(SearchSchemas.Possession, SearchSchemas.Schema, SearchSchemas.Albums));
        Assert.Null(CriteriaOperand.For(SearchSchemas.AcquisitionPrice, SearchSchemas.Schema, SearchSchemas.Editions));
    }

    [Fact]
    public void ADataReachedOnlyThroughALink_IsOfferedFirst_ItsLinkChosen()
    {
        var operand = CriteriaOperand.For(SearchSchemas.PublicationYear, SearchSchemas.Schema, SearchSchemas.Editions)!;

        Assert.Equal(["album"], operand.Links.Select(l => l.Key));
        Assert.Equal("firstPublicationDate", operand.Field.Key);
        Assert.Empty(operand.FieldsAt(0));
        Assert.Equal(["album"], operand.LinksAt(0).Select(l => l.Key));
        Assert.Equal(["createdAt", "firstPublicationDate"], operand.FieldsAt(1).Select(f => f.Key).Order());
    }

    [Fact]
    public void ALinkChosen_ComparesToTheFirstDataOfTheRecordItLeadsTo_ADataChosenThere_EndsThePath()
    {
        var operand = CriteriaOperand.For(SearchSchemas.FirstPublication, SearchSchemas.Schema, SearchSchemas.Albums)!;

        operand.ChooseLink(0, SearchSchemas.Albums.Links[0]);
        var throughSeries = operand.ToOperand();
        operand.ChooseField(0, SearchSchemas.CreatedAt);

        Assert.Equal("createdAt", throughSeries.Field);
        Assert.Equal(["series"], throughSeries.Links!);
        Assert.Equal(("createdAt", 0), (operand.Field.Key, operand.Links.Count));
    }

    [Fact]
    public void TwoDates_AreComparedAtAPrecisionBothAreKnownTo()
    {
        var rule = Rule(SearchSchemas.CreatedAt, EqualTo, "2004-03-12");
        rule.ChangePrecision(SearchDatePrecision.Day);

        rule.CompareTo(CriteriaOperand.For(SearchSchemas.CreatedAt, SearchSchemas.Schema, SearchSchemas.Albums));

        Assert.Equal(SearchDatePrecision.Month, rule.FinestPrecision);
        Assert.Equal(SearchDatePrecision.Month, rule.Precision);
        Assert.Equal(
            new SearchDataComparison("createdAt", EqualTo, new SearchOperand("firstPublicationDate"), DatePrecision: SearchDatePrecision.Month),
            rule.ToCondition(), ConditionComparer.Instance);
    }

    [Fact]
    public void ADateComparedToAnotherAtACoarserPrecision_ComparesToValuesAgain_TheValueAndItsPrecisionKept()
    {
        var rule = Rule(SearchSchemas.CreatedAt, EqualTo, "2004-03-12");
        rule.ChangePrecision(SearchDatePrecision.Day);
        rule.CompareTo(CriteriaOperand.For(SearchSchemas.CreatedAt, SearchSchemas.Schema, SearchSchemas.Albums));
        rule.ChangePrecision(SearchDatePrecision.Year);

        rule.CompareTo(null);

        Assert.Equal(SearchDatePrecision.Day, rule.Precision);
        Assert.Equal(new SearchCriterion("createdAt", EqualTo, ["2004-03-12"]), rule.ToCondition(), ConditionComparer.Instance);
    }

    [Fact]
    public void AComparisonOfSeveralValues_OrAnotherData_ComparesToValuesAgain_ThoseKept()
    {
        var rule = Rule(SearchSchemas.FirstPublication, GreaterThan, "2000");
        rule.CompareTo(CriteriaOperand.For(SearchSchemas.FirstPublication, SearchSchemas.Schema, SearchSchemas.Albums));
        var other = Rule(SearchSchemas.Title, EqualTo, "pirate");
        other.CompareTo(CriteriaOperand.For(SearchSchemas.Title, SearchSchemas.Schema, SearchSchemas.Albums));

        rule.ChangeComparison(Between);
        other.ChangeField(SearchSchemas.FirstPublication);

        Assert.Equal((null, null), (rule.Other, other.Other));
        Assert.Equal(new SearchCriterion("firstPublicationDate", Between, ["2000", ""]), rule.ToCondition(), ConditionComparer.Instance);
    }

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
