using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The list of the ISBN to check (visuel/listes/liste-par-liste.md, fonctionnel/regles-metier/validation-de-l-isbn.md): its rows,
/// their actions, their state when the errors accepted are shown, its filters and its errors, told apart by role, link and text,
/// never by appearance. The writes of its actions, forms sent by the browser, are exercised end to end (AdminInvalidIsbnsTests of
/// Bdtheque.EndToEnd.Tests); what it shares with the list of the editions (search, navigation, empty list) is pinned by
/// AdminEditionsTests.
/// </summary>
public sealed class AdminInvalidIsbnsTests : BunitContext, IDisposable
{
    private static readonly Guid PublisherId = Guid.Parse("01900000-0000-7000-8000-0000000000b1");

    private static readonly AlbumSummary Barracuda = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a1"), null, Guid.NewGuid(), "Barracuda", AlbumType.Regular, false, 1, null, null, true);

    private static readonly AlbumSummary Longway = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a2"), null, Guid.NewGuid(), "Buddy Longway", AlbumType.Regular, false, 2, null, null, false);

    private static readonly AlbumSummary Passagers = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a3"), null, Guid.NewGuid(), "Les Passagers du vent", AlbumType.Regular, false, 1, null, null, true);

    private static readonly InvalidIsbnListItem Dargaud = new(
        Barracuda, new EditionSummary(Guid.Parse("01900000-0000-7000-8000-000000000001"), PublisherId, "Dargaud", null, null, 2010, "9782505008653"),
        TestCovers.LandscapeGeneric, "9782505008651", true, AcquisitionMode.Purchase, 2010, false, new DateTimeOffset(2026, 9, 3, 8, 0, 0, TimeSpan.Zero), 41);

    private static readonly InvalidIsbnListItem Dupuis = new(
        Longway, new EditionSummary(Guid.Parse("01900000-0000-7000-8000-000000000002"), PublisherId, "Dupuis", null, null, 1974, "2800101234"),
        TestCovers.Generic, "2800101237", false, null, null, false, new DateTimeOffset(2026, 10, 9, 8, 0, 0, TimeSpan.Zero), 42);

    private static readonly InvalidIsbnListItem Glenat = new(
        Passagers, new EditionSummary(Guid.Parse("01900000-0000-7000-8000-000000000003"), PublisherId, "Glénat", null, null, 2001, "2-7234-3451"),
        TestCovers.Generic, null, true, AcquisitionMode.Purchase, null, false, new DateTimeOffset(2026, 2, 2, 8, 0, 0, TimeSpan.Zero), 43);

    private static readonly EditionListFilters NoFilters = new(null, null, null, null);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "base", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminInvalidIsbnsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddScoped<Components.Controls.RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        // The choice of a record imports its script once rendered, which these tests do not exercise.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([Dargaud, Dupuis, Glenat]);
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

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        var landscapes = Open("").FindAll(".isbn-cover svg.cover").Select(cover => cover.ClassList.Contains("cover-landscape"));

