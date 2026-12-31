using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Frontend.Components.Lists;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The list of the genres of the administration (visuel/listes/liste-par-liste.md): its rows, its count, its search, a genre
/// changed in its row and a new one added in a frame above the list (visuel/listes/saisie-selon-l-entite.md), its dialogs and
/// its errors, told apart by role, link and text, never by appearance. What it shares with the list of the publishers
/// (dialogs, empty list, errors of the list) is pinned by AdminPublishersTests.
/// </summary>
public sealed class AdminGenresTests : BunitContext, IDisposable
{
    private static readonly GenreAdminListItem Adventure = new(
        Guid.Parse("01900000-0000-7000-8000-000000000001"), "Aventure", 612, 118, new DateTimeOffset(2026, 1, 12, 8, 0, 0, TimeSpan.Zero), 41);

    private static readonly GenreAdminListItem Biography = new(
        Guid.Parse("01900000-0000-7000-8000-000000000002"), "Biographie", 37, 0, new DateTimeOffset(2026, 2, 2, 8, 0, 0, TimeSpan.Zero), 42);

    private static readonly GenreAdminListItem Western = new(
        Guid.Parse("01900000-0000-7000-8000-000000000003"), "Western", 0, 0, new DateTimeOffset(2026, 10, 8, 8, 0, 0, TimeSpan.Zero), 43);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminGenresTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([Adventure, Biography, Western], totalCount: 3);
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
    public void Heading_TheTitleTheNumberOfGenresAndTheFrameOfANewOne()
    {
        var page = Open("q=a");

        Assert.Equal(["Administration", "Genres"], page.FindAll(".breadcrumb li").Select(item => item.TextContent.Trim()));
        Assert.Equal(("Genres", "24"), (page.Find("h1").FirstChild!.TextContent.Trim(), Text(page.Find(".list-heading-count"))));
        // « Nouveau genre » opens the frame above the list, which keeps its search.
        Assert.Equal(("Nouveau genre", $"{AppPaths.AdminGenres}?q=a&new=open"),
            (Text(page.Find(".list-heading a.button")), page.Find(".list-heading a.button").GetAttribute("href")));
        Assert.Equal("Référentiel", Text(page.Find(".block-kicker")));
    }

    [Fact]
    public void Rows_TheLabelAndItsWorks_InASingleColumn()
    {
        var page = Open("");
        var rows = page.FindAll(".genre-row:not(.genre-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            Text(row.QuerySelector(".genre-works")!),
            row.QuerySelector(".genre-works")!.HasAttribute("data-zero")));

