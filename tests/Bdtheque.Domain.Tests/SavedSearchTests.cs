using System.Text.Json.Nodes;
using Bdtheque.Domain.Entities;
using Bdtheque.Domain.Enums;

namespace Bdtheque.Domain.Tests;

public sealed class SavedSearchTests
{
    // A title compared to a variable value, and a number of editions compared to constant ones.
    private const string Criteria =
        """{"kind":"group","operator":"And","conditions":[{"kind":"criterion","field":"title","comparison":"Contains"},""" +
        """{"kind":"link","link":"editions","quantifier":{"kind":"Count","comparison":"Between","values":["1","3"]}}]}""";

    private const string TitleLocation = "/conditions/0";
    private const string CountLocation = "/conditions/1/quantifier";

    [Fact]
    public void Constructor_KeepsItsSearch()
    {
        var search = new SavedSearch("  Albums de Tintin  ", "  Les albums de Tintin  ", EntityKind.Album, Criteria, [TitleLocation], []);

        Assert.Equal("Albums de Tintin", search.Name);
        Assert.Equal("Les albums de Tintin", search.Description);
        Assert.Equal(EntityKind.Album, search.Entity);
        Assert.Equal(Criteria, search.Criteria);
        Assert.Equal([TitleLocation], search.Variables);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_EmptyName_Throws(string? name)
    {
        DomainAssert.Violates<SavedSearch>(
            DomainRules.SavedSearchNameRequired, nameof(SavedSearch.Name), () => new SavedSearch(name!, null, EntityKind.Album, Criteria, [], []));
    }

    [Fact]
    public void SetName_TrimsValue_AndDerivesTheEntryOfTheNavigation()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        search.SetName("  Séries  ");

        Assert.Equal("Séries", search.Name);
        Assert.Equal("S", search.NavigationEntry);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SetDescription_Blank_IsNone(string? description)
    {
        var search = new SavedSearch("Albums", "Une description", EntityKind.Album, Criteria, [], []);

        search.SetDescription(description);

        Assert.Null(search.Description);
    }

    [Fact]
    public void SetSearch_UndefinedEntity_Throws()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentOutOfRangeException>(() => search.SetSearch((EntityKind)999, Criteria, [], []));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    public void SetSearch_CriteriaNotAJsonObject_Throws(string criteria)
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentException>(() => search.SetSearch(EntityKind.Album, criteria, [], []));
    }

