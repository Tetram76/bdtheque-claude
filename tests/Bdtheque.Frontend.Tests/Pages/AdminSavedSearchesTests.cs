using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Pages;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Tests.Search;
using Bdtheque.Frontend.Visits;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The saved searches of the administration (fonctionnel/recherche-avancee/recherches-enregistrees.md): their list
/// (visuel/listes/liste-par-liste.md), each modified on the screen of the advanced search, which opens it with its criteria and
/// their variable conditions, and saves it in the panel « Enregistrer la recherche… » opens, told apart by role, link and text,
/// never by appearance. What the list shares with the others (dialogs, empty list, errors of the list) is pinned by
/// AdminPublishersTests and AdminGenresTests.
/// </summary>
public sealed class AdminSavedSearchesTests : BunitContext, IDisposable
{
    private static readonly DateTimeOffset January = new(2026, 1, 12, 9, 30, 0, TimeSpan.Zero);

    private static readonly SavedSearchAdminListItem Pirates = new(
        Guid.Parse("01900000-0000-7000-8000-000000000091"), "Albums de pirates", "Les albums dont le titre parle de pirates, par tome.",
        EntityKind.Album, January, 7);

    private static readonly SavedSearchAdminListItem Wishes = new(
        Guid.Parse("01900000-0000-7000-8000-000000000092"), "Achats prévus", null, EntityKind.PurchaseIntent, January, 3);

    private static readonly SearchCondition Criteria = new SearchGroup(SearchOperator.And,
    [
        new SearchCriterion("title", Contains, ["pirate"]),
        new SearchCriterion("volumeNumber", Between, []),
    ]);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    private readonly BunitAuthorizationContext _authorization;
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    // What the panel of the saving logs.
    private readonly CapturingLogger _panelLogger = new();

    public AdminSavedSearchesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton<Microsoft.Extensions.Logging.ILogger<Bdtheque.Frontend.Components.Panels.SavedSearchPanelForm>>(_panelLogger);
        _authorization = AddAuthorization();
        _authorization.SetAuthorized("admin");
        Services.AddSingleton(TimeProvider.System);
        // The panel of the saving is rendered by its circuit (InteractiveServer).
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        JSInterop.Mode = JSRuntimeMode.Loose;
        _api.Answers["/admin/saved-searches"] = new Page<SavedSearchAdminListItem>([Pirates, Wishes], 1, AdminListQuery.PageSize, 2);
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        _api.Answers[$"/admin/saved-searches/{Pirates.Id}"] = new SavedSearchForm(
            Pirates.Id, new SavedSearchContent(Pirates.Name, Pirates.Description, EntityKind.Album, Criteria, ["/conditions/1"]), 7);
        _api.Write = (_, path, _) => Catalog(path);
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
        var form = OpenList(address).Find("form.list-search");

        Assert.Equal(
            [("entry", "B"), ("form", "search")],
            form.Children.Where(child => child.LocalName == "input").Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    [Fact]
    public void Heading_TheTitleTheNumberOfSavedSearches_AndANewOneOnItsScreen()
    {
        var page = OpenList("");

        Assert.Equal(("Recherches enregistrées", "5"), (page.Find("h1").FirstChild!.TextContent.Trim(), Text(page.Find(".list-heading-count"))));
        Assert.Equal(("Nouvelle recherche enregistrée", AppPaths.AdminNewSavedSearch),
            (Text(page.Find(".list-heading a.button")), page.Find(".list-heading a.button").GetAttribute("href")));
        Assert.Equal(("2 recherches", "Triées par nom"), (Text(page.Find(".list-summary").Children[0]), Text(page.Find(".list-summary").Children[1])));
    }

    // The name, its description under it; the entity searched; the last modification.
    [Fact]
    public void Rows_TheNameAndItsDescription_TheEntitySearched_AndTheLastModification()
    {
        var rows = OpenList("").FindAll(".saved-search-row:not(.saved-search-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            row.QuerySelector(".row-entry-detail") is { } detail ? Text(detail) : null,
            Text(row.QuerySelector(".saved-search-entity")!),
            Text(row.QuerySelector(".saved-search-modified")!)));

        Assert.Equal(
            [
                ("Albums de pirates", "Les albums dont le titre parle de pirates, par tome.", "Albums", "12/01/2026"),
                ("Achats prévus", null, "Intentions d'acquisition", "12/01/2026"),
            ],
            rows);
    }

