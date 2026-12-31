using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Pages;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Tests.Search;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The screen of the advanced search (fonctionnel/recherche-avancee/recherche-avancee.md): its criteria, then the records of the
/// entity that satisfy them, as the consultation presents them, each leading where it leads it; rendered from its address.
/// </summary>
public sealed class AdvancedSearchTests : BunitContext, IDisposable
{
    private static readonly AlbumSummary Album = new(
        Guid.Parse("01900000-0000-7000-8000-000000000001"), "Le Tour de Gaule", Guid.Parse("01900000-0000-7000-8000-000000000002"),
        "Astérix", AlbumType.Regular, false, 5, null, null, true);

    private static readonly EditionSummary Edition = new(
        Guid.Parse("01900000-0000-7000-8000-000000000003"), Guid.Parse("01900000-0000-7000-8000-000000000004"), "Dargaud", null, null,
        1965, "9782012101340");

    private static readonly SearchCondition Criteria = new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["Gaule"])]);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: false);

    private object _results = new Page<AlbumCatalogListItem>([], 1, AdvancedSearchAddress.PageSize, 0);

    public AdvancedSearchTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        // The page static, its criteria an island of its own, rendered by its circuit.
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        _api.Answers["/catalog/settings"] = new ApplicationSettings(AlbumLabelFormat.TitleSeriesVolume, DisplayCulture.FrenchFrance);
        _api.Write = (method, path, _) => path.StartsWith("/catalog/search/", StringComparison.Ordinal)
            ? FakeAdminApi.Json(_results)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void BeforeAnySearch_TheCriteriaOnly_WithoutSearchingAnything()
    {
        var page = Open(new AdvancedSearchAddress());

        Assert.Equal("Recherche avancée", Text(page.Find("h1")));
        Assert.Equal("Critères", Text(page.Find(".advanced-search-criteria h2")));
        Assert.NotNull(page.Find("form.criteria"));
        Assert.Empty(page.FindAll(".advanced-search-results"));
        Assert.Empty(_api.Written);
    }

    [Fact]
    public void TheSearch_OfTheEntityOfTheAddress_ItsCriteriaInTheBody_ItsPageAndTheTimeZoneOfTheBrowserInTheQuery()
    {
        Open(new AdvancedSearchAddress(EntityKind.Album, Criteria, 2));

        var (method, path, body) = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Post, "/catalog/search/albums"), (method, path));
        Assert.Equal("/catalog/search/albums?page=2&pageSize=50&timeZone=Europe%2FParis", Assert.Single(_api.WrittenAddresses));
        Assert.Equal(Criteria, body.GetProperty("criteria").Deserialize<SearchCondition>(JsonSerializerOptions.Web), ConditionComparer.Instance);
    }

    [Fact]
    public void TheCriteriaSearched_AreThoseTheScreenPresents()
    {
        // A comparison between two data, which the screen does not build yet (#751), is left out of the search as of the criteria presented.
        Open(new AdvancedSearchAddress(EntityKind.Album, new SearchGroup(SearchOperator.And, [new SearchDataComparison("title", SearchComparison.EqualTo, new SearchOperand("summary")), new SearchCriterion("title", IsSet)])));

        var criteria = Assert.Single(_api.Written).Body.GetProperty("criteria").Deserialize<SearchCondition>(JsonSerializerOptions.Web);
        Assert.Equal(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", IsSet)]), criteria, ConditionComparer.Instance);
    }

    [Fact]
    public void TheAlbums_ArePresentedAsTheirListPresentsThem_WithTheirPages_WhichAloneCountThem()
    {
        _results = new Page<AlbumCatalogListItem>(
            [new(Album, TestCovers.Generic, [new(Guid.CreateVersion7(), "Goscinny", "René", null)], 1965, null, null, AlbumCollectionState.InCollection)],
            1, AdvancedSearchAddress.PageSize, 51);

        var page = Open(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        // Their number said once, by their pagination, capitalized as that of a list (#864).
        Assert.Equal($"Albums 1 à {AdvancedSearchAddress.PageSize} sur 51", Text(page.Find(".pagination-position")));
        Assert.Empty(page.FindAll(".advanced-search-count"));
        Assert.Equal("Possédé", Text(page.Find(".album-rows .album-row:not(.album-row-head) .album-state")));
        Assert.Contains(page.FindAll(".advanced-search-results a"), link => link.GetAttribute("href") == AppPaths.Album(Album.Id));
        Assert.Contains(
            page.FindAll(".pagination a"),
            link => link.GetAttribute("href") == new AdvancedSearchAddress(EntityKind.Album, Criteria, 2).Href());
    }

    [Fact]
    public void AnEdition_LeadsToTheRecordOfItsAlbum_NamedWithIt()
    {
        _results = new Page<EditionListItem>([new(Album, Edition, true)], 1, AdvancedSearchAddress.PageSize, 1);

        var page = Open(new AdvancedSearchAddress(EntityKind.Edition, Criteria));

        var hit = page.Find(".record-hit");
        Assert.Equal(("Dargaud [1965] - ISBN 9782012101340", AppPaths.Album(Album.Id)), (Text(hit.QuerySelector("a")!), hit.QuerySelector("a")!.GetAttribute("href")));
        Assert.Equal("Éditions 1 à 1 sur 1", Text(page.Find(".pagination-position")));
    }

    [Fact]
    public void AGenre_LeadsToItsWorks()
    {
        var genre = Guid.CreateVersion7();
        _results = new Page<GenreListItem>([new(genre, "Aventure")], 1, AdvancedSearchAddress.PageSize, 1);

        var link = Open(new AdvancedSearchAddress(EntityKind.Genre, Criteria)).Find(".record-hit a");

        Assert.Equal(("Aventure", AppPaths.AlbumsOfGenre(genre)), (Text(link), link.GetAttribute("href")));
    }

    [Fact]
    public void NothingFound_SaysSo()
    {
        var page = Open(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        Assert.Equal("Aucune fiche ne remplit ces critères.", Text(page.Find(".advanced-search-results .empty-list strong")));
        Assert.Empty(page.FindAll(".pagination"));
    }

    [Fact]
    public void AValueMissing_IsABusinessError_PresentedUnderTheCriteria()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "AdvancedSearch.ValueMissing");

        var page = Open(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        var error = page.Find(".advanced-search-results [data-error-category]");
        Assert.Equal("business", error.GetAttribute("data-error-category"));
        Assert.Contains("Un critère de la recherche n'a pas de valeur.", Text(error), StringComparison.Ordinal);
        Assert.NotNull(page.Find("form.criteria"));
    }

    [Fact]
    public void AnErrorOfTheSchema_IsPresentedInsteadOfTheCriteria()
    {
        _api.Failures["/catalog/search/schema"] = HttpStatusCode.InternalServerError;

        var page = Open(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll("form.criteria"));
        Assert.Empty(_api.Written);
    }

    [Fact]
    public void Audience_TheSearchWithItsEntity_ThenTheScreen()
    {
        Open(new AdvancedSearchAddress(EntityKind.Album, Criteria), recorded: true);

        Assert.Equal(["advanced-search.query", "advanced-search"], _audience.Functions);
        Assert.Contains(_audience.Sent, sent => sent.Content.GetRawText().Contains("entity=albums", StringComparison.Ordinal));
    }

    [Fact]
    public void Audience_BeforeAnySearch_TheScreenOnly()
    {
        Open(new AdvancedSearchAddress(), recorded: true);

        Assert.Equal(["advanced-search"], _audience.Functions);
    }

    private IRenderedComponent<AdvancedSearch> Open(AdvancedSearchAddress address, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(address.Href());
        return Render<AdvancedSearch>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
