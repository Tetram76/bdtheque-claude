using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The replay of a saved search carried by its address (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md): the saved
/// search, the values of its variable conditions, and the page of its results; and the criteria its values fill.
/// </summary>
public sealed class SavedSearchReplayAddressTests
{
    private static readonly Guid Saved = Guid.Parse("01a247da-1ce4-79f5-ac77-6854bb3dd1e0");

    private static readonly Dictionary<string, IReadOnlyList<string>> Values = new()
    {
        ["/conditions/1"] = ["1", "3"],
        ["/conditions/2/condition"] = ["L'île « aux » pirates & co"],
    };

    [Fact]
    public void AReplay_IsReadBackFromItsAddress()
    {
        var address = new SavedSearchReplayAddress(Saved, Values, 2);

        var read = SavedSearchReplayAddress.Parse(Saved, new Uri(new Uri("http://frontend"), address.Href()).Query);

        Assert.Equal(2, read.Page);
        Assert.False(read.Template);
        Assert.Equal(Values.Keys, read.Values!.Keys);
        Assert.All(Values, value => Assert.Equal(value.Value, read.Values[value.Key]));
    }

    [Fact]
    public void TheAddress_CarriesTheValuesInASingleParameterNeverEscaped()
    {
        var href = new SavedSearchReplayAddress(Saved, Values).Href();

        Assert.StartsWith($"{AppPaths.SavedSearchReplay(Saved)}?values=", href, StringComparison.Ordinal);
        Assert.Equal(href, Uri.UnescapeDataString(href));
        Assert.DoesNotContain("page=", href, StringComparison.Ordinal);
    }

    [Fact]
    public void BeforeTheValuesAreGiven_TheAddressIsThatOfTheSavedSearchOnly() =>
        Assert.Equal($"/advanced-search/saved/{Saved}", new SavedSearchReplayAddress(Saved).Href());

    [Theory]
    [InlineData("")]
    [InlineData("values=%%%&page=0")]
    [InlineData("values=bm9uLWpzb24&page=-2&template=no")]
    public void WhatTheAddressCannotRead_IsLeftOut(string query) =>
        Assert.Equal(new SavedSearchReplayAddress(Saved), SavedSearchReplayAddress.Parse(Saved, query));

    [Fact]
    public void TheApiPath_IsThatOfTheReplay_AtItsPage_InTheTimeZoneOfTheBrowser()
    {
        var address = new SavedSearchReplayAddress(Saved, Values, 3);

        Assert.Equal($"/catalog/saved-searches/{Saved}/results?page=3&pageSize=50", address.ApiPath(null));
        Assert.Equal($"/catalog/saved-searches/{Saved}/results?page=3&pageSize=50&timeZone=Europe%2FParis", address.ApiPath("Europe/Paris"));
    }

    // fonctionnel/mesure-audience.md: the replay of a saved search is an action, the values of its variables its parameters.
    [Fact]
    public void AReplayLaunched_IsRecorded_WithTheSearchAndTheValuesOfItsVariables()
    {
        var address = new SavedSearchReplayAddress(Saved, Values);

        var (function, parameters) = address.Action(launched: true)!.Value;

        Assert.Equal(AudienceFunctions.SavedSearchReplayQuery, function);
        Assert.Equal(address.Href()[(address.Href().IndexOf('?') + 1)..].Replace("values=", $"saved={Saved}&values=", StringComparison.Ordinal), parameters);
    }

    [Fact]
    public void ASearchWithoutVariables_IsRecordedAsReplayed_WithTheSearchAlone() =>
        Assert.Equal((AudienceFunctions.SavedSearchReplayQuery, $"saved={Saved}"), new SavedSearchReplayAddress(Saved).Action(launched: true));

    [Fact]
    public void AnotherPage_IsRecordedAsSuch() =>
        Assert.Equal(AudienceFunctions.SavedSearchReplayPage, new SavedSearchReplayAddress(Saved, Values, 2).Action(launched: true)!.Value.Function);

    [Fact]
    public void NothingLaunched_RecordsNoAction() =>
        Assert.Null(new SavedSearchReplayAddress(Saved).Action(launched: false));

    [Fact]
    public void UtiliserCommeModele_IsRecorded_WithTheSearch() =>
        Assert.Equal((AudienceFunctions.SavedSearchTemplate, $"saved={Saved}"),
            new SavedSearchReplayAddress(Saved, Values, Template: true).Action(launched: true));

    // The model of a new search: the criteria of the saved search, each variable condition given its values by its pointer, as the
    // API replays them; read back by the screen, the values of the replay are those it presents.
    [Fact]
    public void TheValuesOfTheReplay_FillTheCriteriaAtTheirPointers_AndAreReadBackThere()
    {
        SearchCondition criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, ["pirate"]),
            new SearchCriterion("volumeNumber", Between, []),
            new SearchLink("series", new SearchCriterion("title", Contains, [])),
        ]);

        var filled = CriteriaVariables.Fill(criteria, Values);

        Assert.Equal(
            new SearchGroup(SearchOperator.And,
            [
                new SearchCriterion("title", Contains, ["pirate"]),
                new SearchCriterion("volumeNumber", Between, ["1", "3"]),
                new SearchLink("series", new SearchCriterion("title", Contains, ["L'île « aux » pirates & co"])),
            ]),
            filled, ConditionComparer.Instance);
        var (root, variables) = CriteriaVariables.Read(filled, SearchSchemas.Schema, EntityKind.Album, [.. Values.Keys, "/conditions/9"]);
        var read = CriteriaVariables.ValuesOf(root, variables);
        Assert.Equal(["1", "3"], read["/conditions/1"]);
        Assert.Equal(["L'île « aux » pirates & co"], read["/conditions/2/condition"]);
        Assert.False(read.ContainsKey("/conditions/9"));
    }
}