    [Fact]
    public void Rows_AreModifiedOnTheirScreen_AndDeletedFromTheList()
    {
        var row = OpenList("q=a").FindAll(".saved-search-row:not(.saved-search-row-head)")[0];

        var edit = row.QuerySelector(".saved-search-actions a.button")!;
        Assert.Equal((AppPaths.AdminEditSavedSearch(Pirates.Id), "Modifier « Albums de pirates »"), (edit.GetAttribute("href"), edit.GetAttribute("aria-label")));
        Assert.Equal(
            [("Supprimer…", $"{AppPaths.AdminSavedSearches}?q=a&delete={Pirates.Id}")],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"))));
    }

    [Fact]
    public void Deletion_AnnouncedAsDefinitive_AndConfirmedWithItsVersion()
    {
        _api.Answers[$"/admin/saved-searches/{Pirates.Id}/deletion-impact"] = new DeletionImpact([], [], [], [], "f1");

        var dialog = OpenList($"delete={Pirates.Id}").Find("dialog");

        Assert.Equal(("Supprimer cette recherche enregistrée ?", "Albums de pirates"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal(
            [("Version", "7"), ("Fingerprint", "f1")],
            dialog.QuerySelectorAll("form[method='post'] input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    [Fact]
    public void Empty_NoSavedSearchYet_OffersToCreateOne()
    {
        _api.Answers["/admin/saved-searches"] = new Page<SavedSearchAdminListItem>([], 1, AdminListQuery.PageSize, 0);

        var link = OpenList("").Find(".empty-list a.button[data-variant='primary']");

        Assert.Equal(("Nouvelle recherche enregistrée", AppPaths.AdminNewSavedSearch), (Text(link), link.GetAttribute("href")));
    }

    // « Recherche des », every entity the advanced search returns, and « Paramétrable », whether the search has variable
    // conditions: each chosen in a list, presented as a tag removable alone, and asked to the API.
    [Fact]
    public void Filters_TheEntitySearched_AndWhetherTheSearchIsParameterized()
    {
        var page = OpenList("q=a&entity=Album&parameterized=true&filters=open");

        Assert.Contains(_api.Requested, requested => requested == "/admin/saved-searches?q=a&entity=Album&parameterized=true&page=1&pageSize=50");
        var entity = page.Find("select[name='entity']");
        Assert.Equal(["", .. AdvancedSearchAddress.Entities.Select(e => e.ToString())], entity.QuerySelectorAll("option").Select(option => option.GetAttribute("value")));
        Assert.Equal("Toutes", Text(entity.QuerySelector("option")!));
        Assert.Equal("Albums", Text(entity.QuerySelector("option[selected]")!));
        var parameterized = page.Find("select[name='parameterized']");
        Assert.Equal([("", "Toutes"), ("true", "Oui"), ("false", "Non")],
            parameterized.QuerySelectorAll("option").Select(option => (option.GetAttribute("value"), Text(option))));
        Assert.Equal("Oui", Text(parameterized.QuerySelector("option[selected]")!));
        Assert.Equal(
            [
                ("Recherche des : Albums", $"{AppPaths.AdminSavedSearches}?q=a&parameterized=true&filters=open"),
                ("Paramétrable : Oui", $"{AppPaths.AdminSavedSearches}?q=a&entity=Album&filters=open"),
            ],
            page.Find(".active-filters").QuerySelectorAll(".tag").Select(t => (Text(t.QuerySelector("span")!), t.QuerySelector("a")!.GetAttribute("href"))));
        // « Tout effacer » keeps the search, as in every list.
        Assert.Equal($"{AppPaths.AdminSavedSearches}?q=a", page.Find(".active-filters a:not(.tag-remove)").GetAttribute("href"));
    }

    [Fact]
    public void Empty_UnderTheFilters_OffersToClearThem()
    {
        _api.Answers["/admin/saved-searches"] = new Page<SavedSearchAdminListItem>([], 1, AdminListQuery.PageSize, 0);

        var empty = OpenList("entity=Genre").Find(".empty-list");

        Assert.Equal(("Aucune recherche enregistrée ne correspond à ces critères.", "Effacer les filtres", AppPaths.AdminSavedSearches),
            (Text(empty.QuerySelector("strong")!), Text(empty.QuerySelector("a.button")!), empty.QuerySelector("a.button")!.GetAttribute("href")));
    }

    // A search without result offers to clear the search, the entry kept, or to create a saved search, as every list does
    // (visuel/liste-albums/contenu.md, liste vide); its name being entered in the panel of the advanced search only, the button
    // does not promise the text searched.
    [Fact]
    public void Empty_UnderASearch_OffersToClearItOrToCreateASavedSearch()
    {
        _api.Answers["/admin/saved-searches"] = new Page<SavedSearchAdminListItem>([], 1, AdminListQuery.PageSize, 0);

        var empty = OpenList("q=Pirates&entry=P").Find(".empty-list");

        Assert.Equal("Aucune recherche enregistrée ne correspond à « Pirates ».", Text(empty.QuerySelector("strong")!));
        Assert.Equal(
            [("Effacer la recherche", $"{AppPaths.AdminSavedSearches}?entry=P"), ("Nouvelle recherche enregistrée", AppPaths.AdminNewSavedSearch)],
            empty.QuerySelectorAll("a.button").Select(button => (Text(button), button.GetAttribute("href"))));
    }

    // The column of the date of the last modification has the heading of the same column of the other lists.
    [Fact]
    public void Rows_TheHeadingsOfTheColumns()
    {
        Assert.Equal(
            ["Recherche", "Recherche des", "Modifiée", "Actions"],
            OpenList("").FindAll(".saved-search-row-head [role='columnheader']").Select(Text));
    }

    [Fact]
    public void Audience_TheActionOfItsAddress_ThenTheScreen()
    {
        OpenList("q=pir", recorded: true);

        Assert.Equal(["admin.saved-searches.search", "admin.saved-searches"], _audience.Functions);
    }

    // Opened from the list to be modified, the screen of the administration presents the criteria of the saved search, its
    // variable conditions marked, under its breadcrumb and its title, and saves it.
    [Fact]
    public void ASavedSearchOpened_PresentsItsCriteriaAndItsVariableConditions()
    {
        var page = OpenSaved(AppPaths.AdminEditSavedSearch(Pirates.Id));

        Assert.Equal("Modifier la recherche enregistrée", Text(page.Find("h1")));
        Assert.Equal(
            [("Administration", AppPaths.AdminHome), ("Recherches enregistrées", AppPaths.AdminSavedSearches), ("Modifier la recherche enregistrée", null)],
            page.FindAll(".advanced-search-page > nav li").Select(item => (Text(item), item.QuerySelector("a")?.GetAttribute("href"))));
        var rules = page.FindAll(".criteria-rule");
        Assert.Equal(2, rules.Count);
        Assert.Equal(["false", "true"], rules.Select(rule => rule.QuerySelector("button.criteria-variable")!.GetAttribute("aria-pressed")));
        Assert.Empty(page.FindAll(".advanced-search-results"));
        // « Tout effacer », to the blank screen of the same saved search, never to its criteria stored.
        Assert.Equal($"{AppPaths.AdminEditSavedSearch(Pirates.Id)}?entity=albums&version=7", page.Find(".criteria-clear").GetAttribute("href"));
        // The bar ends as that of an entry: « Annuler », back to the list, nothing saved (the list itself, none having been left
        // in this visit), then the save, the only main action of the screen, at its end.
        Assert.Equal(
            [("Rechercher", null, "secondary"), ("Optimiser", null, "secondary"), ("En clair", null, "secondary")],
            page.FindAll(".criteria-actions > .button").Select(button => (Text(button), button.GetAttribute("href"), button.GetAttribute("data-variant"))));
        Assert.Equal(
            [("Annuler", AppPaths.AdminSavedSearches, "secondary"), ("Enregistrer la recherche…", null, "primary")],
            page.FindAll(".criteria-actions > .criteria-entry-actions > .button").Select(button => (Text(button), button.GetAttribute("href"), button.GetAttribute("data-variant"))));
    }

    // In the consultation, the administrator's « Enregistrer la recherche… » stays secondary, after « En clair », « Rechercher »
    // the main action: no entry is open, nothing to cancel.
    [Fact]
    public void TheConsultation_KeepsRechercherAsItsMainAction()
    {
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        Assert.Equal(
            [("Rechercher", "primary"), ("Optimiser", "secondary"), ("En clair", "secondary"), ("Enregistrer la recherche…", "secondary")],
            page.FindAll(".criteria-actions > .button").Select(button => (Text(button), button.GetAttribute("data-variant"))));
        Assert.Empty(page.FindAll(".criteria-entry-actions"));
    }

    // A new search, which no list opened, has nothing to cancel: the screen is the advanced search itself.
    [Fact]
    public void ANewSearch_HasNoCancel()
    {
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria));

        Assert.DoesNotContain("Annuler", page.FindAll(".criteria-actions .button").Select(Text));
    }

    // The blank screen of a saved search, which « Tout effacer » leads to, has its own entity: never the criteria stored.
    [Fact]
    public void TheBlankScreenOfASavedSearch_IsNotItsCriteria()
    {
        var page = OpenSaved($"{AppPaths.AdminEditSavedSearch(Pirates.Id)}?entity=albums");

        Assert.Equal("Modifier la recherche enregistrée", Text(page.Find("h1")));
        Assert.Single(page.FindAll(".criteria-rule"));
        Assert.DoesNotContain(_api.Requested, requested => requested == $"/admin/saved-searches/{Pirates.Id}");
    }

    // The consultation opens no saved search: only the screen of the administration modifies one.
    [Fact]
    public void TheConsultation_OpensNoSavedSearch()
    {
        var page = Opened<AdvancedSearch>($"{AppPaths.AdvancedSearch}?saved={Pirates.Id}", _ => { });

        Assert.Equal("Recherche avancée", Text(page.Find("h1")));
        Assert.Single(page.FindAll(".criteria-rule"));
        Assert.DoesNotContain(_api.Requested, requested => requested.StartsWith("/admin/saved-searches", StringComparison.Ordinal));
    }

    // The saving of a saved search opened from its list carries its criteria to the panel without their having been searched:
    // neither the panel nor its closing searches them, a variable condition having no value.
    [Fact]
    public async Task TheSavingOfCriteriaNeverSearched_SearchesNothing()
    {
        var page = OpenSaved(AppPaths.AdminEditSavedSearch(Pirates.Id));

        await page.ClickAsync(() => page.FindAll(".criteria-entry-actions .button").Single(button => Text(button) == "Enregistrer la recherche…"));

        var saving = Services.GetRequiredService<NavigationManager>().Uri;
        Assert.EndsWith("&searched=no&save=open", saving, StringComparison.Ordinal);
        var panel = OpenSaved(saving);
        Assert.Single(panel.FindAll("dialog.side-panel"));
        Assert.Empty(panel.FindAll(".advanced-search-results"));
        var close = panel.FindAll(".side-panel-actions .button").Single(button => Text(button) == "Annuler").GetAttribute("href")!;
        Assert.EndsWith("&searched=no", close, StringComparison.Ordinal);
        var closed = OpenSaved(close);
        Assert.Equal(2, closed.FindAll(".criteria-rule").Count);
        Assert.Empty(closed.FindAll(".advanced-search-results"));
        Assert.DoesNotContain(_api.Written, written => written.Path.StartsWith("/catalog/search/albums", StringComparison.Ordinal));
    }

    // The criteria searched, unchanged, stay searched under the panel and once it is closed; changed, they are no longer those
    // searched.
    [Fact]
    public async Task TheSavingOfTheCriteriaSearched_KeepsThemSearched_UntilTheyChange()
    {
        _api.Write = (_, path, _) => Catalog(path);
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria));
        var navigation = Services.GetRequiredService<NavigationManager>();

        // A condition marked variable changes nothing of what is searched.
        await page.ClickAsync(() => page.FindAll(".criteria-variable")[0]);
        await page.ClickAsync(() => page.FindAll(".criteria-actions > .button").Single(button => Text(button) == "Enregistrer la recherche…"));
        Assert.DoesNotContain("searched=", navigation.Uri, StringComparison.Ordinal);
        Assert.EndsWith("&save=open", navigation.Uri, StringComparison.Ordinal);

        await page.ClickAsync(() => page.FindAll(".criteria-group-add .criteria-add")[0]);
        await page.ClickAsync(() => page.FindAll(".criteria-actions > .button").Single(button => Text(button) == "Enregistrer la recherche…"));
        Assert.EndsWith("&searched=no&save=open", navigation.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePanel_OfANewSavedSearch_ItsNameAndItsDescription()
    {
        var panel = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Variables: ["/conditions/1"], Saving: true)).Find("dialog.side-panel");

        Assert.Equal("Nouvelle recherche enregistrée", Text(panel.QuerySelector("h2")!));
        Assert.Equal(["saved-search-name"], panel.QuerySelectorAll("label:has(.field-note)").Select(label => label.GetAttribute("for")));
        Assert.Equal(
            [("Annuler", $"{AppPaths.AdvancedSearch}?entity=albums&criteria={Encoded(Criteria)}&variable=%2Fconditions%2F1"), ("Créer la recherche", null)],
            panel.QuerySelectorAll(".side-panel-actions .button").Select(button => (Text(button), button.GetAttribute("href"))));
    }

    // Under the description, what the criteria retain, to check that it is true to them, a variable condition asked at the replay
    // (visuel/listes/saisie-selon-l-entite.md).
    [Fact]
    public void ThePanel_SaysTheCriteriaInPlainWords_UnderTheDescription()
    {
        var panel = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Variables: ["/conditions/1"], Saving: true)).Find("dialog.side-panel");

        var explanation = panel.QuerySelector(".saved-search-explanation")!;
        Assert.Equal("En clair", Text(explanation.QuerySelector("h3")!));
        Assert.Equal(
            ["dont le titre contient « pirate » ;", "et dont le tome est compris entre valeurs demandées au rejeu."],
            explanation.QuerySelectorAll(".criteria-clear-lines > li").Select(Text));
    }