    [Fact]
    public void SetSearch_TwoVariablesOnTheSameCondition_Throws()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentException>(() => search.SetSearch(EntityKind.Album, Criteria, [TitleLocation, TitleLocation], []));
    }

    [Theory]
    // Not a pointer (even one whose characters after the first would be), nothing there, an index that is not one, not a
    // condition (a text, an array, a value).
    [InlineData("conditions/0")]
    [InlineData("_conditions/0")]
    [InlineData("/conditions/2")]
    [InlineData("/conditions/2/field")]
    [InlineData("/conditions/00")]
    [InlineData("/conditions/")]
    [InlineData("/conditions/+0")]
    [InlineData("/conditions/ 0")]
    [InlineData("/conditions/٠")]
    [InlineData("/conditions/99999999999")]
    [InlineData("/conditions/0/field")]
    [InlineData("/conditions")]
    [InlineData("/conditions/1/quantifier/values/0")]
    public void SetSearch_VariableNotOnAConditionOfTheCriteria_Throws(string location)
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentException>(() => search.SetSearch(EntityKind.Album, Criteria, [location], []));
    }

    [Fact]
    public void SetSearch_VariableConditionKeepingItsValues_Throws()
    {
        // The value a variable condition was built with is not kept: the replay gives its own.
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentException>(() => search.SetSearch(EntityKind.Album, Criteria, [CountLocation], []));
    }

    [Fact]
    public void SetSearch_ReplacesTheWholeSearch()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);
        const string seriesCriteria = """{"kind":"criterion","field":"title","comparison":"StartsWith"}""";

        search.SetSearch(EntityKind.Series, seriesCriteria, [""], []);

        Assert.Equal(EntityKind.Series, search.Entity);
        Assert.Equal(seriesCriteria, search.Criteria);
        Assert.Equal([""], search.Variables);
    }

    [Fact]
    public void SetSearch_KeepsEachDesignatedRecordOnce()
    {
        var genre = Guid.CreateVersion7();
        var album = Guid.CreateVersion7();
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        search.SetSearch(
            EntityKind.Album, Criteria, [],
            [new DesignatedRecord(EntityKind.Genre, genre), new DesignatedRecord(EntityKind.Album, album), new DesignatedRecord(EntityKind.Genre, genre)]);

        Assert.Equal(
            [new DesignatedRecord(EntityKind.Genre, genre), new DesignatedRecord(EntityKind.Album, album)],
            search.Designations.Select(d => new DesignatedRecord(d.Kind, d.RecordId)));
    }

    [Fact]
    public void SetSearch_KeepsTheDesignationsThatRemain()
    {
        // Only the difference is written: a designation kept is the same row.
        var kept = new DesignatedRecord(EntityKind.Genre, Guid.CreateVersion7());
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], [kept, new DesignatedRecord(EntityKind.Album, Guid.CreateVersion7())]);
        var keptDesignation = search.Designations.First();
        var added = new DesignatedRecord(EntityKind.Author, Guid.CreateVersion7());

        search.SetSearch(EntityKind.Album, Criteria, [], [added, kept]);

        Assert.Equal([kept, added], search.Designations.Select(d => new DesignatedRecord(d.Kind, d.RecordId)));
        Assert.Same(keptDesignation, search.Designations.First());
    }

    [Fact]
    public void SetSearch_DesignatingAPurchaseIntent_Throws()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Violates(
            DomainRules.SavedSearchPurchaseIntentDesignated,
            () => search.SetSearch(EntityKind.Album, Criteria, [], [new DesignatedRecord(EntityKind.PurchaseIntent, Guid.CreateVersion7())]));
        Assert.Empty(search.Designations);
    }

    [Fact]
    public void SetSearch_DesignatingARecordOfAnUndefinedKind_Throws()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [], []);

        DomainAssert.Throws<ArgumentOutOfRangeException>(
            () => search.SetSearch(EntityKind.Album, Criteria, [], [new DesignatedRecord((EntityKind)999, Guid.CreateVersion7())]));
    }

    [Fact]
    public void CriteriaWith_GivesEachVariableConditionItsValues()
    {
        const string criteria =
            """{"kind":"group","operator":"And","conditions":[{"kind":"criterion","field":"title","comparison":"Contains"},""" +
            """{"kind":"link","link":"editions","quantifier":{"kind":"Count","comparison":"Between"}}]}""";
        var search = new SavedSearch("Albums", null, EntityKind.Album, criteria, [TitleLocation, CountLocation], []);

        var replayed = JsonNode.Parse(search.CriteriaWith(new Dictionary<string, IReadOnlyList<string>>
        {
            [TitleLocation] = ["Tintin"],
            [CountLocation] = ["2", "4"],
        }))!;

        Assert.Equal("""["Tintin"]""", replayed["conditions"]![0]!["values"]!.ToJsonString());
        Assert.Equal("""["2","4"]""", replayed["conditions"]![1]!["quantifier"]!["values"]!.ToJsonString());
        Assert.Equal(criteria, search.Criteria);
    }

    [Fact]
    public void CriteriaWith_ReadsTheEscapesOfThePointers()
    {
        // « ~1 » is a « / » of a name, « ~0 » a « ~ » (RFC 6901), « ~01 » the « ~1 » of a name.
        const string criteria = """{"a/b":{"kind":"criterion"},"c~d":{"kind":"criterion"},"e~1f":{"kind":"criterion"}}""";
        var search = new SavedSearch("Albums", null, EntityKind.Album, criteria, ["/a~1b", "/c~0d", "/e~01f"], []);

        var replayed = JsonNode.Parse(search.CriteriaWith(new Dictionary<string, IReadOnlyList<string>>
        {
            ["/a~1b"] = ["1"],
            ["/c~0d"] = ["2"],
            ["/e~01f"] = ["3"],
        }))!;

        Assert.Equal("""["1"]""", replayed["a/b"]!["values"]!.ToJsonString());
        Assert.Equal("""["2"]""", replayed["c~d"]!["values"]!.ToJsonString());
        Assert.Equal("""["3"]""", replayed["e~1f"]!["values"]!.ToJsonString());
    }

    [Fact]
    public void CriteriaWith_LeavesAVariableWithoutValuesSo()
    {
        // The advanced search reports it as a value missing.
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);

        var replayed = JsonNode.Parse(search.CriteriaWith(new Dictionary<string, IReadOnlyList<string>>()))!;

        Assert.Null(replayed["conditions"]![0]!["values"]);
    }

    [Fact]
    public void CriteriaWith_KeepsTheTextsAsWritten()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);

        var replayed = search.CriteriaWith(new Dictionary<string, IReadOnlyList<string>> { [TitleLocation] = ["Astérix & Obélix"] });

        Assert.Contains("\"Astérix & Obélix\"", replayed, StringComparison.Ordinal);
    }

    [Fact]
    public void CriteriaWith_ValuesForAConditionThatIsNotVariable_Throws()
    {
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);

        DomainAssert.Throws<ArgumentException>(
            () => search.CriteriaWith(new Dictionary<string, IReadOnlyList<string>> { ["/conditions/1/quantifier"] = ["2", "3"] }));
    }

    [Fact]
    public void Variables_AreComparedByValue()
    {
        // The change log tells a modification by comparing the values before and after it.
        var search = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);
        var same = new SavedSearch("Albums", null, EntityKind.Album, Criteria, [TitleLocation], []);

        Assert.Equal(search.Variables, same.Variables);
        Assert.True(search.Variables.Equals((object)same.Variables));
        Assert.Equal(search.Variables.GetHashCode(), same.Variables.GetHashCode());
        Assert.NotEqual(search.Variables, new SearchVariables(["/conditions/1"]));
        Assert.False(search.Variables.Equals(null));
    }
}
