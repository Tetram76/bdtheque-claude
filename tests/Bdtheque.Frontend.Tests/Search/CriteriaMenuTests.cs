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

    // Albums, their series and its publisher, their editions and theirs, each link with its reverse; the intent on an album itself,
    // or on one of its editions, which an album with editions never has; universes and their parents.
    private static readonly SearchEntityDescription Albums = new(
        EntityKind.Album, [Record, Name("title")],
        [
            new("series", EntityKind.Series, false, IsOptional: true, Reverse: "albums"), new("editions", EntityKind.Edition, true, Reverse: "album"),
            new("purchaseIntent", EntityKind.PurchaseIntent, false, IsOptional: true, Reverse: "album", Unset: ["edition"]),
            new("genres", EntityKind.Genre, true), new("ownGenres", EntityKind.Genre, true, Reverse: "albums"),
        ]);

    private static readonly SearchEntityDescription Genres = new(
        EntityKind.Genre, [Record with { Record = EntityKind.Genre }, Name("label")], [new("albums", EntityKind.Album, true, Reverse: "ownGenres")]);

    private static readonly SearchEntityDescription Series = new(
        EntityKind.Series, [Record with { Record = EntityKind.Series }, Name("title")],
        [new("albums", EntityKind.Album, true, Reverse: "series"), new("publisher", EntityKind.Publisher, false, IsOptional: true, Reverse: "series")]);

    private static readonly SearchEntityDescription Editions = new(
        EntityKind.Edition, [Name("isbn")],
        [
            new("album", EntityKind.Album, false, Reverse: "editions", Unset: ["purchaseIntent"]), new("publisher", EntityKind.Publisher, false, Reverse: "editions"),
            new("visuals", EntityKind.EditionVisual, true, Reverse: "edition"),
            new("purchaseIntent", EntityKind.PurchaseIntent, false, IsOptional: true, Reverse: "edition", Unset: ["album"]),
        ]);

    private static readonly SearchEntityDescription Publishers = new(
        EntityKind.Publisher, [Record with { Record = EntityKind.Publisher }, Name()],
        [new("series", EntityKind.Series, true, Reverse: "publisher"), new("editions", EntityKind.Edition, true, Reverse: "publisher")]);

    private static readonly SearchEntityDescription Visuals = new(
        EntityKind.EditionVisual, [new("type", SearchDataType.Number, false, [EqualTo], [EqualTo])], [new("edition", EntityKind.Edition, false, Reverse: "visuals")]);

    private static readonly SearchEntityDescription Intents = new(
        EntityKind.PurchaseIntent, [new("targetsEdition", SearchDataType.Boolean, false, [SearchComparison.Is], [SearchComparison.Is])],
        [
            new("album", EntityKind.Album, false, IsOptional: true, Reverse: "purchaseIntent"),
            new("edition", EntityKind.Edition, false, IsOptional: true, Reverse: "purchaseIntent"),
        ]);

    private static readonly SearchEntityDescription Universes = new(
        EntityKind.Universe, [Record with { Record = EntityKind.Universe }, Name("label")],
        [new("parent", EntityKind.Universe, false, IsOptional: true, Reverse: "children"), new("children", EntityKind.Universe, true, Reverse: "parent")]);

    private static readonly SearchSchema Schema = new([Albums, Series, Editions, Publishers, Visuals, Intents, Universes, Genres]);

    [Fact]
    public void AtAStep_TheDataOfTheRecord_ItsLinkedRecords_ThenItsLinkedLists()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var step = menu.At([]);
        var series = menu.At([Albums.Links[0]]);

        Assert.Equal("record,title|series,purchaseIntent|editions,genres,ownGenres", Keys(step));
        // The record of a linked record is designated by its link (« Série est l'une de »): not among its data. Its albums, a list,
        // are other records than the one left.
        Assert.Equal("title|publisher|albums", Keys(series));
    }

    // Never a linked record leading back to the record left by a unique path, nor one never set along the path followed (decision of
    // the user): the intent on an album leads back to it, and has no edition; that of an edition leads back to it, and has no album.
    [Fact]
    public void AtAStep_NeitherTheRecordLeft_NorALinkedRecordNeverSet()
    {
        var fromAlbum = new CriteriaMenu(Schema, Albums, Designates: true, Named);
        var fromEdition = new CriteriaMenu(Schema, Editions, Designates: true, Named);

        Assert.Empty(fromAlbum.At([Link(Albums, "purchaseIntent")]).Records);
        Assert.Empty(fromEdition.At([Link(Editions, "purchaseIntent")]).Records);
        // An album with an edition is never targeted by an intent on itself; its series remains.
        Assert.Equal("series|editions,genres,ownGenres", Keys(fromEdition.At([Link(Editions, "album")])).Split('|', 2)[1]);
    }

    // The intent searched for itself: both its targets are offered, one or the other set.
    [Fact]
    public void AtTheRecordOfTheGroup_EveryLinkedRecord()
    {
        var menu = new CriteriaMenu(Schema, Intents, Designates: true, Named);

        Assert.Equal(["album", "edition"], menu.At([]).Records.Select(l => l.Key));
        Assert.DoesNotContain(menu.At([Link(Intents, "edition")]).Records, l => l.Key == "purchaseIntent");
    }

    // The grandparent of a universe is another record than the one left: offered, its parent's parent.
    [Fact]
    public void AtAStep_ALinkedRecordOfTheSameEntity_ThatIsNotTheReverse()
    {
        var menu = new CriteriaMenu(Schema, Universes, Designates: true, Named);

        Assert.Equal(["parent"], menu.At([Link(Universes, "parent")]).Records.Select(l => l.Key));
    }

    // The conditions on the editions of an album: their album is the record left by a unique path, never offered.
    [Fact]
    public void InTheGroupOfALinkedList_NotTheRecordItLeads_BackTo()
    {
        var menu = new CriteriaMenu(Schema, Editions, Designates: true, Named, Through: Link(Albums, "editions"));

        Assert.Equal(["publisher", "purchaseIntent"], menu.At([]).Records.Select(l => l.Key));
        Assert.DoesNotContain(menu.Search("title"), c => Path(c).StartsWith("album›", StringComparison.Ordinal));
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

    // Through links to a single record too: never back to the record left (the album of the intent on the album), never through a
    // linked record never set (the edition of the intent on the album).
    [Fact]
    public void TheSearch_NeverGoesBackToTheRecordLeft_NorThroughALinkedRecordNeverSet()
    {
        var menu = new CriteriaMenu(Schema, Albums, Designates: true, Named);

        var found = menu.Search("i").Select(Path).ToList();

        Assert.DoesNotContain(found, path => path.StartsWith("purchaseIntent›album", StringComparison.Ordinal));
        Assert.DoesNotContain(found, path => path.StartsWith("purchaseIntent›edition", StringComparison.Ordinal));
        Assert.Contains("purchaseIntent›targetsEdition", found);
    }

    // The genres an album is attached to, through its series too, are not the reverse of the albums of a genre, its own genres are:
    // the reverse is that of the schema, never any link to the entity left.
    [Fact]
    public void TheSearch_FollowsALinkToTheEntityLeft_ThatIsNotTheReverse()
    {
        var menu = new CriteriaMenu(Schema, Genres, Designates: true, Named);

        var found = menu.Search("label").Select(Path).ToList();

        Assert.Contains("albums›genres›label", found);
        Assert.DoesNotContain("albums›ownGenres›label", found);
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

        var built = Assert.IsType<CriteriaLink>(menu.Search("publisher")[0].Condition(Schema));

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

    // The other data of a data of the edition of an intent: never back to the intent, whose own data remain (its own edition only
    // leads back to it).
    [Fact]
    public void TheOtherData_NeverLeadBackToTheRecordLeft()
    {
        var operand = CriteriaOperand.For(Editions.Fields[0], Schema, Editions, through: Link(Intents, "edition"))!;

        Assert.DoesNotContain(operand.LinksAlong([]), l => l.Key == "purchaseIntent");
        Assert.DoesNotContain(CriteriaMenu.Compared(operand, "isbn", Named).Select(Path), path => path.StartsWith("purchaseIntent", StringComparison.Ordinal));
        Assert.DoesNotContain(operand.LinksAlong([Link(Editions, "album")]), l => l.Key == "purchaseIntent");
    }

    private static SearchLinkDescription Link(SearchEntityDescription entity, string key) => entity.Links.Single(l => l.Key == key);

    private static readonly MenuNames Named = new((_, field) => field.Key, (_, link) => link.Key);

    private static string Path(MenuChoice choice) =>
        string.Join('›', [.. choice.Route.Select(l => l.Key), choice.Field?.Key ?? choice.Link!.Key]);

    // « record,title|series|editions »: the keys of the data, of the linked records, of the linked lists.
    private static string Keys(MenuStep step) =>
        string.Join('|', string.Join(',', step.Fields.Select(f => f.Key)), string.Join(',', step.Records.Select(l => l.Key)), string.Join(',', step.Lists.Select(l => l.Key)));
}
