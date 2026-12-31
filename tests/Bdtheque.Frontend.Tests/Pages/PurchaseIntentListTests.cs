using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Components.Pages;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The public list of the purchase intents: its rows, each an intent leading to the record of the album it targets, with what
/// it targets, its count, its search, navigation and filters, those of the albums without the possession, its empty lists and
/// its errors, told apart by role, link and text, never by appearance.
/// </summary>
public sealed class PurchaseIntentListTests : BunitContext, IDisposable
{
    private static readonly PurchaseIntentListItem OnEdition = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000e1"),
        new AlbumSummary(Guid.Parse("01900000-0000-7000-8000-000000000001"), "Les Bijoux de la Castafiore", Guid.NewGuid(), "Tintin",
            AlbumType.Regular, false, 21, null, null, true),
        AlbumCollectionState.InCollection,
        new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "Casterman", Guid.NewGuid(), "Petit format", 2013, null),
        new EditionTraits(EditionCategory.SpecialEdition, EditionFormat.Pocket, BindingType.Paperback, null, null, 64, true),
        "https://www.example.org/casterman",
        new AlbumCover(Guid.Parse("01900000-0000-7000-8000-0000000000c1"), TestCovers.Palette),
        new DateTimeOffset(2026, 3, 14, 10, 0, 0, TimeSpan.Zero));

    private static readonly PurchaseIntentListItem OnAlbum = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000e2"),
        new AlbumSummary(Guid.Parse("01900000-0000-7000-8000-000000000002"), "Le Dernier Convoi", null, null,
            AlbumType.Regular, false, null, null, null, false),
        AlbumCollectionState.PurchaseIntent,
        null,
        null,
        null,
        TestCovers.LandscapeGeneric,
        new DateTimeOffset(2026, 5, 2, 10, 0, 0, TimeSpan.Zero));

    private static readonly PurchaseIntentListItem WithoutSite = OnEdition with
    {
        Id = Guid.Parse("01900000-0000-7000-8000-0000000000e3"),
        Edition = new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "13 Bulles", null, null, null, null),
        Traits = new EditionTraits(null, null, null, null, null, null, true),
        PublisherWebsite = null,
    };

    private static readonly AlbumListFilters NoFilters = new(null, null, null, null, null, null);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visitor, not signed in, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: false);

    public PurchaseIntentListTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddScoped<RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        // The choice of a record imports its script once rendered, which these tests do not exercise.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([OnEdition, OnAlbum, WithoutSite], totalCount: 3);
        // The whole list, whose number the heading gives when criteria narrow the list.
        _api.Answers[CatalogPurchaseIntentListQuery.All.ApiPath(1)] = new PurchaseIntentCatalogList(Page([OnEdition], 12), NoFilters);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    // The entry of the navigation by initial is no criterion but a navigation (visuel/liste-albums/contenu.md): the search keeps
    // it, its panel folded or unfolded, with the mark of the form (Components/Lists/ListSearch.razor).
    [Theory]
    [InlineData("q=b&entry=B")]
    [InlineData("q=b&entry=B&filters=open")]
    public void Search_KeepsTheEntry(string address)
    {
        var form = Open(address).Find("form.list-search");

        Assert.Equal(
            [("entry", "B"), ("form", "search")],
            form.Children.Where(child => child.LocalName == "input").Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    // The same placeholder as in the list of the administration, the ISBN said among what is searched (visuel/listes/liste-par-liste.md, #822).
    [Fact]
    public void Search_SaysWhatItLooksFor() =>
        Assert.Equal("Album, série ou ISBN…", Open("").Find("form.list-search input[type='search']").GetAttribute("placeholder"));

    [Fact]
    public void Row_LeadsToTheRecordOfTheAlbumTargeted_NamedByItsLabel_WithItsPossessionAndTheDateOfTheIntent()
    {
        var rows = Rows(Open(""));

        Assert.Equal(3, rows.Count);
        // The label in the format of the settings, the series not being plain in a list (fonctionnel/presentation/libelle-d-un-album.md).
        var link = rows[0].QuerySelector($".intent-main a[href='{AppPaths.Album(OnEdition.Album.Id)}']")!;
        Assert.Equal("Les Bijoux de la Castafiore (Tintin - T. 21)", Text(link));
        // « T. » never leaves its number (visuel/listes/principes-communs.md, #822).
        Assert.Equal("T. 21", link.QuerySelector(".label-volume")!.TextContent);
        Assert.Equal("Possédé", Text(rows[0].QuerySelector(".intent-state")!));
        Assert.Equal("Intention", Text(rows[1].QuerySelector(".intent-state")!));
        Assert.Contains("14/03/2026", Text(rows[0].QuerySelector(".intent-created")!));
    }

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        Answer([OnAlbum], totalCount: 1);

        Assert.NotNull(Open("").Find(".intent-cover svg.cover-landscape"));
    }

    [Fact]
    public void Row_SaysWhatTheIntentTargets_TheWholeAlbumOrAnEditionNamedByItsLabel()
    {
        var rows = Rows(Open(""));

        Assert.Equal("Album toute édition", Text(rows[1].QuerySelector(".intent-target")!));
        // Its publisher, which leads to its site, announced as such to screen readers.
        Assert.Equal("Casterman, site externe (Petit format) [2013]", Text(rows[0].QuerySelector(".intent-target-detail")!));
    }

    [Fact]
    // The summary of the edition targeted, the same wherever an intent is presented
    // (fonctionnel/regles-metier/intention-d-acquisition.md); nothing under an intent on the album, or an edition with nothing to say.
    public void Row_OfAnEdition_GivesItsSummary()
    {
        var summaries = Rows(Open("")).Select(row => row.QuerySelector(".intent-target-sub") is { } sub ? Text(sub) : null);

        Assert.Equal(["Édition spéciale · Poche · Brochée · 64 pages", null, null], summaries);
    }

    [Fact]
    public void Row_OfAnEdition_LeadsToTheSiteOfItsPublisher_WhenItIsKnown()
    {
        var rows = Rows(Open(""));

        // The label of the edition is no link itself: its publisher leads to its site (fonctionnel/presentation/libelle-d-une-edition.md).
        var site = Assert.Single(rows[0].QuerySelectorAll(".intent-target a"));
        Assert.Equal("https://www.example.org/casterman", site.GetAttribute("href"));
        Assert.StartsWith("Casterman", Text(site));
        Assert.Empty(rows[2].QuerySelectorAll(".intent-target a"));
        Assert.Contains("13 Bulles", Text(rows[2].QuerySelector(".intent-target")!));
    }

    [Fact]
    public void Filters_AreThoseOfTheAlbums_WithoutThePossession_NorAnyActionOnTheRows()
    {
        var page = Open("filters=open");

        var labels = page.FindAll(".list-search-panel label").Select(Text).ToList();
        Assert.Contains("Série", labels);
        Assert.Contains("Genre", labels);
        Assert.DoesNotContain("Possession", labels);
        Assert.Empty(page.FindAll("select[name='state']"));
        // The consultation has no action on a row.
        Assert.Empty(page.FindAll(".intent-row button"));
        Assert.Equal(AppPaths.PurchaseIntents, page.Find("form.list-search").GetAttribute("action"));
    }

    [Fact]
    public void Filter_Chosen_IsAnActiveFilter_WhichTheNavigationAndThePagesKeep()
    {
        var seriesId = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
        _api.Answers["/catalog/purchase-intents"] = new PurchaseIntentCatalogList(
            Page([OnEdition], 120), NoFilters with { Series = new SeriesListItem(seriesId, "Tintin") });

        var page = Open($"seriesId={seriesId}");

        Assert.Contains("Série : Tintin", Text(page.Find(".active-filters")));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"{AppPaths.PurchaseIntents}?entry=B&seriesId={seriesId}");
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"{AppPaths.PurchaseIntents}?seriesId={seriesId}&page=2");
    }

    [Fact]
    public void Heading_GivesTheNumberOfAllTheIntents_WhateverTheCriteria()
    {
        Answer([OnEdition], totalCount: 1);

        var page = Open("q=bijoux");

        Assert.Equal("12", Text(page.Find(".list-heading-count")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("entry=B")]
    [InlineData("q=bijoux")]
    // No count, as in a list of the administration: its title gives the total of the collection, its pagination the number of
    // records of the list (#864).
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["Dans l'ordre des albums"], summary.Children.Select(Text));
    }

    [Fact]
    public void Navigation_AndPages_KeepTheSearch()
    {
        Answer([OnEdition], totalCount: 120);

        var page = Open("q=tintin");

        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"{AppPaths.PurchaseIntents}?q=tintin&entry=B");
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"{AppPaths.PurchaseIntents}?q=tintin&page=2");
    }

    [Theory]
    [InlineData("q=zorglub", "Aucune intention d'acquisition ne correspond à « zorglub ».", "Effacer la recherche", AppPaths.PurchaseIntents)]
    [InlineData("genreId=01900000-0000-7000-8000-0000000000a2", "Aucune intention d'acquisition ne correspond à ces critères.", "Effacer les filtres", AppPaths.PurchaseIntents)]
    [InlineData("entry=Q", "Aucune intention d'acquisition sous cette entrée.", "Toutes les intentions d'acquisition", AppPaths.PurchaseIntents)]
    public void EmptyList_SaysWhyAndOffersToClearWhatNarrowsIt(string criteria, string message, string action, string href)
    {
        Answer([], totalCount: 0);

        var empty = Open(criteria).Find(".empty-list");

        Assert.Contains(message, Text(empty));
        var link = Assert.Single(empty.QuerySelectorAll(".empty-list-actions a"));
        Assert.Equal((action, href), (Text(link), link.GetAttribute("href")));
    }

    [Fact]
    public void EmptyList_WithoutCriterion_SaysThatThereIsNoIntent_WithoutAction()
    {
        Answer([], totalCount: 0);

        var empty = Open("").Find(".empty-list");

        Assert.Contains("Aucune intention d'acquisition.", Text(empty));
        Assert.Empty(empty.QuerySelectorAll(".empty-list-actions a"));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/catalog/purchase-intents"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".intent-row"));
    }

    [Theory]
    [InlineData("", new[] { "purchase-intents" })]
    [InlineData("q=tintin", new[] { "purchase-intents.search", "purchase-intents" })]
    [InlineData("entry=B", new[] { "purchase-intents.initial", "purchase-intents" })]
    [InlineData("genreId=01900000-0000-7000-8000-0000000000a2", new[] { "purchase-intents.filter", "purchase-intents" })]
    [InlineData("page=2", new[] { "purchase-intents.page", "purchase-intents" })]
    public void Audience_TheActionOfItsCriteria_ThenTheScreen(string criteria, string[] functions)
    {
        Answer([OnEdition], totalCount: 120);

        Open(criteria, recorded: true);

        Assert.Equal(functions, _audience.Functions);
    }

    private IRenderedComponent<PurchaseIntentList> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.PurchaseIntents}?{criteria}");
        return Render<PurchaseIntentList>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private static IReadOnlyList<IElement> Rows(IRenderedComponent<PurchaseIntentList> page) => page.FindAll(".intent-row:not(.intent-row-head)");

    private void Answer(IReadOnlyList<PurchaseIntentListItem> items, int totalCount) =>
        _api.Answers["/catalog/purchase-intents"] = new PurchaseIntentCatalogList(Page(items, totalCount), NoFilters);

    private static Page<PurchaseIntentListItem> Page(IReadOnlyList<PurchaseIntentListItem> items, int totalCount) =>
        new(items, 1, ListQuery.PageSize, totalCount);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
