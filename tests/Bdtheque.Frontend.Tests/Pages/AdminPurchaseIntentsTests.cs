using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Components.Presentation;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The list of the purchase intents of the administration (visuel/listes/liste-par-liste.md): its heading without creation, its
/// filters, those of the public list, its rows and what each intent targets, its actions, its removal dialog and its errors,
/// told apart by role, link and text, never by appearance. What it shares with the list of the albums (search, page beyond the last) is pinned by AdminAlbumsTests.
/// </summary>
public sealed class AdminPurchaseIntentsTests : BunitContext, IDisposable
{
    private static readonly AlbumCover Cover = new(Guid.Parse("01900000-0000-7000-8000-0000000000c1"), TestCovers.Palette);

    private static readonly AlbumSummary Blacksad = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a1"), null, Guid.NewGuid(), "Blacksad", AlbumType.Omnibus, false, null, 1, 5, false);

    private static readonly AlbumSummary Castafiore = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a2"), "Les Bijoux de la Castafiore", Guid.NewGuid(), "Tintin", AlbumType.Regular, false, 21,
        null, null, true);

    private static readonly AlbumSummary Longway = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a3"), null, Guid.NewGuid(), "Buddy Longway", AlbumType.Regular, false, 2, null, null, false);

    // On the whole album, which has no edition.
    private static readonly PurchaseIntentAdminListItem OnAlbum = new(
        Guid.Parse("01900000-0000-7000-8000-000000000001"), Blacksad, AlbumCollectionState.PurchaseIntent, null, null, TestCovers.Generic, true,
        new DateTimeOffset(2026, 10, 8, 8, 0, 0, TimeSpan.Zero), 41);

    // On an edition of an album of the collection, which has another one.
    private static readonly PurchaseIntentAdminListItem OnEdition = new(
        Guid.Parse("01900000-0000-7000-8000-000000000002"), Castafiore, AlbumCollectionState.InCollection,
        new EditionSummary(Guid.Parse("01900000-0000-7000-8000-0000000000e2"), Guid.NewGuid(), "Casterman", Guid.NewGuid(), "Fac-similé", 2013, null),
        new EditionTraits(EditionCategory.SpecialEdition, EditionFormat.Standard, BindingType.Hardcover, null, null, 62, false), Cover, false, new DateTimeOffset(2026, 10, 8, 9, 0, 0, TimeSpan.Zero), 42);

    // On the only edition of its album.
    private static readonly PurchaseIntentAdminListItem OnOnlyEdition = new(
        Guid.Parse("01900000-0000-7000-8000-000000000003"), Longway, AlbumCollectionState.PurchaseIntent,
        new EditionSummary(Guid.Parse("01900000-0000-7000-8000-0000000000e3"), Guid.NewGuid(), "Dupuis", null, null, 1974, null),
        new EditionTraits(null, null, null, null, null, null, true), TestCovers.LandscapeGeneric, true, new DateTimeOffset(2026, 10, 9, 8, 0, 0, TimeSpan.Zero), 43);

    private static readonly Guid Genre = Guid.Parse("01900000-0000-7000-8000-0000000000f1");

    private static readonly AlbumListFilters NoFilters = new(null, null, null, null, null, null);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminPurchaseIntentsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        Services.AddScoped<Components.Controls.RecordSearch>();
        // The choice of a record of the filters imports its script, which these tests do not exercise.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([OnAlbum, OnEdition, OnOnlyEdition], totalCount: 18);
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

    [Fact]
    public void Heading_TheTitleTheNumberOfIntents_AndWhereAnIntentIsSetInsteadOfACreation()
    {
        var heading = Open("").Find(".list-heading");

        Assert.Equal(["Administration", "Intentions d'acquisition"], heading.QuerySelectorAll(".breadcrumb li").Select(Text));
        Assert.Equal(("Intentions d'acquisition", "18"), (heading.QuerySelector("h1")!.FirstChild!.TextContent.Trim(), Text(heading.QuerySelector(".list-heading-count")!)));
        Assert.Empty(heading.QuerySelectorAll("a.button"));
        Assert.Equal(
            "Une intention se pose depuis la page des éditions et intentions d'acquisition de son album.",
            Text(heading.QuerySelector(".list-heading-note")!));
    }

    [Fact]
    // The block of the list bears the mention of its set on the home of the administration, the intents being no records of
    // their own (visuel/listes/declinaison-par-theme.md, #474).
    public void Block_BearsTheMentionOfTheAcquisitions()
    {
        Assert.Equal("Acquisitions", Text(Open("").Find(".block-kicker")));
    }

    [Fact]
    // Wherever it is, the way to the editions and intents of an album has the icon of the editions (visuel/listes/principes-communs.md,
    // Actions, #474), never that of the album, which the tag of an intent on the whole album has.
    public void Menu_LeadsToTheEditionsOfTheAlbum_WithTheIconOfTheEditions()
    {
        var item = Open("").Find($".intent-actions a.menu-item[href='{AppPaths.AdminAlbumEditions(Blacksad.Id)}']");

        Assert.Equal(IconPath(IconName.Edition), item.QuerySelector("svg.icon path")!.GetAttribute("d"));
    }

    [Fact]
    public void Search_OnTheTitleOfTheAlbumOrOfItsSeries_WithItsFiltersFolded()
    {
        var form = Open("").Find("form.list-search");

        Assert.Equal("Album, série ou ISBN…", form.QuerySelector("input[type='search']")!.GetAttribute("placeholder"));
        Assert.Equal("false", form.QuerySelector("button[aria-controls]")!.GetAttribute("aria-expanded"));
    }

    [Fact]
    // The filters of the public list of the intents, those of the list of the albums applied to the album of each intent,
    // without the possession (visuel/listes/liste-par-liste.md, #713).
    public void Filters_UnfoldedThoseOfTheAlbums_WithoutThePossession()
    {
        AnswerFiltered(NoFilters with { Genre = new GenreListItem(Genre, "Aventure") });

        var form = Open($"filters=open&genreId={Genre}").Find("form.list-search");

        Assert.Equal("true", form.QuerySelector("button[aria-controls]")!.GetAttribute("aria-expanded"));
        Assert.Equal(["Série", "Auteur", "Éditeur", "Collection", "Genre", "Univers"], form.QuerySelectorAll(".list-filters label").Select(Text));
        Assert.Equal(
            ["seriesId", "authorId", "publisherId", "publisherCollectionId", "genreId", "universeId"],
            form.QuerySelectorAll(".list-filters input[type='hidden']").Select(input => input.GetAttribute("name")));
        Assert.Equal(Genre.ToString(), form.QuerySelector(".list-filters input[name='genreId']")!.GetAttribute("value"));
        Assert.Empty(form.QuerySelectorAll("select[name='state']"));
    }

    [Fact]
    public void ActiveFilters_TagsThatLeadToTheListWithoutThem()
    {
        AnswerFiltered(NoFilters with { Genre = new GenreListItem(Genre, "Aventure") });

        var filters = Open($"q=bla&genreId={Genre}").Find(".active-filters");

        Assert.Equal(
            [("Genre : Aventure", $"{AppPaths.AdminPurchaseIntents}?q=bla")],
            filters.QuerySelectorAll(".tag").Select(tag => (Text(tag.QuerySelector("span")!), tag.QuerySelector("a")!.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_UnderFilters_SaysItAndOffersToClearThem()
    {
        Answer([], totalCount: 0);

        var empty = Open($"entry=B&genreId={Genre}").Find(".empty-list");

        Assert.Equal("Aucune intention d'acquisition ne correspond à ces critères.", Text(empty.QuerySelector("strong")!));
        Assert.Equal([("Effacer les filtres", $"{AppPaths.AdminPurchaseIntents}?entry=B")], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Audience_TheFilters_ThenTheScreen()
    {
        Open($"genreId={Genre}", recorded: true);

        Assert.Equal(["admin.purchase-intents.filter", "admin.purchase-intents"], _audience.Functions);
    }

    [Fact]
    public void Header_NamesTheColumns_ThePossessionOfTheAlbum()
    {
        // « Collection » names the collection of a publisher only (fonctionnel/regles-metier/appartenance-a-la-collection.md, #425).
        Assert.Equal("Possession", Text(Open("").Find(".intent-row-head .intent-collection")));
    }

    [Fact]
    // What an intent targets is told apart at first glance: the whole album, any edition doing, or one edition, named. Its album is
    // in the collection or wished for, never outside it (fonctionnel/regles-metier/appartenance-a-la-collection.md#états-dun-album).
    public void Rows_TheAlbumWhatTheIntentTargetsItsMembershipAndItsDate()
    {
        var rows = Open("").FindAll(".intent-row:not(.intent-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            Text(row.QuerySelector(".intent-target .tag")!),
            Text(row.QuerySelector(".intent-target-detail")!),
            Text(row.QuerySelector(".intent-collection")!),
            Text(row.QuerySelector(".intent-created")!)));

        Assert.Equal(
            [
                ("Blacksad - INT. [1 à 5]", "Album", "toute édition", "Intention", "Posée le 08/10/2026"),
                ("Les Bijoux de la Castafiore (Tintin - T. 21)", "Édition", "Casterman (Fac-similé) [2013]", "Possédé", "Posée le 08/10/2026"),
                ("Buddy Longway - T. 2", "Édition", "Dupuis [1974]", "Intention", "Posée le 09/10/2026"),
            ],
            rows);
    }

    [Fact]
    // The summary of the edition targeted, the same wherever an intent is presented
    // (fonctionnel/regles-metier/intention-d-acquisition.md); nothing under an intent on the album, or an edition with nothing to say.
    public void Rows_TheSummaryOfTheEditionTargeted()
    {
        var summaries = Open("").FindAll(".intent-row:not(.intent-row-head)")
            .Select(row => row.QuerySelector(".intent-target-sub") is { } sub ? Text(sub) : null);

        Assert.Equal([null, "Édition spéciale · Normal (A4) · Cartonnée · 62 pages · Noir et blanc", null], summaries);
    }

    [Fact]
    public void Rows_TheCoverOfTheAlbum_OrTheGenericVisual()
    {
        var covers = Open("").FindAll(".intent-row:not(.intent-row-head) .intent-cover .cover");

        Assert.Equal([null, VisualMediaRoutes.Display(Cover.VisualId!.Value), null], covers.Select(cover => cover.GetAttribute("src")));
    }

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        var landscapes = Open("").FindAll(".intent-row .intent-cover svg.cover").Select(cover => cover.ClassList.Contains("cover-landscape"));

        Assert.Equal([false, true], landscapes);
    }

    [Fact]
    public void Rows_ConfirmThePurchase_AndOfferTheEditionsOfTheAlbumTheConversionAndTheRemoval()
    {
        var rows = Open("q=Bla").FindAll(".intent-row:not(.intent-row-head)");
        var id = OnAlbum.Id;

        // The menu alone leads to the editions and intents of the album: the entry of the row is no link
        // (visuel/listes/principes-communs.md, Entrée en texte simple).
        Assert.Equal(
            ["Éditions et intentions d'acquisition"],
            rows[0].QuerySelectorAll($"a[href='{AppPaths.AdminAlbumEditions(Blacksad.Id)}']").Select(Text));
        var confirm = rows[0].QuerySelector(".intent-actions a.button")!;
        Assert.Equal(
            ("Confirmer", "Confirmer l'acquisition : « Blacksad - INT. [1 à 5] »", AppPaths.AdminConfirmPurchase(Blacksad.Id, id)),
            (Text(confirm), Normalized(confirm.GetAttribute("aria-label")!), confirm.GetAttribute("href")));
        // The text alone would read as confirming the intent: its full name is told on hover too (#534).
        Assert.Equal(confirm.GetAttribute("aria-label"), confirm.GetAttribute("title"));
        Assert.Equal(
            [
                ("Éditions et intentions d'acquisition", AppPaths.AdminAlbumEditions(Blacksad.Id)),
                // Asked from this list, the conversion leads back to it (decision of the user, #612).
                ("Viser plutôt une édition…", AppPaths.AdminConvertPurchaseIntentToEditionFromIntents(Blacksad.Id, id)),
                ("Retirer l'intention…", $"{AppPaths.AdminPurchaseIntents}?q=Bla&delete={id}"),
            ],
            Items(rows[0]));
        // An intent on an edition turns into one on the album only when that edition is the only one of its album.
        Assert.DoesNotContain(Items(rows[1]), item => item.Text.StartsWith("Viser", StringComparison.Ordinal));
        // One on the only edition of its album, by a dialog of the list, the conversion deleting the edition.
        Assert.Contains(("Viser plutôt l'album…", $"{AppPaths.AdminPurchaseIntents}?q=Bla&to-album={OnOnlyEdition.Id}"), Items(rows[2]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("entry=B")]
    [InlineData("q=Bla")]
    // No count, as in any list of the administration: its title gives the total of the collection, its pagination the
    // number of records of the list (#824).
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["Dans l'ordre des albums"], summary.Children.Select(Text));
    }

    [Fact]
    public void Empty_ASearchWithoutResult_SaysItAndOffersToClearIt()
    {
        Answer([], totalCount: 0);

        var empty = Open("q=Zorglub").Find(".empty-list");

        Assert.Equal("Aucune intention d'acquisition ne correspond à « Zorglub ».", Text(empty.QuerySelector("strong")!));
        Assert.Equal("La recherche porte sur le titre de l'album, sur celui de sa série et sur l'ISBN de l'édition visée, sans tenir compte des majuscules ni des accents.", Text(empty.QuerySelector("strong + span")!));
        Assert.Equal([("Effacer la recherche", AppPaths.AdminPurchaseIntents)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_WithoutAnyIntent_SaysWhereAnIntentIsSet()
    {
        Answer([], totalCount: 0);

        var empty = Open("").Find(".empty-list");

        Assert.Equal("Aucune intention d'acquisition.", Text(empty.QuerySelector("strong")!));
        Assert.Empty(empty.QuerySelectorAll("a"));
    }

    [Fact]
    public void Removal_ADialogThatAnnouncesTheVisualsOfTheEditionTargeted_AndConfirmsWithTheVersionOfTheAlbum()
    {
        var id = OnOnlyEdition.Id;
        _api.Answers[$"/admin/albums/{Longway.Id}/purchase-intents/{id}/deletion-impact"] = new DeletionImpact(
            [], [], [new ImpactCount(EntityKind.EditionVisual, 1)], [], "f1");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(("Retirer cette intention d'acquisition ?", "Buddy Longway - T. 2 · Dupuis [1974]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("Le retrait est définitif.", Text(dialog.QuerySelector(".dialog-body > p")!));
        // The edition targeted goes with its intent without being counted, the intent removed standing for it: only its visuals
        // are (fonctionnel/regles-metier/suppression-des-entites.md).
        Assert.Equal(["Suppression aussi de 1 visuel"], dialog.QuerySelectorAll(".deletion-impact li").Select(Text));
        var form = dialog.QuerySelector("form[method='post']")!;
        // The verb of the question, not that of a deletion, which would let believe that the album goes (#868).
        Assert.Equal("Retirer définitivement", Text(form.QuerySelector("button[type='submit']")!));
        Assert.Equal(
            [("Version", "43"), ("Fingerprint", "f1")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    [Fact]
    public void Removal_OfAnIntentOnTheAlbum_TakesNothingElse()
    {
        _api.Answers[$"/admin/albums/{Blacksad.Id}/purchase-intents/{OnAlbum.Id}/deletion-impact"] = new DeletionImpact([], [], [], [], "f2");

        var dialog = Open($"delete={OnAlbum.Id}").Find("dialog");

        Assert.Equal("Blacksad - INT. [1 à 5]", Text(dialog.QuerySelector(".dialog-subject")!));
        Assert.Equal("Aucune autre fiche n'est concernée.", Text(dialog.QuerySelector(".deletion-impact p")!));
    }

    [Fact]
    public void Removal_RefusedWhileASavedSearchDesignatesTheIntent_SaysWhatToDo()
    {
        _api.Answers[$"/admin/albums/{Castafiore.Id}/purchase-intents/{OnEdition.Id}/deletion-impact"] = new DeletionImpact(
            [new ImpactCount(EntityKind.SavedSearch, 1)], [], [], [], "f3");

        var dialog = Open($"delete={OnEdition.Id}").Find("dialog");

        Assert.Equal("Retrait impossible", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("L'intention est encore désignée par :", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["1 recherche enregistrée : retirez l'intention de ses critères."], dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
    }

    [Fact]
    public void ConversionToAlbum_ADialogThatSaysTheEditionTargetedIsDeleted_WithTheImpactOfTheRemoval_AndTheVersionOfTheAlbum()
    {
        var id = OnOnlyEdition.Id;
        _api.Answers[$"/admin/albums/{Longway.Id}/purchase-intents/{id}/deletion-impact"] = new DeletionImpact(
            [], [], [new ImpactCount(EntityKind.EditionVisual, 1)], [], "f1");

        var dialog = Open($"to-album={id}", recorded: true).Find("dialog");

        Assert.Equal(("Viser plutôt l'album ?", "Buddy Longway - T. 2 · Dupuis [1974]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La conversion est définitive : l'édition visée est supprimée.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["Suppression aussi de 1 visuel"], dialog.QuerySelectorAll(".deletion-impact li").Select(Text));
        var form = dialog.QuerySelector("form[method='post']")!;
        Assert.Equal("Viser l'album", Text(form.QuerySelector("button[type='submit']")!));
        Assert.Equal(
            [("Version", "43"), ("Fingerprint", "f1")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        Assert.Equal(["admin.purchase-intents.conversion", "admin.purchase-intents"], _audience.Functions);
    }

    [Fact]
    public void ConversionToAlbum_OfAnIntentTheListDoesNotOfferToConvert_OpensNoDialog()
    {
        // Another edition of its album is targeted: an address written by hand opens nothing.
        Assert.Empty(Open($"to-album={OnEdition.Id}").FindAll("dialog"));
    }

    [Fact]
    public void ConversionToAlbum_RefusedWhileASavedSearchDesignatesTheEdition_SaysWhatToDo()
    {
        _api.Answers[$"/admin/albums/{Longway.Id}/purchase-intents/{OnOnlyEdition.Id}/deletion-impact"] = new DeletionImpact(
            [new ImpactCount(EntityKind.SavedSearch, 1)], [], [], [], "f3");

        var dialog = Open($"to-album={OnOnlyEdition.Id}").Find("dialog");

        Assert.Equal("Conversion impossible", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("L'édition visée est encore désignée par :", Text(dialog.QuerySelector(".dialog-body > p")!));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/purchase-intents"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".intent-row"));
    }

    [Fact]
    public void Audience_TheActionOfItsCriteria_ThenTheScreen()
    {
        Open("q=Bla", recorded: true);

        // The action of the list first, which displays the screen.
        Assert.Equal(["admin.purchase-intents.search", "admin.purchase-intents"], _audience.Functions);
    }

    [Fact]
    public void Navigation_ByInitial_KeepsTheSearch_ReturnsToTheFirstPage_AndMarksTheCurrentEntry()
    {
        var page = Open("q=Bla&entry=B&page=2");

        Assert.Equal($"{AppPaths.AdminPurchaseIntents}?q=Bla&entry=C", page.Find(".initial-navigation a[href*='entry=C']").GetAttribute("href"));
        Assert.Equal($"{AppPaths.AdminPurchaseIntents}?q=Bla", page.Find(".initial-navigation a:first-child").GetAttribute("href"));
        Assert.Equal("B", Text(page.Find(".initial-navigation a[aria-current='page']")));
    }

    [Fact]
    public void Empty_AnEntryWithoutResult_OffersTheWholeList()
    {
        Answer([], totalCount: 0);

        var empty = Open("entry=X").Find(".empty-list");

        Assert.Equal("Aucune intention d'acquisition sous cette entrée.", Text(empty.QuerySelector("strong")!));
        Assert.Equal([("Toutes les intentions d'acquisition", AppPaths.AdminPurchaseIntents)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Audience_TheNavigationByInitial_ThenTheScreen()
    {
        Open("q=Bla&entry=B", recorded: true);

        Assert.Equal(["admin.purchase-intents.initial", "admin.purchase-intents"], _audience.Functions);
    }

    private IRenderedComponent<AdminPurchaseIntents> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminPurchaseIntents}?{criteria}");
        return Render<AdminPurchaseIntents>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<PurchaseIntentAdminListItem> items, int totalCount) =>
        _api.Answers["/admin/purchase-intents"] = new PurchaseIntentAdminList(
            new Page<PurchaseIntentAdminListItem>(items, 1, AdminListQuery.PageSize, totalCount), NoFilters);

    private void AnswerFiltered(AlbumListFilters filters) =>
        _api.Answers["/admin/purchase-intents"] = new PurchaseIntentAdminList(
            new Page<PurchaseIntentAdminListItem>([OnAlbum, OnEdition, OnOnlyEdition], 1, AdminListQuery.PageSize, 18), filters);

    private static List<(string Text, string? Href)> Items(IElement row) =>
        [.. row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href")))];

    private string? IconPath(IconName name) => Render<Icon>(parameters => parameters.Add(p => p.Name, name)).Find("path").GetAttribute("d");

    private static string Text(IElement element) => Normalized(element.TextContent);

    // The non-breaking spaces of a label as plain ones.
    private static string Normalized(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
