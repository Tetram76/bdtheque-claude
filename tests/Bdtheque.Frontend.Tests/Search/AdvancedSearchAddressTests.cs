using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>A search of the advanced search carried by its address: its entity, its criteria and its page.</summary>
public sealed class AdvancedSearchAddressTests
{
    private static readonly SearchCondition Criteria = new SearchGroup(SearchOperator.And,
    [
        new SearchCriterion("title", Contains, ["L'île « aux » pirates & co"], MatchCaseAndAccents: true),
        new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("rating", IsOneOf, ["Good", "Excellent"])])),
    ]);

    [Fact]
    public void ASearch_IsReadBackFromItsAddress()
    {
        var address = new AdvancedSearchAddress(EntityKind.PublisherCollection, Criteria, 3);

        var read = AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), address.Href()).Query);

        Assert.Equal((EntityKind.PublisherCollection, 3), (read.Entity, read.Page));
        Assert.Equal(Criteria, read.Criteria, ConditionComparer.Instance);
    }

    [Fact]
    public void TheAddress_NamesTheEntityByItsRoute_AndCarriesTheCriteriaInASingleParameterNeverEscaped()
    {
        var href = new AdvancedSearchAddress(EntityKind.PurchaseIntent, Criteria).Href();

        Assert.StartsWith($"{AppPaths.AdvancedSearch}?entity=purchase-intents&criteria=", href, StringComparison.Ordinal);
        Assert.Equal(href, Uri.UnescapeDataString(href));
        Assert.DoesNotContain("page=", href, StringComparison.Ordinal);
    }

    [Fact]
    public void BeforeAnySearch_TheAddressCarriesTheEntityOnly()
    {
        var address = new AdvancedSearchAddress(EntityKind.Series);

        Assert.Equal($"{AppPaths.AdvancedSearch}?entity=series", address.Href());
        Assert.False(address.IsSearched);
        Assert.Null(address.Action);
    }

    [Theory]
    [InlineData("")]
    [InlineData("entity=nowhere&criteria=%%%&page=0")]
    [InlineData("entity=albums&criteria=bm9uLWpzb24&page=-2")]
    public void WhatTheAddressCannotRead_IsLeftOut(string query)
    {
        var address = AdvancedSearchAddress.Parse(query);

        Assert.Equal(new AdvancedSearchAddress(EntityKind.Album, null, 1, Stored: query.Length == 0), address);
    }

    [Fact]
    public void TheSearchOfTheApi_TheRouteOfTheEntity_ThePageOfTheAddress_AndTheTimeZoneOfTheBrowser()
    {
        var address = new AdvancedSearchAddress(EntityKind.EditionVisual, Criteria, 2);

        Assert.Equal("/catalog/search/edition-visuals?page=2&pageSize=50&timeZone=Europe%2FParis", address.ApiPath("Europe/Paris"));
        Assert.Equal("/catalog/search/edition-visuals?page=2&pageSize=50", address.ApiPath(null));
    }

    [Fact]
    public void EveryEntityOfTheConsultation_IsSearched_InTheSingleOrderOfTheTypes()
    {
        Assert.Equal(
            [
                EntityKind.Series, EntityKind.Album, EntityKind.Publisher, EntityKind.PublisherCollection, EntityKind.Edition, EntityKind.PurchaseIntent,
                EntityKind.Author, EntityKind.Contribution, EntityKind.EditionVisual, EntityKind.Genre, EntityKind.Universe,
            ],
            AdvancedSearchAddress.Entities);
    }

    [Fact]
    public void Audience_TheSearchOrItsPage_WithItsEntity_NeverItsCriteria()
    {
        var search = new AdvancedSearchAddress(EntityKind.Album, Criteria);

        Assert.Equal(("advanced-search.query", "entity=albums"), (search.Action!.Value.Function.Key, search.Action.Value.Parameters));
        Assert.Equal("advanced-search.page", (search with { Page = 2 }).Action!.Value.Function.Key);
    }

    private static readonly Guid Saved = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000091");

    // For the administrator, the variable conditions and the panel of the saving, kept as the criteria; the saved search modified,
    // by the path of the screen of the administration.
    [Fact]
    public void TheVariableConditions_AndThePanelOfTheSaving_AreReadBackFromTheAddress()
    {
        var address = new AdvancedSearchAddress(EntityKind.Album, Criteria, Variables: ["/conditions/0", "/conditions/1/condition/conditions/0"],
            Saved: Saved, Saving: true, Administration: true);

        var href = address.Href();
        var read = AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), href).Query);

        Assert.StartsWith($"/admin/saved-searches/{Saved}?entity=albums&criteria=", href, StringComparison.Ordinal);
        Assert.EndsWith("&variable=%2Fconditions%2F0&variable=%2Fconditions%2F1%2Fcondition%2Fconditions%2F0&save=open", href, StringComparison.Ordinal);
        Assert.Equal(["/conditions/0", "/conditions/1/condition/conditions/0"], read.Variables!);
        Assert.Equal((true, false), (read.Saving, read.Stored));
        Assert.Equal(href[..^"&save=open".Length], address.WithoutSaving.Href());
    }

    // The version the saved search was read at with its criteria, kept by every address of its screen; never written without a
    // saved search, in the consultation, and left out when unreadable.
    [Fact]
    public void TheVersionOfTheSavedSearchModified_IsReadBackFromTheAddress()
    {
        var address = new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Saved, Administration: true, Version: 7);

        var href = address.Href();

        Assert.Contains("&version=7", href, StringComparison.Ordinal);
        Assert.Equal(7u, AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), href).Query).Version);
        Assert.DoesNotContain("version=", new AdvancedSearchAddress(EntityKind.Album, Criteria, Administration: true, Version: 7).Href(), StringComparison.Ordinal);
        Assert.DoesNotContain("version=", new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Saved, Version: 7).Href(), StringComparison.Ordinal);
        Assert.Null(AdvancedSearchAddress.Parse("?entity=albums&version=-1").Version);
    }

    // The screen of the consultation, or that of the administration, of a new saved search or of the one modified.
    [Fact]
    public void ThePath_IsThatOfTheScreen()
    {
        Assert.Equal(
            ["/advanced-search?entity=albums", "/admin/saved-searches/new?entity=albums", $"/admin/saved-searches/{Saved}?entity=albums"],
            [new AdvancedSearchAddress().Href(), new AdvancedSearchAddress(Administration: true).Href(), new AdvancedSearchAddress(Saved: Saved, Administration: true).Href()]);
    }

    // The address of a saved search opened from its list has no entity, its criteria being those stored; every address the screen
    // writes has one, its blank screen included.
    [Fact]
    public void AnAddressWithoutEntity_IsThatOfTheSavedSearchStored()
    {
        Assert.True(AdvancedSearchAddress.Parse("").Stored);
        Assert.False(AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), new AdvancedSearchAddress(Saved: Saved, Administration: true).Href()).Query).Stored);
    }

    // The criteria the saving carries to its panel without their having been searched: presented, never searched, the panel open
    // or closed, nor counted as a search.
    [Fact]
    public void CriteriaNotSearched_AreReadBackAsSuch_AndAreNoSearch()
    {
        var address = new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Saved, Saving: true, Administration: true, Searched: false);

        var href = address.Href();
        var read = AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), href).Query);
        var closed = AdvancedSearchAddress.Parse(new Uri(new Uri("http://frontend"), address.WithoutSaving.Href()).Query);

        Assert.EndsWith("&searched=no&save=open", href, StringComparison.Ordinal);
        Assert.Equal(Criteria, read.Criteria, ConditionComparer.Instance);
        Assert.Equal((false, false), (read.Searched, read.IsSearched));
        Assert.Equal((false, false, false), (closed.Searched, closed.IsSearched, closed.Saving));
        Assert.Null((address with { Saving = false }).Action);
        // Criteria searched say nothing of it; neither does a screen without criteria.
        Assert.DoesNotContain("searched=", new AdvancedSearchAddress(EntityKind.Album, Criteria).Href(), StringComparison.Ordinal);
        Assert.DoesNotContain("searched=", new AdvancedSearchAddress(Searched: false).Href(), StringComparison.Ordinal);
        Assert.True(AdvancedSearchAddress.Parse("entity=albums&searched=yes").Searched);
    }

    [Fact]
    public void APointerThatIsNone_IsLeftOut()
    {
        var read = AdvancedSearchAddress.Parse($"entity=albums&variable=conditions&variable=%2Fconditions%2F0&save=yes");

        Assert.Equal(["/conditions/0"], read.Variables!);
        Assert.False(read.Saving);
    }

    [Fact]
    public void Audience_TheSavingWithItsEntity_ASavedSearchOpened_WithItself()
    {
        var saving = new AdvancedSearchAddress(EntityKind.Album, Criteria, Saving: true).Action!.Value;
        Assert.Equal(("advanced-search.saving", "entity=albums"), (saving.Function.Key, saving.Parameters));
        var opened = new AdvancedSearchAddress(Saved: Saved, Stored: true).Action!.Value;
        Assert.Equal(("advanced-search.saved-search", $"saved={Saved}"), (opened.Function.Key, opened.Parameters));
        // Its blank screen, which « Tout effacer » leads to, opens nothing.
        Assert.Null(new AdvancedSearchAddress(Saved: Saved).Action);
        Assert.Equal("advanced-search.query", new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Saved).Action!.Value.Function.Key);
    }
}