    // The explanation that cannot be read keeps nothing from being saved: the panel is presented without it, and the failure logged.
    [Fact]
    public void ThePanel_WhoseExplanationCannotBeRead_IsPresentedWithoutIt_TheFailureLogged()
    {
        // The schema read by the criteria, then, failing, by the panel.
        var read = 0;
        _api.Hold = (path, _) =>
        {
            if (path == "/catalog/search/schema" && ++read == 2)
                _api.Failures[path] = HttpStatusCode.ServiceUnavailable;
            return Task.CompletedTask;
        };

        var panel = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Variables: ["/conditions/1"], Saving: true)).Find("dialog.side-panel");

        Assert.Empty(panel.QuerySelectorAll(".saved-search-explanation"));
        Assert.NotNull(panel.QuerySelector("#saved-search-name"));
        var warning = Assert.Single(_panelLogger.Entries);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, warning.Level);
        Assert.IsType<Bdtheque.Frontend.Api.ApiProblemException>(warning.Exception);
    }

    private sealed class CapturingLogger : Microsoft.Extensions.Logging.ILogger<Bdtheque.Frontend.Components.Panels.SavedSearchPanelForm>
    {
        public List<(Microsoft.Extensions.Logging.LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception));
    }

    [Fact]
    public async Task ThePanel_CreatesTheSearchWithItsCriteriaAndItsVariableConditions_ThenLeadsToTheList()
    {
        _api.Write = (method, path, _) => (method.Method, path) switch
        {
            ("POST", "/admin/saved-searches") => FakeAdminApi.Json(_api.Answers[$"/admin/saved-searches/{Pirates.Id}"], HttpStatusCode.Created),
            _ => Catalog(path),
        };
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Variables: ["/conditions/1"], Saving: true));

        await page.InputAsync("#saved-search-name", "Albums de pirates");
        await page.InputAsync("#saved-search-description", "Par tome.");
        await page.SubmitAsync("form.side-panel-form");

        var body = _api.Written.Single(written => written.Path == "/admin/saved-searches").Body;
        Assert.Equal(("Albums de pirates", "Par tome.", "Album"),
            (body.GetProperty("name").GetString(), body.GetProperty("description").GetString(), body.GetProperty("entity").GetString()));
        Assert.Equal(["/conditions/1"], body.GetProperty("variables").EnumerateArray().Select(pointer => pointer.GetString()));
        Assert.Equal(2, body.GetProperty("criteria").GetProperty("conditions").GetArrayLength());
        Assert.EndsWith($"{AppPaths.AdminSavedSearches}?saved={Pirates.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("admin.saved-search.created", _audience.Functions);
    }

    [Fact]
    public async Task ThePanel_ModifiesTheSavedSearchWithItsVersion()
    {
        _api.Write = (method, path, _) => (method.Method, path) switch
        {
            ("PUT", _) => FakeAdminApi.Json(_api.Answers[$"/admin/saved-searches/{Pirates.Id}"]),
            _ => Catalog(path),
        };
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Pirates.Id, Saving: true, Administration: true));
        var panel = page.Find("dialog.side-panel");
        Assert.Equal(("Modifier la recherche enregistrée", "Albums de pirates"),
            (Text(panel.QuerySelector("h2")!), panel.QuerySelector("#saved-search-name")!.GetAttribute("value")));

        await page.InputAsync("#saved-search-name", "Pirates");
        await page.SubmitAsync("form.side-panel-form");

        var (method, path, body) = _api.Written.Single(written => written.Method == HttpMethod.Put);
        Assert.Equal((HttpMethod.Put, $"/admin/saved-searches/{Pirates.Id}", "Pirates", 7u),
            (method, path, body.GetProperty("content").GetProperty("name").GetString(), body.GetProperty("version").GetUInt32()));
        Assert.Equal(0, body.GetProperty("content").GetProperty("variables").GetArrayLength());
        Assert.Contains("admin.saved-search.saved", _audience.Functions);
    }

    // The criteria are those read when the saved search was opened: their saving is written under the version read with them,
    // even when the search was modified since (another tab), so that the API refuses it as a conflict rather than overwriting it.
    [Fact]
    public async Task ThePanel_SavesUnderTheVersionReadWithTheCriteria()
    {
        _api.Write = (method, path, _) => (method.Method, path) switch
        {
            ("PUT", _) => FakeAdminApi.Json(_api.Answers[$"/admin/saved-searches/{Pirates.Id}"]),
            _ => Catalog(path),
        };
        var page = OpenSaved(AppPaths.AdminEditSavedSearch(Pirates.Id));
        await page.ClickAsync(() => page.FindAll(".criteria-entry-actions .button").Single(button => Text(button) == "Enregistrer la recherche…"));
        var saving = Services.GetRequiredService<NavigationManager>().Uri;
        Assert.Contains("&version=7", saving, StringComparison.Ordinal);
        _api.Answers[$"/admin/saved-searches/{Pirates.Id}"] = new SavedSearchForm(
            Pirates.Id, new SavedSearchContent(Pirates.Name, Pirates.Description, EntityKind.Album, Criteria, []), 9);

        var panel = OpenSaved(saving);
        await panel.SubmitAsync("form.side-panel-form");

        Assert.Equal(7u, _api.Written.Single(written => written.Method == HttpMethod.Put).Body.GetProperty("version").GetUInt32());
    }

    // Modified meanwhile, the search reloaded presents the other modification, which prevails, its criteria too: the screen is
    // led to its criteria and variable conditions read again, under their version, the panel still open, nothing searched.
    [Fact]
    public async Task ThePanel_ReloadedAfterAConflict_PresentsTheCriteriaReadAgain_UnderTheirVersion()
    {
        _api.Write = (method, path, _) => (method.Method, path) switch
        {
            ("PUT", _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.Conflict),
            _ => Catalog(path),
        };
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Saved: Pirates.Id, Saving: true, Administration: true, Version: 7));
        await page.InputAsync("#saved-search-name", "Mes pirates");
        await page.SubmitAsync("form.side-panel-form");
        SearchCondition others = new SearchGroup(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, ["Corsaires"])]);
        _api.Answers[$"/admin/saved-searches/{Pirates.Id}"] = new SavedSearchForm(
            Pirates.Id, new SavedSearchContent("Corsaires", Pirates.Description, EntityKind.Album, others, ["/conditions/0"]), 9);

        await page.ClickAsync(() => page.FindAll(".error-actions .button").Single(button => Text(button) == "Recharger la fiche"));

        var address = Services.GetRequiredService<NavigationManager>().Uri;
        var reloaded = AdvancedSearchAddress.Parse(new Uri(address).Query);
        Assert.Equal((Json(others), 9u, true, false), (Json(reloaded.Criteria!), reloaded.Version, reloaded.Saving, reloaded.Searched));
        Assert.Equal(["/conditions/0"], reloaded.Variables!);
        // The address renders the panel anew, which offers what was typed in the one it replaces, under the name read again.
        var panel = OpenSaved(address).Find("dialog.side-panel");
        Assert.Equal("Corsaires", panel.QuerySelector("#saved-search-name")!.GetAttribute("value"));
        Assert.Contains("Votre saisie : Mes pirates", Text(Assert.Single(panel.QuerySelectorAll(".redo-line"))), StringComparison.Ordinal);
    }

    private static string Json(SearchCondition criteria) => System.Text.Json.JsonSerializer.Serialize(criteria, System.Text.Json.JsonSerializerOptions.Web);

    [Fact]
    public async Task ThePanel_ANameAlreadyTaken_IsRefusedAtTheName()
    {
        _api.Write = (method, path, _) => (method.Method, path) switch
        {
            ("POST", "/admin/saved-searches") => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "SavedSearch.NameAlreadyUsed", "/name"),
            _ => Catalog(path),
        };
        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Saving: true));
        await page.InputAsync("#saved-search-name", " albums de pirates ");

        await page.SubmitAsync("form.side-panel-form");

        var name = page.Find("#saved-search-name");
        Assert.Equal("true", name.GetAttribute("aria-invalid"));
        Assert.Contains("« albums de pirates »", Text(name.ParentElement!.QuerySelector(".field-error")!));
    }

    [Fact]
    public void ThePanel_IsOpenedForTheAdministratorAlone()
    {
        _authorization.SetNotAuthorized();

        var page = OpenSearch(new AdvancedSearchAddress(EntityKind.Album, Criteria, Saving: true));

        Assert.Empty(page.FindAll("dialog"));
    }

    private IRenderedComponent<AdminSavedSearches> OpenList(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminSavedSearches}?{criteria}");
        return Render<AdminSavedSearches>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    // The screen of the address: that of the consultation, or that of the administration.
    private IRenderedComponent<IComponent> OpenSearch(AdvancedSearchAddress address) =>
        address.Administration ? OpenSaved(address.Href()) : Opened<AdvancedSearch>(address.Href(), _ => { });

    // The screen of the administration at its address, the saved search modified given by its path.
    private IRenderedComponent<AdminSavedSearch> OpenSaved(string address)
    {
        var path = new Uri(new Uri("http://frontend"), address).AbsolutePath;
        var id = path == AppPaths.AdminNewSavedSearch ? (Guid?)null : Guid.Parse(path[(AppPaths.AdminSavedSearches.Length + 1)..]);
        return Opened<AdminSavedSearch>(address, parameters => parameters.Add(p => p.Id, id));
    }

    private IRenderedComponent<TPage> Opened<TPage>(string address, Action<ComponentParameterCollectionBuilder<TPage>> parameters)
        where TPage : IComponent
    {
        _api.Answers["/catalog/settings"] = new ApplicationSettings(AlbumLabelFormat.TitleSeriesVolume, DisplayCulture.FrenchFrance);
        Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return Render(parameters);
    }

    // The search of the screen, which finds nothing, and the records its criteria designate, none.
    private static HttpResponseMessage Catalog(string path) => path == "/catalog/search/designations"
        ? FakeAdminApi.Json(new List<SearchDesignation>())
        : FakeAdminApi.Json(new Page<AlbumCatalogListItem>([], 1, AdvancedSearchAddress.PageSize, 0));

    private static string Encoded(SearchCondition criteria) =>
        new AdvancedSearchAddress(EntityKind.Album, criteria).Href().Split("criteria=")[1];

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