        Assert.Equal([true, false, false], landscapes);
    }

    [Fact]
    // Its title, that of its entry on the home page; nothing is created here.
    public void Heading_ItsTitle_AndWhatCorrectingDoes()
    {
        var page = Open("");

        Assert.Equal(["Administration", "ISBN au chiffre de contrôle incohérent"], page.FindAll(".breadcrumb li").Select(item => item.TextContent.Trim()));
        Assert.Equal("ISBN au chiffre de contrôle incohérent", page.Find("h1").FirstChild!.TextContent.Trim());
        Assert.Empty(page.FindAll(".list-heading a.button"));
        Assert.Equal("« Corriger » remplace l'ISBN saisi par l'ISBN corrigé.", Text(page.Find(".list-heading-note")));
    }

    [Theory]
    // Every inconsistent ISBN, the errors accepted included, whatever the list presents (#866, decision of the user): not the
    // number of the home page, which counts only the errors to correct.
    [InlineData("")]
    [InlineData("state=Accepted")]
    [InlineData("q=978&state=All")]
    [InlineData("entry=B&state=All")]
    public void Heading_GivesTheNumberOfEveryError_WhateverTheCriteria(string criteria)
    {
        _api.Answers["/admin/editions/invalid-isbns?state=All&page=1&pageSize=1"] =
            new InvalidIsbnList(new Page<InvalidIsbnListItem>([Dargaud], 1, 1, 12), NoFilters);

        Assert.Equal("12", Text(Open(criteria).Find(".list-heading-count")));
    }

    [Fact]
    public void Heading_WhenTheListPresentsEveryError_GivesTheNumberOfTheList()
    {
        Assert.Equal("3", Text(Open("state=All").Find(".list-heading-count")));
        Assert.Single(_api.Requested, path => path.StartsWith("/admin/editions/invalid-isbns", StringComparison.Ordinal));
    }

    [Fact]
    // The block bears the mention of the block « À vérifier » of the home page: the same set, the same mention.
    public void Block_BearsTheMentionOfTheChecks()
    {
        Assert.Equal("Contrôles", Text(Open("").Find(".block-kicker")));
    }

    [Fact]
    // No year, which the label already gives; an edition targeted by an intent is one, by its tag; without ISBN corrected, a dash.
    public void Rows_TheEditionItsAlbumTheIsbnCorrectedAndTheAcquisition()
    {
        var rows = Rows(Open("")).Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            Text(row.QuerySelector(".row-entry-detail")!),
            Text(row.QuerySelector(".isbn-corrected")!),
            Text(row.QuerySelector(".isbn-acquisition")!)));

        Assert.Equal(
            [
                ("Dargaud [2010] - ISBN 9782505008653", "Barracuda - T. 1", "ISBN corrigé 9782505008651", "Achat, 2010"),
                ("Dupuis [1974] - ISBN 2800101234", "Buddy Longway - T. 2", "ISBN corrigé 2800101237", "Intention"),
                ("Glénat [2001] - ISBN 2-7234-3451", "Les Passagers du vent - T. 1", "—Aucun ISBN corrigé", "Achat"),
            ],
            rows);
        Assert.Empty(Open("").FindAll(".isbn-state"));
    }

    [Fact]
    // « Corriger » submits the form of the correction, sending the edition it targets with the version of its album the row
    // read; the menu modifies the edition, accepts its error and leads to the album in the consultation.
    public void Rows_CorrectByTheFormOfTheCorrection_AndOfferTheRestInTheirMenu()
    {
        var row = Rows(Open("q=978"))[0];
        var id = Dargaud.Edition.Id;
        var target = $"{Barracuda.Id}/{id}/41";

        var correction = row.QuerySelector(".isbn-actions > button[type='submit']")!;
        Assert.Equal(("isbn-correction", "target", target),
            (correction.GetAttribute("form"), correction.GetAttribute("name"), correction.GetAttribute("value")));
        Assert.Equal(("Corriger", "Corriger l'ISBN de « Dargaud [2010] - ISBN 9782505008653 »"),
            (Text(correction), Normalized(correction.GetAttribute("aria-label")!)));
        Assert.Equal(
            [
                ("Modifier l'édition", AppPaths.AdminEditEditionFromInvalidIsbns(Barracuda.Id, id)),
                ("Accepter l'erreur", null),
                ("Voir l'album dans la consultation", AppPaths.Album(Barracuda.Id)),
            ],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"))));
        var acceptance = row.QuerySelector(".actions-menu-panel button[type='submit']")!;
        Assert.Equal(("isbn-acceptance", target), (acceptance.GetAttribute("form"), acceptance.GetAttribute("value")));
    }

    [Fact]
    // One form per action, rendered whatever the list presents: a submission whose row is gone or changed meanwhile still
    // finds its form, and the API says why the action no longer holds.
    public void Forms_OnePerAction_RenderedWhateverTheListPresents()
    {
        Answer([]);

        var forms = Open("").FindAll("form[method='post']");

        Assert.Equal(["isbn-correction", "isbn-acceptance", "isbn-revocation"], forms.Select(form => form.GetAttribute("id")));
    }

    [Fact]
    public void Rows_OfAnIntent_ModifyTheIntent()
    {
        var row = Rows(Open(""))[1];

        Assert.Equal("Modifier l'intention", Text(row.QuerySelectorAll(".actions-menu-panel .menu-item")[0]));
    }

    [Fact]
    // No ISBN to suppose: modifying the edition is the main action, which the menu then leaves out.
    public void Rows_WithoutIsbnCorrected_ModifyTheEditionAsTheirMainAction()
    {
        var row = Rows(Open(""))[2];

        Assert.Empty(row.QuerySelectorAll(".isbn-actions > button[type='submit']"));
        Assert.Equal([("Modifier l'édition", AppPaths.AdminEditEditionFromInvalidIsbns(Passagers.Id, Glenat.Edition.Id))],
            row.QuerySelectorAll(".isbn-actions > a.button").Select(button => (Text(button), button.GetAttribute("href"))));
        Assert.Equal(["Accepter l'erreur", "Voir l'album dans la consultation"], row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(Text));
    }

    [Fact]
    // Shown with those to correct, each error tells its state, an accepted one being accepted no more from its menu.
    public void State_AllTheErrors_EachTellingItsState()
    {
        Answer([Dargaud, Dupuis with { IsAccepted = true }]);

        var page = Open("state=All");
        var rows = Rows(page);

        Assert.Equal("État", Text(page.Find(".isbn-row-head .isbn-state")));
        Assert.Equal(["À corriger", "Acceptée"], rows.Select(row => Text(row.QuerySelector(".isbn-state")!)));
        Assert.Equal("Ne plus accepter l'erreur", Text(rows[1].QuerySelectorAll(".actions-menu-panel .menu-item")[1]));
        Assert.Equal("isbn-revocation", rows[1].QuerySelector(".actions-menu-panel button[type='submit']")!.GetAttribute("form"));
        Assert.Contains(_api.Requested, path => path.StartsWith("/admin/editions/invalid-isbns?state=All", StringComparison.Ordinal));
    }

    [Fact]
    // The pagination counts editions, as that of the list of the editions: « Éditions 1 à 3 sur 3 ».
    public void Pagination_CountsEditions()
    {
        Assert.StartsWith("Éditions 1 à 3 sur 3", Text(Open("").Find(".pagination")));
    }

    [Fact]
    public void Filters_TheStateChosenInAList_ThenTheRecordsChosenByTyping()
    {
        var form = Open("filters=open&state=Accepted").Find("form.list-search");

        Assert.Equal(["État", "Série", "Album", "Éditeur", "Collection"], form.QuerySelectorAll(".list-filters label").Select(Text));
        Assert.Equal(
            [("", "À corriger"), ("Accepted", "Acceptées"), ("All", "Toutes")],
            form.QuerySelectorAll("select[name='state'] option").Select(option => (option.GetAttribute("value"), Text(option))));
        Assert.Equal("Accepted", form.QuerySelector("select[name='state'] option[selected]")!.GetAttribute("value"));
        // The note says only what the list holds, which its filters do not (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Equal(
            "Toute édition dont l'ISBN a un chiffre de contrôle incohérent figure ici, possédée ou visée par une intention d'acquisition.",
            Text(form.QuerySelector(".list-filters-foot p")!));
    }

    [Theory]
    // The errors to correct, presented by default, are a filter applied, presented and counted as any other; without it,
    // every error (visuel/listes/liste-par-liste.md, filtre « État » par défaut).
    [InlineData("q=978", "État : À corriger")]
    [InlineData("q=978&state=Accepted", "État : Acceptées")]
    public void ActiveFilters_TheStateApplied_ByDefaultToo_ATagThatLeadsToEveryError(string criteria, string tag)
    {
        var page = Open(criteria);

        Assert.Equal(
            [(tag, $"{AppPaths.AdminInvalidIsbns}?q=978&state=All")],
            page.Find(".active-filters").QuerySelectorAll(".tag").Select(t => (Text(t.QuerySelector("span")!), t.QuerySelector("a")!.GetAttribute("href"))));
        // « Tout effacer » keeps the search, as in every list.
        Assert.Equal($"{AppPaths.AdminInvalidIsbns}?q=978&state=All", page.Find(".active-filters a:not(.tag-remove)").GetAttribute("href"));
        Assert.Equal("Filtres 1", Text(page.Find("form.list-search button[aria-controls]")));
    }

    [Fact]
    public void ActiveFilters_EveryError_IsNoFilter()
    {
        Assert.Empty(Open("state=All").FindAll(".active-filters .tag"));
    }

    [Fact]
    // The state by default is a filter: an empty list under it offers to present every error.
    public void Empty_NoErrorToCorrect_OffersEveryError()
    {
        Answer([]);

        var empty = Open("").Find(".empty-list");

        Assert.Equal("Aucune édition ne correspond à ces critères.", Normalized(empty.QuerySelector("strong")!.TextContent));
        Assert.Equal([("Effacer les filtres", $"{AppPaths.AdminInvalidIsbns}?state=All")],
            empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_NoErrorAtAll_SaysThereIsNoIsbnToCheck()
    {
        Answer([]);

        var empty = Open("state=All").Find(".empty-list");

        Assert.Equal("Aucun ISBN à vérifier.", Normalized(empty.QuerySelector("strong")!.TextContent));
        Assert.Empty(empty.QuerySelectorAll("a"));
    }

    [Theory]
    // As in any list of the administration, no count: the title gives every error, the pagination those of the list (#824).
    [InlineData("")]
    [InlineData("q=978&state=All")]
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["list-summary-order"], summary.Children.Select(child => child.ClassName));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/editions/invalid-isbns"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".isbn-row"));
    }

    [Fact]
    public void Audience_TheActionOfItsCriteria_ThenTheScreen()
    {
        Open("state=All", recorded: true);

        Assert.Equal(["admin.invalid-isbns.filter", "admin.invalid-isbns"], _audience.Functions);
    }

    // Back from the saving of an edition opened from the list (visuel/listes/principes-communs.md, fiche enregistrée, #715): the
    // errors to correct, presented by default, are a filter, so that the list keeps its criteria and signals the row shown; every
    // error presented, the list is placed on the edition.
    [Fact]
    public void Saved_InTheListOfTheErrorsToCorrect_KeepsItsCriteria_AndSignalsTheRowShown()
    {
        var page = Open($"saved={Glenat.Edition.Id}");

        Assert.DoesNotContain(_api.Requested, path => path.Contains("list-position", StringComparison.Ordinal));
        Assert.Contains("Glénat", Text(Assert.Single(page.FindAll(".saved-mark")).Closest("[role='row']")!));
    }

    [Fact]
    public void Saved_EveryErrorPresented_LeadsToThePageOfTheEdition()
    {
        _api.Answers[$"/admin/editions/invalid-isbns/{Glenat.Edition.Id}/list-position"] = new ListPosition("P", 2);

        Open($"state=All&saved={Glenat.Edition.Id}");

        Assert.EndsWith($"{AppPaths.AdminInvalidIsbns}?state=All&page=2&saved={Glenat.Edition.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains($"/admin/editions/invalid-isbns/{Glenat.Edition.Id}/list-position?underEntry=false&pageSize=50", _api.Requested);
    }

    private IRenderedComponent<AdminInvalidIsbns> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminInvalidIsbns}?{criteria}");
        return Render<AdminInvalidIsbns>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<InvalidIsbnListItem> items) =>
        _api.Answers["/admin/editions/invalid-isbns"] = new InvalidIsbnList(
            new Page<InvalidIsbnListItem>(items, 1, ListQuery.PageSize, items.Count), NoFilters);

    private static IReadOnlyList<IElement> Rows(IRenderedComponent<AdminInvalidIsbns> page) =>
        page.FindAll(".isbn-row:not(.isbn-row-head)");

    private static string Text(IElement element) => Normalized(element.TextContent);

    // The non-breaking spaces of a label (after « ISBN ») as plain ones.
    private static string Normalized(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
