using Bdtheque.Frontend.Components.Layout;
using Bdtheque.Frontend.Navigation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Layout;

/// <summary>
/// The headers and menus of the consultation and of the administration
/// (visuel/charte-graphique/apparence-propre-a-chaque-alternative.md; visuel/administration/en-tete-et-menu.md), told
/// apart by role, link and accessible name.
/// </summary>
public sealed class LayoutTests : BunitContext, IDisposable
{
    private static readonly RenderFragment Body = builder => builder.AddMarkupContent(0, "<p id=\"body\">content</p>");

    private readonly System.Globalization.CultureInfo _previous = System.Globalization.CultureInfo.CurrentCulture;
    private readonly Pages.FakeAdminApi _api = new(new Audience.FakeAudienceApi());

    public LayoutTests()
    {
        // The culture of the requests, which the numbers of the menu of the administration follow.
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        _api.AddServices(Services, new TestRequest());
    }

    void IDisposable.Dispose()
    {
        System.Globalization.CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void PublicLayout_FramesThePage_UnderTheHeaderOfTheConsultation()
    {
        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.NotNull(layout.Find("main #body"));
        var header = layout.Find("header.app-header");
        Assert.Equal(AppPaths.Home, header.QuerySelector("a.app-logo")?.GetAttribute("href"));
        Assert.NotNull(header.QuerySelector($"a[href='{AppPaths.Help}'][aria-label='Aide sur cette page']"));
    }

    [Fact]
    public void ConsultationMenu_LeadsToItsEntries_AndScrollsSideways()
    {
        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        var menu = layout.Find("app-scroll-row nav[aria-label='Menu de la consultation']");
        Assert.Equal(["Accueil", "Albums", "Séries", "Auteurs", "Intentions d'acquisition", "Recherche avancée"],
            menu.QuerySelectorAll("a").Select(link => link.TextContent.Trim()));
        Assert.Equal(
            [AppPaths.Home, AppPaths.Albums, AppPaths.Series, AppPaths.Authors, AppPaths.PurchaseIntents, AppPaths.AdvancedSearch],
            menu.QuerySelectorAll("a").Select(link => link.GetAttribute("href")));
    }

    [Fact]
    public void ConsultationMenu_MarksTheEntryOfTheCurrentPage()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(AppPaths.Home);

        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.Equal(["Accueil"], layout.FindAll("nav a[aria-current='page']").Select(link => link.TextContent.Trim()));
    }