        // Each number followed by what it counts, the series before the albums (fonctionnel/presentation/ordre-des-types-de-fiche.md);
        // a zero is left out beside the other, and takes alone the dash of a missing data, said to a screen reader, which the
        // styles withdraw on two lines (visuel/listes/liste-par-liste.md).
        Assert.Equal([("Aventure", "118 séries · 612 albums", false), ("Biographie", "37 albums", false), ("Western", "—Ni série ni album", true)], rows);
        Assert.Equal("Œuvres", Text(page.Find(".genre-row-head .genre-works")));
    }

    [Fact]
    public void Rows_ChangeTheGenreInTheList_AndOpenTheirDialogsThere()
    {
        var row = Open("q=a").FindAll(".genre-row:not(.genre-row-head)")[0];
        var id = Adventure.Id;

        var edit = row.QuerySelector(".genre-actions a.button")!;
        Assert.Equal(($"{AppPaths.AdminGenres}?q=a&edit={id}", "Modifier «\u00A0Aventure\u00A0»"), (edit.GetAttribute("href"), edit.GetAttribute("aria-label")));
        // « Modifier » alone opens the record: the entry of the row is no link (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(["Modifier «\u00A0Aventure\u00A0»"], row.QuerySelectorAll($"a[href='{AppPaths.AdminGenres}?q=a&edit={id}']").Select(link => link.GetAttribute("aria-label")));
        Assert.Equal(
            [
                ("Voir ses albums dans la consultation", AppPaths.AlbumsOfGenre(id)),
                ("Fusionner avec un autre genre…", $"{AppPaths.AdminGenres}?q=a&merge={id}"),
                ("Supprimer…", $"{AppPaths.AdminGenres}?q=a&delete={id}"),
            ],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"))));
    }

    [Theory]
    [InlineData("entry=A")]
    [InlineData("q=a")]
    // No count, as in any list of the administration: its title gives the total of the collection, its pagination the
    // number of records of the list (#824).
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["Triés par libellé"], summary.Children.Select(Text));
    }

    [Fact]
    public void Edit_ChangesTheRowIntoAField_WithItsSavingAndItsCancelling()
    {
        var page = Open($"q=a&edit={Biography.Id}");

        var form = page.Find("form.genre-row");
        Assert.Equal("Biographie", form.QuerySelector("input[type='text']")!.GetAttribute("value"));
        // The label of the field, under the head of its column, is for screen readers, with its mention.
        Assert.Equal("Libellé de «\u00A0Biographie\u00A0»", form.QuerySelector("label")!.FirstChild!.TextContent.Trim());
        Assert.Equal("(obligatoire)", form.QuerySelector("label.visually-hidden .field-note")!.TextContent);
        // « Annuler », then the action, as in every entry (visuel/charte-graphique/convivialite-et-efficacite.md, ordre des boutons).
        Assert.Equal([("A", "Annuler"), ("BUTTON", "Enregistrer")], form.QuerySelectorAll(".genre-actions > *").Select(action => (action.TagName, Text(action))));
        Assert.Equal($"{AppPaths.AdminGenres}?q=a", form.QuerySelector("a.button")!.GetAttribute("href"));
        // The other rows stay as they are, the genre changed being alone in its form.
        Assert.Equal(2, page.FindAll("div.genre-row:not(.genre-row-head)").Count);
    }

    // The row has no circuit: the server says whether there is something to save as the page starts, then a script follows the field
    // (wwwroot/nothing-to-save.js, end-to-end tests), which compares it with the label read (visuel/saisie-album/contenu.md, #909).
    [Fact]
    public async Task Edit_ItsSavingIsAccessible_OnlyOnceTheLabelDiffersFromTheOneRead()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Genre.LabelAlreadyUsed", "/label");
        var page = Open($"edit={Biography.Id}");
        Assert.Equal((true, "Biographie", "Biographie"), Saving(page, "form.genre-row"));

        await page.ChangeAsync("form.genre-row input[type='text']", "Aventure");
        await page.SubmitAsync("form.genre-row");

        // Nothing was saved: accessible whatever is typed, the field no longer compared with the label read, which is sent back.
        Assert.Equal((false, null, "Biographie"), Saving(page, "form.genre-row"));
    }

    // A saving that failed stays to be made, whatever is typed (visuel/saisie-album/contenu.md, rien à enregistrer, #909).
    [Fact]
    public async Task ASavingThatFailed_StaysAccessible_EvenWithTheLabelRead()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Technical, HttpStatusCode.InternalServerError);
        var row = Open($"edit={Biography.Id}");
        await row.SubmitAsync("form.genre-row");
        var added = Open("new=open");
        await added.SubmitAsync("form.genre-new");

        Assert.All(row.FindAll("form.genre-row button[type='submit']").Concat(added.FindAll("form.genre-new button[type='submit']")),
            button => Assert.False(button.HasAttribute("disabled")));
        Assert.Equal((false, null, "Biographie"), Saving(row, "form.genre-row"));
        Assert.Equal((false, null, null), Saving(added, "form.genre-new"));
    }

    [Theory]
    [InlineData("new=open", true)]
    [InlineData("q=Zorglub&new=open", false)]
    public void New_ItsCreationIsAccessible_OnlyOnceSomethingIsEntered_TheTextSearchedIncluded(string address, bool disabled)
    {
        Answer([], totalCount: 0);

        Assert.Equal((disabled, "", null), Saving(Open(address), "form.genre-new"));
    }

    // Whether the button is disabled, what the script compares the field with, and the label read that the form sends back.
    private static (bool Disabled, string? Read, string? Sent) Saving(IRenderedComponent<AdminGenres> page, string form) =>
        (page.Find($"{form} button[type='submit']").HasAttribute("disabled"), page.Find($"{form} input[type='text']").GetAttribute("data-read"),
            page.FindAll($"{form} input[name='read']").SingleOrDefault()?.GetAttribute("value"));

    [Fact]
    public async Task Edit_SavesTheLabelWithTheVersion_ThenLeadsBackToTheList()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(new GenreForm(Biography.Id, "Biographies", 44));
        var page = Open($"q=a&edit={Biography.Id}", recorded: true);

        await page.ChangeAsync("form.genre-row input[type='text']", "Biographies");
        await page.SubmitAsync("form.genre-row");

        var written = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Put, $"/admin/genres/{Biography.Id}", "Biographies", 42u),
            (written.Method, written.Path, written.Body.GetProperty("label").GetString(), written.Body.GetProperty("version").GetUInt32()));
        // Back to the list, with its criteria, which signals the genre saved (visuel/listes/principes-communs.md, fiche enregistrée).
        Assert.EndsWith($"{AppPaths.AdminGenres}?q=a&saved={Biography.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("admin.genre.saved", _audience.Functions);
    }

    [Fact]
    public async Task Edit_ALabelAlreadyTaken_IsRefusedInPlace_RemindingThatCaseAndAccentsDoNotTellTwoGenresApart()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Genre.LabelAlreadyUsed", "/label");
        var page = Open($"edit={Biography.Id}");

        await page.ChangeAsync("form.genre-row input[type='text']", "aventure");
        await page.SubmitAsync("form.genre-row");

        var form = page.Find("form.genre-row");
        Assert.Equal(("aventure", "true"),
            (form.QuerySelector("input[type='text']")!.GetAttribute("value"), form.QuerySelector("input[type='text']")!.GetAttribute("aria-invalid")));
        Assert.Equal(
            "« aventure » est déjà pris : deux libellés qui ne diffèrent que par la casse ou les accents désignent le même genre.",
            Text(form.QuerySelector(".field-error")!));
        Assert.EndsWith($"edit={Biography.Id}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Edit_ALabelLeftBlank_IsRefusedInPlace_WithItsOwnText()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Genre.LabelRequired", "/label");
        var page = Open($"edit={Biography.Id}");

        await page.ChangeAsync("form.genre-row input[type='text']", " ");
        await page.SubmitAsync("form.genre-row");

        var form = page.Find("form.genre-row");
        Assert.Equal("true", form.QuerySelector("input[type='text']")!.GetAttribute("aria-invalid"));
        Assert.Equal("Obligatoire.", Text(form.QuerySelector(".field-error")!));
    }

    // As on an entry form (visuel/listes/saisie-selon-l-entite.md, #411): changed or deleted meanwhile, the genre reloaded at its
    // address, what was typed staying in its row until then.
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "Fiche modifiée entre-temps", "Le genre a été modifié entre-temps, depuis un autre onglet ou un autre appareil : rien n'a été écrasé. Rechargez la fiche pour partir de son état actuel ; votre saisie reste dans la ligne jusque-là.")]
    [InlineData(HttpStatusCode.NotFound, "Fiche supprimée entre-temps", "Le genre a été supprimé entre-temps : rien n'a été enregistré.")]
    public async Task Edit_OfAGenreChangedOrDeletedMeanwhile_OffersToReloadIt(HttpStatusCode status, string title, string text)
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, status);
        var page = Open($"q=a&edit={Biography.Id}");
        await page.ChangeAsync("form.genre-row input[type='text']", "Biographies");

        await page.SubmitAsync("form.genre-row");

        var error = page.Find("form.genre-row [data-error-category]");
        Assert.Equal(("functional", title, text),
            (error.GetAttribute("data-error-category"), Text(error.QuerySelector("[data-error-label]")!), Text(error.QuerySelector("[data-error-text]")!)));
        Assert.Equal([("Recharger la fiche", $"{AppPaths.AdminGenres}?q=a&edit={Biography.Id}")],
            error.QuerySelectorAll(".error-actions .button").Select(button => (Text(button), button.GetAttribute("href"))));
        Assert.Equal("Biographies", page.Find("form.genre-row input[type='text']").GetAttribute("value"));
    }

    // A technical error: the same mention as any other, the row sent again with what was typed.
    [Fact]
    public async Task Edit_ATechnicalError_OffersToSendTheRowAgain()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Technical, HttpStatusCode.InternalServerError);
        var page = Open($"edit={Biography.Id}");

        await page.SubmitAsync("form.genre-row");

        var error = page.Find("form.genre-row [data-error-category]");
        Assert.Equal("Problème technique", Text(error.QuerySelector("[data-error-label]")!));
        Assert.Equal("submit", error.QuerySelector(".error-actions button")!.GetAttribute("type"));
    }

    [Fact]
    public void Edit_OfAGenreOutsideThePage_LeadsToThePageOfTheListSearchedOnItsLabelThatShowsIt()
    {
        var id = Guid.Parse("01900000-0000-7000-8000-000000000009");
        _api.Answers[$"/admin/genres/{id}"] = new GenreForm(id, "Fantasy", 7);
        // Labels that contain it sort before it, and fill the first page of its search.
        var searched = new GenreListQuery(Text: "Fantasy");
        _api.Answers[searched.ApiPath()] = new Page<GenreAdminListItem>([Adventure, Biography], 1, AdminListQuery.PageSize, 52);
        _api.Answers[(searched with { Page = 2 }).ApiPath()] = new Page<GenreAdminListItem>(
            [Western, Western with { Id = id, Label = "Fantasy" }], 2, AdminListQuery.PageSize, 52);

        Open($"q=a&page=3&edit={id}");

        Assert.EndsWith($"{AppPaths.AdminGenres}?q=Fantasy&page=2&edit={id}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Edit_OfAGenreThatNoPageOfItsSearchShows_LeadsNowhere_TheListShownWithoutTheChange()
    {
        // Renamed or deleted meanwhile: never a redirection to a page that does not show it, which would repeat itself.
        var id = Guid.Parse("01900000-0000-7000-8000-000000000009");
        _api.Answers[$"/admin/genres/{id}"] = new GenreForm(id, "Fantasy", 7);
        _api.Answers[new GenreListQuery(Text: "Fantasy").ApiPath()] = new Page<GenreAdminListItem>([Adventure], 1, AdminListQuery.PageSize, 1);

        var page = Open($"q=a&edit={id}");

        Assert.EndsWith($"{AppPaths.AdminGenres}?q=a&edit={id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Empty(page.FindAll("form.genre-row"));
        Assert.Equal(3, page.FindAll("div.genre-row:not(.genre-row-head)").Count);
    }

    [Fact]
    public void New_TheDialogOfAGenreCreatedOnTheSpot_ClosedByDefault()
    {
        Assert.Empty(Open("").FindAll("form.genre-new"));

        var dialog = Open("q=a&new=open").Find("form.genre-new dialog");

        // The dialog of a genre created on the spot from the entry form of an album (GenreCreationDialog).
        Assert.Equal(("Nouveau genre", "Libellé", "(obligatoire)"),
            (Text(dialog.QuerySelector(".dialog-title")!), dialog.QuerySelector("label")!.FirstChild!.TextContent.Trim(),
             dialog.QuerySelector("label .field-note")!.TextContent));
        Assert.Equal(
            [("Annuler", $"{AppPaths.AdminGenres}?q=a"), ("Ajouter le genre", null)],
            dialog.QuerySelectorAll(".dialog-actions .button").Select(button => (Text(button), button.GetAttribute("href"))));
        Assert.Equal("submit", dialog.QuerySelector(".dialog-actions button")!.GetAttribute("type"));
    }

    [Fact]
    public async Task New_AddsTheGenre_ThenLeadsBackToTheList()
    {
        var created = Guid.NewGuid();
        _api.Write = (_, _, _) => FakeAdminApi.Json(new GenreForm(created, "Polar", 1), HttpStatusCode.Created);
        var page = Open("new=open", recorded: true);

        await page.ChangeAsync("form.genre-new input[type='text']", "Polar");
        await page.SubmitAsync("form.genre-new");

        var written = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Post, "/admin/genres", "Polar"), (written.Method, written.Path, written.Body.GetProperty("label").GetString()));
        Assert.EndsWith($"{AppPaths.AdminGenres}?saved={created}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("admin.genre.created", _audience.Functions);
    }

    [Fact]
    public async Task New_ALabelAlreadyTaken_IsRefusedInTheDialog()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Genre.LabelAlreadyUsed", "/label");
        var page = Open("new=open");

        await page.ChangeAsync("form.genre-new input[type='text']", "AVENTURE");
        await page.SubmitAsync("form.genre-new");

        var form = page.Find("form.genre-new");
        Assert.Equal("AVENTURE", form.QuerySelector("input[type='text']")!.GetAttribute("value"));
        Assert.Equal("true", form.QuerySelector("input[type='text']")!.GetAttribute("aria-invalid"));
        Assert.StartsWith("« AVENTURE » est déjà pris", Text(form.QuerySelector(".field-error")!));
    }

    [Fact]
    public void Deletion_ADialogThatAnnouncesTheAlbumsAndSeriesItLeaves()
    {
        var id = Adventure.Id;
        _api.Answers[$"/admin/genres/{id}/deletion-impact"] = new DeletionImpact(
            [], [new ImpactCount(EntityKind.Series, 118), new ImpactCount(EntityKind.Album, 612)], [], [], "f1");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(("Supprimer ce genre ?", "Aventure"), (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La suppression est définitive.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Contains("118 séries et 612 albums", Text(dialog.QuerySelector(".deletion-impact")!));
    }

    [Fact]
    public void Merge_ADialogThatSearchesTheOtherGenre()
    {
        var dialog = Open($"merge={Adventure.Id}&mergeQ=e").Find("dialog");

        Assert.Equal("Fusionner deux genres", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal(
            // Each candidate with its works, as its row presents them.
            [("Biographie", "37 albums"), ("Western", "Ni série ni album")],
            dialog.QuerySelectorAll(".merge-candidate").Select(c => (Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!))));
        Assert.Equal(AppPaths.AdminMergeGenres, dialog.QuerySelector("#genre-merge-continue")!.GetAttribute("action"));
    }

    // fonctionnel/regles-metier/fusion-des-fiches.md, fiches pressenties: before any search, the dialog proposes the genres
    // the API finds resembling the genre, the closest first, the first chosen, as it presents the genres a search finds.
    [Fact]
    public void Merge_BeforeAnySearch_ProposesTheGenresThatResembleIt()
    {
        _api.Answers[Suggestions(Adventure.Id)] = new Page<GenreAdminListItem>([Western, Biography], 1, 5, 2);

        var dialog = Open($"merge={Adventure.Id}").Find("dialog");

        Assert.Equal("Genres pressentis", Text(dialog.QuerySelector(".merge-suggestions")!));
        var choices = dialog.QuerySelector($"[role='radiogroup'][aria-labelledby='{dialog.QuerySelector(".merge-suggestions")!.Id}']")!;
        Assert.Equal(
            [("Western", "Ni série ni album", true), ("Biographie", "37 albums", false)],
            choices.QuerySelectorAll(".merge-candidate").Select(c => (
                Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!), c.QuerySelector("input")!.HasAttribute("checked"))));
        Assert.Equal("Ou recherchez l'autre genre par son libellé.", Text(choices.NextElementSibling!));
        var continuation = dialog.QuerySelector("#genre-merge-continue")!;
        Assert.Equal("true", continuation.QuerySelector("input[name='suggested']")!.GetAttribute("value"));
        Assert.False(continuation.QuerySelector("button")!.HasAttribute("disabled"));
    }

    // Without a genre that resembles it, nothing says so: the dialog presents the search alone (decision of the user, #655).
    [Fact]
    public void Merge_WithoutAGenreThatResemblesIt_PresentsTheSearchAlone()
    {
        _api.Answers[Suggestions(Adventure.Id)] = new Page<GenreAdminListItem>([], 1, 5, 0);

        var dialog = Open($"merge={Adventure.Id}").Find("dialog");

        Assert.Null(dialog.QuerySelector(".merge-suggestions"));
        Assert.Empty(dialog.QuerySelectorAll(".merge-candidate"));
        Assert.Equal("Recherchez l'autre genre par son libellé.", Text(dialog.QuerySelector(".dialog-note")!));
        Assert.Null(dialog.QuerySelector("#genre-merge-continue input[name='suggested']"));
        Assert.True(dialog.QuerySelector("#genre-merge-continue button")!.HasAttribute("disabled"));
    }

    // A search replaces the genres proposed by what it finds, chosen as a search, not as a genre proposed.
    [Fact]
    public void Merge_ASearch_ReplacesTheGenresProposed()
    {
        var dialog = Open($"merge={Adventure.Id}&mergeQ=e").Find("dialog");

        Assert.Null(dialog.QuerySelector(".merge-suggestions"));
        Assert.DoesNotContain(_api.Requested, path => path.Contains("resembling", StringComparison.Ordinal));
        Assert.Null(dialog.QuerySelector("#genre-merge-continue input[name='suggested']"));
    }

    // The genres proposed that cannot be read are said at the scale of the dialog, whose search remains: never a silent failure.
    [Fact]
    public void Merge_GenresProposedThatCannotBeRead_AreSaid_AndTheSearchRemains()
    {
        _api.Failures[Suggestions(Adventure.Id)] = HttpStatusCode.InternalServerError;

        var dialog = Open($"merge={Adventure.Id}").Find("dialog");

        Assert.Contains("Les fiches pressenties n'ont pas pu être lues.", Text(dialog.QuerySelector(".dialog-body")!));
        Assert.NotNull(dialog.QuerySelector("form.merge-search input[name='mergeQ']"));
        Assert.Contains("Recherchez l'autre genre par son libellé.", dialog.QuerySelectorAll(".dialog-note").Select(Text));
    }

    private static string Suggestions(Guid genre) => $"/admin/genres?resembling={genre}&pageSize={MergeDialog.SuggestionCount}";

    // The cross of the search of the other genre leads back to the dialog before any search, the list under it kept; right
    // after the field, before its button (visuel/liste-albums/controles.md).
    [Fact]
    public void Merge_TheCrossOfItsSearch_LeadsBackToTheDialogBeforeAnySearch()
    {
        var form = Open($"q=ave&merge={Adventure.Id}&mergeQ=e").Find("dialog form.merge-search");

        var cross = form.QuerySelector("input[name='mergeQ'] + a.search-clear")!;
        Assert.Equal(("Effacer la recherche", $"{AppPaths.AdminGenres}?q=ave&merge={Adventure.Id}"), (Text(cross), cross.GetAttribute("href")));
        Assert.Equal(["a", "button"], form.QuerySelectorAll("a, button").Select(control => control.LocalName));
    }

    [Fact]
    public void Empty_ASearchWithoutResult_OffersToAddTheGenreSearched()
    {
        Answer([], totalCount: 0);

        var empty = Open("q=Zorglub").Find(".empty-list");

        Assert.Equal("Aucun genre ne correspond à « Zorglub ».", Text(empty.QuerySelector("strong")!));
        Assert.Equal("La recherche porte sur le libellé du genre, sans tenir compte des majuscules ni des accents.", Text(empty.QuerySelector("strong + span")!));
        Assert.Equal(
            [("Effacer la recherche", AppPaths.AdminGenres), ("Créer le genre « Zorglub »", $"{AppPaths.AdminGenres}?q=Zorglub&new=open")],
            empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_TheGenreSearched_IsTheOneTheDialogAdds()
    {
        Answer([], totalCount: 0);

        var page = Open("q=Zorglub&new=open");

        Assert.Equal("Zorglub", page.Find("form.genre-new input[type='text']").GetAttribute("value"));
    }

    [Fact]
    public void Deletion_RefusedWhileASavedSearchDesignatesTheGenre_SaysWhatToDo()
    {
        var id = Western.Id;
        _api.Answers[$"/admin/genres/{id}/deletion-impact"] = new DeletionImpact([new ImpactCount(EntityKind.SavedSearch, 1)], [], [], [], "f3");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal("Suppression impossible", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("Le genre est encore désigné par :", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["1 recherche enregistrée : retirez le genre de ses critères."], dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/genres"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".genre-row"));
    }

    [Fact]
    public void APageBeyondTheLast_LeadsToTheLastOne()
    {
        _api.Answers["/admin/genres"] = new Page<GenreAdminListItem>([], 3, AdminListQuery.PageSize, 60);

        Open("q=e&page=3");

        Assert.EndsWith($"{AppPaths.AdminGenres}?q=e&page=2", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Edit_OfAGenreDeletedMeanwhile_ShowsTheListWithoutIt()
    {
        var page = Open($"edit={Guid.NewGuid()}");

        Assert.Empty(page.FindAll("form.genre-row"));
        Assert.Equal(3, page.FindAll("div.genre-row:not(.genre-row-head)").Count);
    }

    [Fact]
    public void Audience_TheActionOfItsAddress_ThenTheScreen()
    {
        Open($"q=a&edit={Adventure.Id}", recorded: true);

        Assert.Equal(["admin.genres.edit", "admin.genres"], _audience.Functions);
    }

    [Fact]
    public void Navigation_ByInitial_KeepsTheSearch_ReturnsToTheFirstPage_AndMarksTheCurrentEntry()
    {
        var page = Open("q=a&entry=A&page=2");

        Assert.Equal($"{AppPaths.AdminGenres}?q=a&entry=C", page.Find(".initial-navigation a[href*='entry=C']").GetAttribute("href"));
        Assert.Equal($"{AppPaths.AdminGenres}?q=a", page.Find(".initial-navigation a:first-child").GetAttribute("href"));
        Assert.Equal("A", Text(page.Find(".initial-navigation a[aria-current='page']")));
    }

    [Fact]
    public void Empty_AnEntryWithoutResult_OffersTheWholeList()
    {
        Answer([], totalCount: 0);

        var empty = Open("entry=X").Find(".empty-list");

        Assert.Equal("Aucun genre sous cette entrée.", Text(empty.QuerySelector("strong")!));
        Assert.Equal([("Tous les genres", AppPaths.AdminGenres)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Audience_TheNavigationByInitial_ThenTheScreen()
    {
        Open("q=a&entry=A", recorded: true);

        Assert.Equal(["admin.genres.initial", "admin.genres"], _audience.Functions);
    }

    private IRenderedComponent<AdminGenres> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminGenres}?{criteria}");
        return Render<AdminGenres>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<GenreAdminListItem> items, int totalCount) =>
        _api.Answers["/admin/genres"] = new Page<GenreAdminListItem>(items, 1, AdminListQuery.PageSize, totalCount);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
