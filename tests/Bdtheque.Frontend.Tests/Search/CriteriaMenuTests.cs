using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The menu of the data of a condition (visuel/recherche-avancee/recherche-avancee.md, decision of the user, #768): the data of the
/// record, its linked records, where one goes down, and its linked lists, whose choice makes a block; the search of a data at any
/// depth, each result with its path, and the condition a choice makes.
/// </summary>
public sealed class CriteriaMenuTests
{
    private static readonly SearchComparison[] Texts = [Contains, EqualTo];

    private static SearchFieldDescription Name(string key = "name") => new(key, SearchDataType.Text, false, Texts, Texts);

    private static readonly SearchFieldDescription Record = SearchSchemas.Record;

    // Albums, their series and its publisher, their editions and theirs; an edition leads back to its album, a publisher to its
    // series and editions, a series to its albums.
    private static readonly SearchEntityDescription Albums = new(
        EntityKind.Album, [Record, Name("title")],
        [new("series", EntityKind.Series, false, IsOptional: true), new("editions", EntityKind.Edition, true)]);

    private static readonly SearchEntityDescription Series = new(
        EntityKind.Series, [Record with { Record = EntityKind.Series }, Name("title")],
        [new("albums", EntityKind.Album, true), new("publisher", EntityKind.Publisher, false, IsOptional: true)]);

    private static readonly SearchEntityDescription Editions = new(
        EntityKind.Edition, [Name("isbn")],
        [new("album", EntityKind.Album, false), new("publisher", EntityKind.Publisher, false), new("visuals", EntityKind.EditionVisual, true)]);

    private static readonly SearchEntityDescription Publishers = new(
        EntityKind.Publisher, [Record with { Record = EntityKind.Publisher }, Name()],
        [new("series", EntityKind.Series, true), new("editions", EntityKind.Edition, true)]);

    private static readonly SearchEntityDescription Visuals = new(
        EntityKind.EditionVisual, [new("type", SearchDataType.Number, false, [EqualTo], [EqualTo])], [new("edition", EntityKind.Edition, false)]);

    private static readonly SearchSchema Schema = new([Albums, Series, Editions, Publishers, Visuals]);

    [Fact]
    public void AtAStep_TheDataOfTheRecord_ItsLinkedRecords_ThenItsLinkedLists()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var step = menu.At([]);
        var series = menu.At([Albums.Links[0]]);

        Assert.Equal("record,title|series|editions", Keys(step));
        // The record of a linked record is designated by its link (« Série est l'une de »): not among its data.
        Assert.Equal("title|publisher|albums", Keys(series));
    }

    // A linked record that may only be gone through (an edition of a visual: no name, always set), offered to go down only.
    [Fact]
    public void ALinkedRecordWithNothingToTest_IsOnlyGoneThrough()
    {
        Assert.False(CriteriaMenu.Choosable(Visuals.Links[0]));
        Assert.True(CriteriaMenu.Choosable(Albums.Links[0]));
        Assert.True(CriteriaMenu.Choosable(Albums.Links[1]));
    }

    // At any depth, the shortest paths first, each result its path; the record itself where it is designated (the entity searched, a
    // linked list).
    [Fact]
    public void TheSearch_FindsTheDataAtAnyDepth_TheShortestPathsFirst()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var found = menu.Search("name").Select(Path).ToList();

        Assert.Equal(["series›publisher›name", "editions›publisher›name"], found.Take(2));
        Assert.Contains("series›albums›editions›publisher›name", found);
    }

    // Never the same link twice in the same direction, never straight back by the reverse of a link to several records (the album
    // of an edition of the album), whose results would only say again the shorter ones.
    [Fact]
    public void TheSearch_NeverFollowsALinkTwice_NorGoesStraightBackFromAList()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var found = menu.Search("title").Select(Path).ToList();

        Assert.Equal("title", found[0]);
        Assert.DoesNotContain("editions›album›title", found);
        Assert.DoesNotContain("series›albums›series›title", found);
        Assert.Contains("series›albums›title", found);
    }

    [Fact]
    public void TheSearch_FindsTheLinks_ThatMayBeChosen()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var found = menu.Search("publisher").Select(Path).ToList();

        Assert.Equal(["series›publisher", "editions›publisher"], found.Take(2));
    }

    // Bounded, whatever the query: at most the results the menu presents, the search stopping on its own when nothing matches.
    [Fact]
    public void TheSearch_IsBounded()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        Assert.True(menu.Search("e").Count <= CriteriaMenu.MostResults);
        Assert.Empty(menu.Search("zzz"));
        Assert.Empty(menu.Search("  "));
    }

    // Case and accents of the query ignored, as the search of a list does.
    [Fact]
    public void TheSearch_IgnoresCaseAndAccents() =>
        Assert.Equal("title", Path(new CriteriaMenu(Schema, Albums, Designates: true, Named with { Field = (_, field) => field.Key == "title" ? "Éditions de titre" : field.Key }).Search("EDITIONS DE")[0]));

    // A data chosen through links to several records: a block for each of them, the data a condition by its path in the last one
    // (« ont au moins une édition qui remplit toutes les conditions suivantes : Éditeur › Nom… »).
    [Fact]
    public void AChoiceThroughALinkedList_IsABlockOfThatList_ItsConditionByItsPathInIt()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);
        var choice = menu.Search("name").Single(c => Path(c) == "editions›publisher›name");

        var built = choice.Condition(Schema);
        var node = choice.Wrapped(built, Schema);

        var rule = Assert.IsType<CriteriaRule>(built);
        Assert.Equal("publisher›name", string.Join('›', [.. rule.Path.Select(l => l.Key), rule.Field.Key]));
        Assert.Equal(
            new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchLink("publisher", new SearchCriterion("name", Contains, [""]))]), new SearchQuantifier(SearchQuantifierKind.Any)),
            node.ToCondition(), ConditionComparer.Instance);
    }

    [Fact]
    public void AChoiceOfALinkedRecord_IsAConditionOnItsLink_ByItsPath()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var built = Assert.IsType<CriteriaLink>(menu.Search("publisher").First().Condition(Schema));

        Assert.Equal("series›publisher", string.Join('›', [.. built.Path.Select(l => l.Key), built.Link.Key]));
        Assert.Equal(LinkTest.IsOneOf, built.Test);
    }

    // The other data a data is compared to (fonctionnel/recherche-avancee/comparaisons.md): of the same type, through links to a
    // single record only, never the data itself.
    [Fact]
    public void TheOtherData_AreThoseComparable_ThroughLinksToASingleRecordOnly()
    {
        var operand = CriteriaOperand.For(Albums.Fields[1], Schema, Albums)!;

        var found = CriteriaMenu.Compared(operand, "t", Named).Select(Path).ToList();

        Assert.Equal(["series›title"], found.Take(1));
        Assert.DoesNotContain("title", found);
        Assert.DoesNotContain(found, path => path.StartsWith("editions", StringComparison.Ordinal));
    }

    private static readonly MenuNames Named = new((_, field) => field.Key, (_, link) => link.Key);

    private static string Path(MenuChoice choice) =>
        string.Join('›', [.. choice.Route.Select(l => l.Key), choice.Field?.Key ?? choice.Link!.Key]);

    // « record,title|series|editions »: the keys of the data, of the linked records, of the linked lists.
    private static string Keys(MenuStep step) =>
        string.Join('|', string.Join(',', step.Fields.Select(f => f.Key)), string.Join(',', step.Records.Select(l => l.Key)), string.Join(',', step.Lists.Select(l => l.Key)));
}
