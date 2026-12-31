using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Components.Lists;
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
/// The list of the albums of the administration (visuel/liste-albums/contenu.md): its rows, its count, its filters, its
/// dialogs and its errors, told apart by role, link and text, never by appearance.
/// </summary>
public sealed class AdminAlbumsTests : BunitContext, IDisposable
{
    private static readonly Guid Series = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Genre = Guid.Parse("01900000-0000-7000-8000-0000000000a2");

    private static readonly AlbumAdminListItem Bijoux = new(
        new AlbumSummary(Guid.Parse("01900000-0000-7000-8000-000000000001"), "Les Bijoux de la Castafiore", Series, "Tintin",
            AlbumType.Regular, false, 21, null, null, true),
        new AlbumCover(Guid.Parse("01900000-0000-7000-8000-0000000000c1"), TestCovers.Palette),
        [new AuthorListItem(Guid.NewGuid(), "Remi", "Georges", "Hergé")],
        1963, null, 2, 1, AlbumCollectionState.InCollection, new DateTimeOffset(2026, 10, 12, 22, 30, 0, TimeSpan.Zero), 41);

    private static readonly AlbumAdminListItem Blacksad = new(
        new AlbumSummary(Guid.Parse("01900000-0000-7000-8000-000000000002"), null, Guid.NewGuid(), "Blacksad",
            AlbumType.Omnibus, false, null, 1, 5, false),
        TestCovers.LandscapeGeneric,
        [new AuthorListItem(Guid.NewGuid(), "Díaz Canales", "Juan", null), new AuthorListItem(Guid.NewGuid(), "Guarnido", "Juanjo", null)],
        2023, 10, 0, 1, AlbumCollectionState.PurchaseIntent, new DateTimeOffset(2026, 10, 8, 8, 0, 0, TimeSpan.Zero), 42);

    private static readonly AlbumAdminListItem Bleu = new(
        new AlbumSummary(Guid.Parse("01900000-0000-7000-8000-000000000003"), "Le Bleu est une couleur chaude", null, null,
            AlbumType.Regular, false, null, null, null, false),
        TestCovers.Generic, [], null, null, 0, 0, AlbumCollectionState.OutsideCollection, new DateTimeOffset(2026, 5, 14, 8, 0, 0, TimeSpan.Zero), 43);

    private static readonly AlbumListFilters NoFilters = new(null, null, null, null, null, null);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminAlbumsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddScoped<RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        // The choice of a record imports its script once rendered, which these tests do not exercise.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([Bijoux, Blacksad, Bleu], totalCount: 143);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void Heading_TheTitleTheNumberOfAlbumsAndTheCreation()
    {
        var page = Open("");

        Assert.Equal(["Administration", "Albums"], page.FindAll(".breadcrumb li").Select(item => item.TextContent.Trim()));
        Assert.Equal(("Albums", "2 847"), (page.Find("h1").FirstChild!.TextContent.Trim(), Text(page.Find(".list-heading-count"))));
        Assert.Equal(AppPaths.AdminNewAlbum, page.Find(".list-heading a.button").GetAttribute("href"));
    }

    [Fact]
    public void Header_NamesTheColumns_ThePossessionOfTheAlbum()
    {
        // « Collection » names the collection of a publisher only (fonctionnel/regles-metier/appartenance-a-la-collection.md, #425).
        Assert.Equal(
            ["Couverture", "Album", "Parution", "Éditions", "Possession", "Modifié", "Actions"],
            Open("").FindAll(".album-row-head [role='columnheader']").Select(Text));
    }

    [Fact]
    public void Rows_TheAlbumItsAuthorsItsPublicationItsEditionsAndWhereItStands()
    {
        var rows = Open("").FindAll(".album-row:not(.album-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            row.QuerySelector(".row-entry-detail") is { } authors ? Text(authors) : null,
            Text(row.QuerySelector(".album-date")!),
            Text(row.QuerySelector(".album-editions")!),
            Text(row.QuerySelector(".album-state")!)));

