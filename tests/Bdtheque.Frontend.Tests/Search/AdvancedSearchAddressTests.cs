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

        Assert.Equal(new AdvancedSearchAddress(EntityKind.Album, null, 1), address);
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
}