    [Theory]
    [InlineData("/albums/0197a0b2-0000-7000-8000-000000000001", "Albums")]
    [InlineData("/authors/0197a0b2-0000-7000-8000-000000000001", "Auteurs")]
    public void ConsultationMenu_MarksTheEntryOfTheSection_OnTheRecordsUnderIt(string path, string entry)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.Equal([entry], layout.FindAll("nav a[aria-current='page']").Select(link => link.TextContent.Trim()));
    }

    // visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md: an arrow in the entry « Recherche avancée », which stays a link to
    // the screen of the criteria, opens the menu of the saved searches, each leading to its replay, the entity searched at its right.
    [Fact]
    public void ConsultationMenu_TheArrowOfTheAdvancedSearch_OpensTheSavedSearches_EachLeadingToItsReplay()
    {
        var first = Guid.Parse("01a247da-1ce4-79f5-ac77-6854bb3dd1e0");
        var second = Guid.Parse("01a247da-1ce4-79f5-ac77-6854bb3dd1e1");
        _api.Answers["/catalog/saved-searches?page=1&pageSize=100"] = new Bdtheque.Contracts.Catalog.Page<Bdtheque.Contracts.Search.SavedSearchListItem>(
        [
            new(first, "Albums de Gaule par tome", null, Bdtheque.Contracts.Enums.EntityKind.Album),
            new(second, "Séries à compléter", null, Bdtheque.Contracts.Enums.EntityKind.Series),
        ], 1, 100, 2);

        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        var entry = layout.Find($"nav li:has(> a[href='{AppPaths.AdvancedSearch}'])");
        var toggle = entry.QuerySelector("button.saved-searches-toggle")!;
        Assert.Equal("Recherches enregistrées", toggle.GetAttribute("aria-label"));
        var menu = layout.Find($"#{toggle.GetAttribute("popovertarget")}");
        Assert.Equal("auto", menu.GetAttribute("popover"));
        Assert.Equal("Recherches enregistrées", menu.QuerySelector(".saved-searches-heading")?.TextContent.Trim());
        Assert.Equal(
            [(AppPaths.SavedSearchReplay(first), "Albums de Gaule par tome", "Albums"), (AppPaths.SavedSearchReplay(second), "Séries à compléter", "Séries")],
            menu.QuerySelectorAll("a").Select(link => (link.GetAttribute("href"), link.QuerySelector(".saved-searches-name")!.TextContent.Trim(),
                link.QuerySelector(".saved-searches-entity")!.TextContent.Trim())));
    }

    // An entry per saved search, read page after page beyond the largest page the API gives.
    [Fact]
    public void ConsultationMenu_PresentsEverySavedSearch_BeyondASinglePage()
    {
        static Bdtheque.Contracts.Search.SavedSearchListItem Search(int index) =>
            new(Guid.Parse($"01a247da-1ce4-79f5-ac77-{index:000000000000}"), $"Recherche {index:000}", null, Bdtheque.Contracts.Enums.EntityKind.Album);
        _api.Answers["/catalog/saved-searches?page=1&pageSize=100"] = new Bdtheque.Contracts.Catalog.Page<Bdtheque.Contracts.Search.SavedSearchListItem>(
            [.. Enumerable.Range(1, 100).Select(Search)], 1, 100, 102);
        _api.Answers["/catalog/saved-searches?page=2&pageSize=100"] = new Bdtheque.Contracts.Catalog.Page<Bdtheque.Contracts.Search.SavedSearchListItem>(
            [.. Enumerable.Range(101, 2).Select(Search)], 2, 100, 102);

        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        var names = layout.FindAll(".saved-searches-menu .saved-searches-name").Select(name => name.TextContent.Trim()).ToList();
        Assert.Equal(102, names.Count);
        Assert.Equal("Recherche 102", names[^1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConsultationMenu_WithoutSavedSearch_OrWithoutTheirList_HasNoArrow_TheEntryStillLeadingToTheAdvancedSearch(bool failing)
    {
        _api.Answers["/catalog/saved-searches?page=1&pageSize=100"] = new Bdtheque.Contracts.Catalog.Page<Bdtheque.Contracts.Search.SavedSearchListItem>([], 1, 100, 0);
        if (failing)
            _api.Failures["/catalog/saved-searches"] = System.Net.HttpStatusCode.ServiceUnavailable;

        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.Empty(layout.FindAll(".saved-searches-toggle, [popover] a[href^='/advanced-search/saved/']"));
        Assert.NotNull(layout.Find($"nav a[href='{AppPaths.AdvancedSearch}']"));
    }

    [Fact]
    public void ConsultationHeader_SearchesFromAnyPage()
    {
        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body));

        var form = layout.Find("header form[role='search']");
        Assert.Equal("get", form.GetAttribute("method"));
        Assert.Equal(AppPaths.Search, form.GetAttribute("action"));
        var input = form.QuerySelector("input[type='search']")!;
        Assert.Equal("Rechercher", layout.Find($"label[for='{input.Id}']").TextContent.Trim());
        // Short enough to be read whole in the header of every theme (visuel/charte-graphique/apparence-propre-a-chaque-alternative.md, #822).
        Assert.Equal("Rechercher…", input.GetAttribute("placeholder"));
    }

    // No list behind the field of the header: its cross empties it, by resetting its form, right after it in the keyboard
    // path, named for assistive technologies (visuel/liste-albums/controles.md).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeaderSearch_ItsCrossEmptiesTheField_RightAfterIt(bool administration)
    {
        var form = (administration
            ? Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body)).Find("header form[role='search']")
            : Render<PublicLayout>(parameters => parameters.Add(p => p.Body, Body)).Find("header form[role='search']"));

        var cross = form.QuerySelector("input[type='search'] + .search-clear")!;
        Assert.Equal(("button", "reset", "Effacer la recherche"), (cross.LocalName, cross.GetAttribute("type"), cross.TextContent.Trim()));
    }

    [Fact]
    public void ConsultationHeader_LeavesTheSearchOut_ForAPageThatAsksIt_KeepingTheHelp()
    {
        var layout = Render<PublicLayout>(parameters => parameters.Add(p => p.Body, builder =>
        {
            builder.OpenComponent<NoHeaderSearch>(0);
            builder.CloseComponent();
        }));

        Assert.Empty(layout.FindAll("header form[role='search']"));
        Assert.NotNull(layout.Find($"header a[href='{AppPaths.Help}']"));
    }

    [Fact]
    public void AdminLayout_FramesThePage_UnderTheHeaderOfTheAdministration()
    {
        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.NotNull(layout.Find("main #body"));
        var header = layout.Find("header.app-header");
        Assert.Equal(AppPaths.AdminHome, header.QuerySelector("a.app-logo")?.GetAttribute("href"));
        Assert.Equal("Administration", header.QuerySelector(".admin-tag")?.TextContent.Trim());
        Assert.Equal(AppPaths.AdminSearch, header.QuerySelector("form[role='search']")?.GetAttribute("action"));
        Assert.NotNull(header.QuerySelector($"a[href='{AppPaths.Help}'][aria-label='Aide sur cette page']"));
        Assert.Equal("Aller à la consultation", header.QuerySelector($"a[href='{AppPaths.Home}']")?.TextContent.Trim());
    }

    // From any page, of the consultation as of the administration (fonctionnel/mesure-audience.md, Information et opposition):
    // each layout on its own, as a page has a single foot.
    [Theory]
    [InlineData(typeof(PublicLayout))]
    [InlineData(typeof(AdminLayout))]
    public void EveryPage_LeadsToTheInformationOnTheAudienceMeasurement(Type layoutType)
    {
        var layout = Render(builder =>
        {
            builder.OpenComponent(0, layoutType);
            builder.AddComponentParameter(1, nameof(LayoutComponentBase.Body), Body);
            builder.CloseComponent();
        });

        Assert.Equal("Mesure d'audience", layout.Find($"footer a[href='{AppPaths.AudienceInformation}']").TextContent.Trim());
    }

    [Fact]
    public void AdminMenu_IsAPanelOpenedByTheMenuButton_AndClosedByItsCross()
    {
        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        var toggle = layout.Find("header button.admin-menu-toggle");
        var panel = layout.Find($"#{toggle.GetAttribute("popovertarget")}");
        Assert.Equal("Menu", toggle.TextContent.Trim());
        Assert.Equal("auto", panel.GetAttribute("popover"));
        Assert.Equal("Plan de l'administration", panel.QuerySelector("nav")?.GetAttribute("aria-label"));
        var close = panel.QuerySelector("button[aria-label='Fermer le menu']")!;
        Assert.Equal(panel.Id, close.GetAttribute("popovertarget"));
        Assert.Equal("hide", close.GetAttribute("popovertargetaction"));
    }

    [Fact]
    // No creation of an edition, which is entered from its album (visuel/administration/en-tete-et-menu.md).
    public void AdminMenu_PresentsThePlanByGroups_WithoutCreation_AndLogsOutLast()
    {
        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        var plan = layout.Find("nav[aria-label=\"Plan de l'administration\"]");
        Assert.Equal(["Accueil", "Collection", "Auteurs et éditeurs", "Référentiels", "Consultation", "Réglages"],
            plan.QuerySelectorAll(".admin-menu-group-title").Select(title => title.TextContent.Trim()));
        Assert.Equal(
            ["Tableau de bord", "Séries", "Albums", "Éditions", "Intentions d'acquisition", "Auteurs", "Éditeurs",
                "Genres", "Univers", "Recherches enregistrées", "Paramétrage", "Statistiques privées", "Journal des modifications"],
            plan.QuerySelectorAll("a > span:first-child").Select(entry => entry.TextContent.Trim()));
        Assert.Equal(AppPaths.AdminHome, plan.QuerySelector("a")?.GetAttribute("href"));
        // The logout last, after a rule: a form posted to its page, never a link that any page could follow.
        var logout = plan.QuerySelector("hr + form")!;
        Assert.Equal(("post", AppPaths.AdminLogout), (logout.GetAttribute("method"), logout.GetAttribute("action")));
        Assert.Equal("Se déconnecter", logout.QuerySelector("button[type='submit']")?.TextContent.Trim());
        Assert.Equal("admin-logout", logout.QuerySelector("input[name='_handler']")?.GetAttribute("value"));
    }

    [Fact]
    public void AdminMenu_GivesTheNumberOfRecordsOfTheEntriesThatLeadToAList()
    {
        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        var counts = layout.FindAll("nav a").Where(link => link.QuerySelector(".admin-menu-count") is not null)
            .Select(link => (link.QuerySelector("span")!.TextContent.Trim(), string.Join(" ", link.QuerySelector(".admin-menu-count")!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
        Assert.Equal(
            [("Séries", "412"), ("Albums", "2 847"), ("Éditions", "2 913"), ("Intentions d'acquisition", "18"), ("Auteurs", "1 106"),
                ("Éditeurs", "96"), ("Genres", "24"), ("Univers", "37"), ("Recherches enregistrées", "5")],
            counts.ToList());
    }

    [Fact]
    public void AdminMenu_WithoutTheNumbers_StillLeadsEverywhere()
    {
        _api.Failures["/admin/record-counts"] = System.Net.HttpStatusCode.ServiceUnavailable;

        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.Empty(layout.FindAll(".admin-menu-count"));
        Assert.Equal(13, layout.FindAll("nav[aria-label=\"Plan de l'administration\"] a").Count);
    }

    [Fact]
    public void AdminMenu_MarksTheEntryOfTheCurrentPage()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(AppPaths.AdminHome);

        var layout = Render<AdminLayout>(parameters => parameters.Add(p => p.Body, Body));

        Assert.Equal(["Tableau de bord"], layout.FindAll("nav a[aria-current='page']").Select(link => link.TextContent.Trim()));
    }
}