        Assert.Equal(
            [
                ("Les Bijoux de la Castafiore (Tintin - T. 21)", "Hergé", "1963", "2 éditions · 1 intention", "Possédé"),
                ("Blacksad - INT. [1 à 5]", "Juan Díaz Canales · Juanjo Guarnido", "oct. 2023", "1 intention", "Intention"),
                // No edition nor intent: a zero is not shown, but the dash of a missing data, said to a screen reader. No author:
                // nothing under the label, a column of a card (visuel/charte-graphique/convivialite-et-efficacite.md, #476).
                ("Le Bleu est une couleur chaude", null, "—Non renseignée", "—Aucune édition", "Catalogué"),
            ],
            rows);
    }

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        var landscapes = Open("").FindAll(".album-row .album-cover svg.cover").Select(cover => cover.ClassList.Contains("cover-landscape"));

        Assert.Equal([true, false], landscapes);
    }

    [Fact]
    public void Rows_MarkAnAlbumWithoutEditionNorIntent_ByThePresenceOfTheAttribute_TheirNumbersLeadingNowhere()
    {
        // A boolean attribute of Blazor has no value: present when true, absent when false, which the styles select on: on
        // two lines, a zero is withdrawn. The numbers are plain text, « Éditions » alone leading to the page (#822).
        var rows = Open("").FindAll(".album-row:not(.album-row-head)").Select(row => (
            row.QuerySelector(".album-editions")!.HasAttribute("data-zero"),
            row.QuerySelector(".album-editions a") is not null));

        Assert.Equal([(false, false), (false, false), (true, false)], rows);
    }

    [Fact]
    public void Rows_LeadToTheEditionTheEditionsAndTheConsultation_AndOpenTheirDialogsInTheList()
    {
        var row = Open("q=bijoux").FindAll(".album-row:not(.album-row-head)")[0];
        var id = Bijoux.Album.Id;

        // « Modifier » alone opens the record: the entry of the row is no link (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(["Modifier «\u00A0Les Bijoux de la Castafiore (Tintin - T. 21)\u00A0»"], row.QuerySelectorAll($"a[href='{AppPaths.AdminEditAlbum(id)}']").Select(link => link.GetAttribute("aria-label")));
        // « Modifier », then « Éditions », in the row itself (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(
            [
                ("Modifier «\u00A0Les Bijoux de la Castafiore (Tintin - T. 21)\u00A0»", AppPaths.AdminEditAlbum(id)),
                ("Éditions et intentions d'acquisition de «\u00A0Les Bijoux de la Castafiore (Tintin - T. 21)\u00A0»", AppPaths.AdminAlbumEditions(id)),
            ],
            row.QuerySelectorAll(".album-actions a.button").Select(link => (link.GetAttribute("aria-label"), link.GetAttribute("href"))));
        Assert.Equal(
            [
                ("Voir dans la consultation", AppPaths.Album(id)),
                ("Fusionner avec un autre album…", $"{AppPaths.AdminAlbums}?q=bijoux&merge={id}"),
                ("Supprimer…", $"{AppPaths.AdminAlbums}?q=bijoux&delete={id}"),
            ],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("entry=B")]
    [InlineData("q=tintin")]
    // No count, as in any list of the administration: its title gives the total of the collection, its pagination the
    // number of records of the list (#824).
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["Triés par titre, la série tenant lieu de titre aux albums qui n'en ont pas"], summary.Children.Select(Text));
    }

    // The entry of the navigation by initial is no criterion but a navigation (visuel/liste-albums/contenu.md): the form of
    // the search and of the filters keeps it, and says it is the form, which a link of the navigation is not.
    [Fact]
    public void Search_AFormThatLeadsToTheListKeepingItsEntryAndItsFilters()
    {
        var form = Open($"q=tintin&entry=T&genreId={Genre}&state=InCollection").Find("form.list-search");

        Assert.Equal(("get", AppPaths.AdminAlbums), (form.GetAttribute("method"), form.GetAttribute("action")));
        Assert.Equal("tintin", form.QuerySelector("input[name='q']")!.GetAttribute("value"));
        Assert.Equal(
            [("entry", "T"), ("form", "search"), ("genreId", Genre.ToString()), ("state", "InCollection")],
            form.QuerySelectorAll("input[type='hidden']").Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        var filters = form.QuerySelector("button[aria-controls]")!;
        Assert.Equal(("false", "open", "2"), (filters.GetAttribute("aria-expanded"), filters.GetAttribute("value"), Text(filters.QuerySelector(".list-search-count")!)));
    }

    // The cross of the field does what « Effacer la recherche » does: the list without its search, at its first page, its
    // entry and its filters kept; right after the field in the keyboard path, before the button of the filters, the search
    // for assistive technologies, which Enter submits, being out of it (visuel/liste-albums/controles.md).
    [Fact]
    public void Search_ItsCrossLeadsToTheListWithoutTheSearch_KeepingItsEntryAndFilters_RightAfterTheField()
    {
        var form = Open($"q=tintin&entry=T&genreId={Genre}&page=2").Find("form.list-search");

        var cross = form.QuerySelector(".list-search-field input[name='q'] + a.search-clear")!;
        Assert.Equal(("Effacer la recherche", $"{AppPaths.AdminAlbums}?entry=T&genreId={Genre}"), (Text(cross), cross.GetAttribute("href")));
        Assert.Equal(
            [("a", null), ("button", "-1"), ("button", null)],
            form.QuerySelectorAll(".list-search-bar a, .list-search-bar button").Select(control => (control.LocalName, control.GetAttribute("tabindex"))));
    }

    [Fact]
    public void Filters_Unfolded_TheFormKeepsTheEntry()
    {
        var form = Open("filters=open&entry=T").Find("form.list-search");

        Assert.Equal(
            [("entry", "T"), ("form", "search")],
            form.Children.Where(child => child.LocalName == "input").Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    [Fact]
    public void Search_UnderAllTheEntries_NeitherEntryNorMarker()
    {
        var form = Open("q=tintin").Find("form.list-search");

        Assert.Empty(form.QuerySelectorAll("input[type='hidden']"));
    }

    [Fact]
    public void Filters_UnfoldedAPanelOfTheirFields_TheRecordsChosenByTypingAndTheStateInAList()
    {
        _api.Answers["/admin/albums"] = new AlbumAdminList(
            Page([Bijoux], 1), NoFilters with { Genre = new GenreListItem(Genre, "Aventure") });

        var form = Open($"filters=open&genreId={Genre}&state=PurchaseIntent").Find("form.list-search");

        Assert.Equal("true", form.QuerySelector("button[aria-controls]")!.GetAttribute("aria-expanded"));
        Assert.Equal(
            ["Série", "Auteur", "Éditeur", "Collection", "Genre", "Univers", "Possession"],
            form.QuerySelectorAll(".list-filters label").Select(Text));
        Assert.Equal(
            ["seriesId", "authorId", "publisherId", "publisherCollectionId", "genreId", "universeId"],
            form.QuerySelectorAll(".list-filters input[type='hidden']").Select(input => input.GetAttribute("name")));
        Assert.Equal(Genre.ToString(), form.QuerySelector(".list-filters input[name='genreId']")!.GetAttribute("value"));
        Assert.Equal(
            [("", "Tous"), ("InCollection", "Possédé"), ("PurchaseIntent", "Intention"), ("OutsideCollection", "Catalogué")],
            form.QuerySelectorAll("select[name='state'] option").Select(option => (option.GetAttribute("value"), Text(option))));
        Assert.Equal("PurchaseIntent", form.QuerySelector("select[name='state'] option[selected]")!.GetAttribute("value"));
        Assert.Equal("Filtrer", Text(form.QuerySelector(".list-filters-foot button[type='submit']")!));
        // No note: the loupe of a field says it is chosen by typing, and what a filter keeps is a rule common to the application
        // (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Null(form.QuerySelector(".list-filters-foot p"));
    }

    [Fact]
    public void ActiveFilters_TagsThatLeadToTheListWithoutThem_ThenAllCleared()
    {
        _api.Answers["/admin/albums"] = new AlbumAdminList(
            Page([Bijoux], 1), NoFilters with { Genre = new GenreListItem(Genre, "Aventure") });

        var filters = Open($"q=tintin&genreId={Genre}&state=InCollection&page=2").Find(".active-filters");

        Assert.Equal(
            [
                ("Genre : Aventure", $"{AppPaths.AdminAlbums}?q=tintin&state=InCollection"),
                ("Possession : Possédé", $"{AppPaths.AdminAlbums}?q=tintin&genreId={Genre}"),
            ],
            filters.QuerySelectorAll(".tag").Select(tag => (Text(tag.QuerySelector("span")!), tag.QuerySelector("a")!.GetAttribute("href"))));
        Assert.Equal(("Tout effacer", $"{AppPaths.AdminAlbums}?q=tintin"), (Text(filters.Children[^1]), filters.Children[^1].GetAttribute("href")));
    }

    [Fact]
    public void Navigation_TheEntriesKeepTheSearchAndTheFilters_ThePagesKeepTheEntry()
    {
        var page = Open($"q=tintin&genreId={Genre}&entry=B");

        Assert.Equal(
            $"{AppPaths.AdminAlbums}?q=tintin&entry=C&genreId={Genre}",
            page.Find(".initial-navigation a[href*='entry=C']").GetAttribute("href"));
        Assert.Equal(
            $"{AppPaths.AdminAlbums}?q=tintin&entry=B&genreId={Genre}&page=2",
            page.Find(".pagination a[rel='next']").GetAttribute("href"));
    }

    [Fact]
    public void Empty_ASearchWithoutResult_SaysItAndOffersToClearItOrToCreateTheAlbum()
    {
        Answer([], totalCount: 0);

        var empty = Open("q=Zorglub").Find(".empty-list");

        Assert.Equal("Aucun album ne correspond à « Zorglub ».", Text(empty.QuerySelector("strong")!));
        Assert.Equal("La recherche porte sur le titre de l'album et sur celui de sa série, sans tenir compte des majuscules ni des accents.", Text(empty.QuerySelector("strong + span")!));
        Assert.Equal(
            [("Effacer la recherche", AppPaths.AdminAlbums), ("Créer l'album « Zorglub »", $"{AppPaths.AdminNewAlbum}?searched=Zorglub")],
            empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_UnderFilters_SaysItAndOffersToClearTheFiltersOnly_WithoutRecallingTheSearch()
    {
        Answer([], totalCount: 0);

        var empty = Open($"entry=B&genreId={Genre}").Find(".empty-list");

        Assert.Equal("Aucun album ne correspond à ces critères.", Text(empty.QuerySelector("strong")!));
        Assert.DoesNotContain(empty.Children, child => child.LocalName == "span" && !child.ClassList.Contains("empty-list-actions"));
        Assert.Equal([("Effacer les filtres", $"{AppPaths.AdminAlbums}?entry=B")], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_UnderAnEntryOnly_OffersAllTheAlbums()
    {
        Answer([], totalCount: 0);

        var empty = Open("entry=Q").Find(".empty-list");

        Assert.Equal("Aucun album sous cette entrée.", Text(empty.QuerySelector("strong")!));
        Assert.DoesNotContain(empty.Children, child => child.LocalName == "span" && !child.ClassList.Contains("empty-list-actions"));
        Assert.Equal([("Tous les albums", AppPaths.AdminAlbums)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_WithoutAnyCriterion_SaysThereIsNoAlbumYet_AndOffersToCreateOne_WithNothingToClear()
    {
        Answer([], totalCount: 0);

        var empty = Open("").Find(".empty-list");

        Assert.Equal("Aucun album n'est encore enregistré.", Text(empty.QuerySelector("strong")!));
        Assert.DoesNotContain(empty.Children, child => child.LocalName == "span" && !child.ClassList.Contains("empty-list-actions"));
        Assert.Equal([("Nouvel album", AppPaths.AdminNewAlbum)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Deletion_ADialogThatAnnouncesTheImpact_AndConfirmsWithTheVersionAndTheFingerprint()
    {
        var id = Bijoux.Album.Id;
        _api.Answers[$"/admin/albums/{id}/deletion-impact"] = new DeletionImpact(
            [], [new ImpactCount(EntityKind.Genre, 2)], [new ImpactCount(EntityKind.Edition, 2), new ImpactCount(EntityKind.EditionVisual, 9)], [], "f1");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(("Supprimer cet album ?", "Les Bijoux de la Castafiore (Tintin - T. 21)"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La suppression est définitive.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Contains("2 éditions et 9 visuels", Text(dialog.QuerySelector(".deletion-impact")!));
        Assert.Equal(AppPaths.AdminAlbums, dialog.QuerySelector("[data-dialog-close]")!.GetAttribute("href"));
        var form = dialog.QuerySelector("form[method='post']")!;
        Assert.Equal(
            [("Version", "41"), ("Fingerprint", "f1")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        Assert.Equal("Supprimer définitivement", Text(form.QuerySelector("button[type='submit']")!));
    }

    [Fact]
    public void Deletion_Refused_SaysWhatBlocksItAndWhatToDo_WithoutAnyOtherButtonThanClose()
    {
        var id = Bleu.Album.Id;
        _api.Answers[$"/admin/albums/{id}/deletion-impact"] = new DeletionImpact([new ImpactCount(EntityKind.SavedSearch, 1)], [], [], [], "f2");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal("Suppression impossible", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("L'album est encore désigné par :", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["1 recherche enregistrée : retirez l'album de ses critères."], dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
        Assert.Equal(["Fermer"], dialog.QuerySelectorAll(".dialog-actions .button").Select(Text));
    }

    // fonctionnel/regles-metier/fusion-des-fiches.md, fiches pressenties: before any search, the dialog proposes the records the
    // API finds resembling the record, as the dialog of every list does (pinned by AdminGenresTests).
    [Fact]
    public void Merge_BeforeAnySearch_ProposesTheRecordsThatResembleIt()
    {
        var path = $"/admin/albums?resembling={Bijoux.Album.Id}&pageSize={MergeDialog.SuggestionCount}";
        _api.Answers[path] = new AlbumAdminList(Page([Blacksad], 1), NoFilters);

        var dialog = Open($"merge={Bijoux.Album.Id}").Find("dialog");

        Assert.Equal("Albums pressentis", Text(dialog.QuerySelector(".merge-suggestions")!));
        Assert.Equal(["Blacksad - INT. [1 à 5]"], dialog.QuerySelectorAll(".merge-candidate strong").Select(Text));
        // The instruction of the search alone: « Continuer » says there is a next step (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Equal(["Ou recherchez l'autre album par son titre ou par celui de sa série."], dialog.QuerySelectorAll(".dialog-note").Select(Text));
        Assert.Contains(_api.Requested, requested => requested == path);
        Assert.Equal("true", dialog.QuerySelector("#album-merge-continue input[name='suggested']")!.GetAttribute("value"));
    }
    [Fact]
    public void Merge_ADialogThatSearchesTheOtherAlbum_AndContinuesWithTheOneChosen()
    {
        var page = Open($"merge={Bijoux.Album.Id}&mergeQ=bl");
        var dialog = page.Find("dialog");

        Assert.Equal("Fusionner deux albums", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal(
            [
                ("Blacksad - INT. [1 à 5]", "Juan Díaz Canales · Juanjo Guarnido · octobre 2023 · 1 intention"),
                ("Le Bleu est une couleur chaude", "Aucune édition"),
            ],
            dialog.QuerySelectorAll(".merge-candidate").Select(c => (Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!))));
        Assert.Equal(Blacksad.Album.Id.ToString(), dialog.QuerySelector("input[name='other'][checked]")!.GetAttribute("value"));
        var next = dialog.QuerySelector("#album-merge-continue")!;
        Assert.Equal(AppPaths.AdminMergeAlbums, next.GetAttribute("action"));
        Assert.Equal(Bijoux.Album.Id.ToString(), next.QuerySelector("input[name='album']")!.GetAttribute("value"));
        Assert.Contains(_api.Requested, path => path == "/admin/albums?q=bl&pageSize=11");
    }

    [Theory]
    [InlineData(120, $"q=tintin&page=3")]
    [InlineData(50, "q=tintin")]
    public void Page_BeyondTheLastOne_LeadsToTheLastPage_KeepingTheCriteria(int totalCount, string lastPage)
    {
        // e.g. the page of its only album, once deleted: its albums are on the pages before it, never an empty list.
        _api.Answers["/admin/albums"] = new AlbumAdminList(new Page<AlbumAdminListItem>([], 4, AlbumListQuery.PageSize, totalCount), NoFilters);

        Open("q=tintin&page=4");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?{lastPage}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/albums"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".album-row"));
    }

    [Fact]
    public void Audience_TheActionOfItsCriteria_ThenTheScreen()
    {
        Open("q=tintin&entry=T", recorded: true);

        // The action of the list first, which displays the screen.
        Assert.Equal(["admin.albums.initial", "admin.albums"], _audience.Functions);
    }

    // Back from the saving of an album (visuel/listes/principes-communs.md, fiche enregistrée): browsed by initial, the list
    // stays so, under the entry of the album as saved, on the page that shows it.
    [Fact]
    public void Saved_InAListBrowsedByInitial_LeadsUnderTheEntryOfTheAlbum_OnItsPage()
    {
        _api.Answers[$"/admin/albums/{Bleu.Album.Id}/list-position"] = new ListPosition("B", 3);

        Open($"entry=T&saved={Bleu.Album.Id}");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?entry=B&page=3&saved={Bleu.Album.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains($"/admin/albums/{Bleu.Album.Id}/list-position?underEntry=true&pageSize=50", _api.Requested);
    }

    [Fact]
    public void Saved_OnItsPlace_SignalsTheRowOfTheAlbum_AndItAlone()
    {
        _api.Answers[$"/admin/albums/{Bijoux.Album.Id}/list-position"] = new ListPosition("B", 1);

        var page = Open($"entry=B&saved={Bijoux.Album.Id}");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?entry=B&saved={Bijoux.Album.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        var mark = Assert.Single(page.FindAll(".saved-mark"));
        Assert.Equal("Enregistré", Text(mark));
        // After the name, apart from it, as screen readers read it.
        var entry = mark.Closest(".row-entry")!.TextContent;
        Assert.StartsWith("Les Bijoux de la Castafiore", entry);
        Assert.Matches(@"\S Enregistré$", entry);
        // No link of the list carries the album saved further.
        Assert.DoesNotContain(page.FindAll("a[href]"), link => link.GetAttribute("href")!.Contains("saved=", StringComparison.Ordinal));
    }

    [Fact]
    public void Saved_InANarrowedList_KeepsItsCriteriaAndItsPage_AndSignalsTheRowShown()
    {
        var page = Open($"q=b&page=2&saved={Blacksad.Album.Id}");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?q=b&page=2&saved={Blacksad.Album.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.DoesNotContain(_api.Requested, path => path.Contains("list-position", StringComparison.Ordinal));
        Assert.Contains("Blacksad", Text(Assert.Single(page.FindAll(".saved-mark")).Closest("[role='row']")!));
    }

    [Fact]
    public void Saved_ThatNoLongerExists_LeavesTheListAsAsked_WithoutSignal()
    {
        _api.Failures[$"/admin/albums/{Guid.Empty}/list-position"] = HttpStatusCode.NotFound;

        var page = Open($"entry=T&saved={Guid.Empty}");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?entry=T&saved={Guid.Empty}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Empty(page.FindAll(".saved-mark"));
        Assert.NotEmpty(page.FindAll(".album-row:not(.album-row-head)"));
    }

    // The return to the list after a saving is no action of the list (choix-implementation/mesure-audience/releve-par-le-frontend.md).
    [Fact]
    public void Audience_BackFromASaving_TheScreenOnly()
    {
        _api.Answers[$"/admin/albums/{Bijoux.Album.Id}/list-position"] = new ListPosition("B", 2);

        Open($"entry=B&page=2&saved={Bijoux.Album.Id}", recorded: true);

        Assert.Equal(["admin.albums"], _audience.Functions);
    }

    private IRenderedComponent<AdminAlbums> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminAlbums}?{criteria}");
        return Render<AdminAlbums>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<AlbumAdminListItem> items, int totalCount) =>
        _api.Answers["/admin/albums"] = new AlbumAdminList(Page(items, totalCount), NoFilters);

    private static Page<AlbumAdminListItem> Page(IReadOnlyList<AlbumAdminListItem> items, int totalCount) =>
        new(items, 1, AlbumListQuery.PageSize, totalCount);

    [Fact]
    // The way to the editions and intents of an album has the icon of the editions wherever it is (visuel/listes/principes-communs.md,
    // Actions, #474).
    public void Rows_LeadToTheEditionsOfTheAlbum_WithTheIconOfTheEditions()
    {
        var row = Open("q=bijoux").FindAll(".album-row:not(.album-row-head)")[0];

        var button = row.QuerySelector($".album-actions a.button[href='{AppPaths.AdminAlbumEditions(Bijoux.Album.Id)}']")!;
        Assert.Equal(
            Render<Icon>(parameters => parameters.Add(p => p.Name, IconName.Edition)).Find("path").GetAttribute("d"),
            button.QuerySelector("svg.icon path")!.GetAttribute("d"));
    }

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
