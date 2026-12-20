using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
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
/// The list of the publishers of the administration (visuel/listes/liste-par-liste.md): its rows, its count, its search, its
/// dialogs and its errors, told apart by role, link and text, never by appearance. What it shares with the list of the albums
/// (page beyond the last, pagination) is pinned by AdminAlbumsTests.
/// </summary>
public sealed class AdminPublishersTests : BunitContext, IDisposable
{
    private static readonly PublisherAdminListItem Casterman = new(
        Guid.Parse("01900000-0000-7000-8000-000000000001"), "Casterman", "https://www.casterman.com/",
        ["Écritures", "Fac-similé", "Univers d'auteurs"], 412, 2, new DateTimeOffset(2026, 9, 3, 8, 0, 0, TimeSpan.Zero), 41);

    // Named by a purchase intent only: no edition in the collection.
    private static readonly PublisherAdminListItem Dargaud = new(
        Guid.Parse("01900000-0000-7000-8000-000000000002"), "Dargaud", "https://dargaud.com/bd",
        ["Long courrier"], 0, 1, new DateTimeOffset(2026, 7, 21, 8, 0, 0, TimeSpan.Zero), 42);

    private static readonly PublisherAdminListItem Futuropolis = new(
        Guid.Parse("01900000-0000-7000-8000-000000000003"), "Futuropolis", null,
        [], 0, 0, new DateTimeOffset(2026, 2, 2, 8, 0, 0, TimeSpan.Zero), 43);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminPublishersTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([Casterman, Dargaud, Futuropolis], totalCount: 3);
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
    public void Heading_TheTitleTheNumberOfPublishersAndTheCreation()
    {
        var page = Open("");

        Assert.Equal(["Administration", "Éditeurs"], page.FindAll(".breadcrumb li").Select(item => item.TextContent.Trim()));
        Assert.Equal(("Éditeurs", "96"), (page.Find("h1").FirstChild!.TextContent.Trim(), Text(page.Find(".list-heading-count"))));
        Assert.Equal(AppPaths.AdminNewPublisher, page.Find(".list-heading a.button").GetAttribute("href"));
    }

    [Fact]
    public void Search_OnTheName_WithoutFilters()
    {
        var page = Open("q=dar");

        var form = page.Find("form.list-search");
        Assert.Equal(AppPaths.AdminPublishers, form.GetAttribute("action"));
        Assert.Equal(("q", "dar"), (form.QuerySelector("input[type='search']")!.GetAttribute("name"), form.QuerySelector("input[type='search']")!.GetAttribute("value")));
        Assert.Null(form.QuerySelector("button[aria-controls]"));
        Assert.Empty(page.FindAll(".active-filters"));
    }

    [Fact]
    public void Rows_TheNameItsCollectionsItsWebsiteAndItsCatalogue()
    {
        var page = Open("");
        var rows = page.FindAll(".publisher-row:not(.publisher-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            row.QuerySelector(".row-entry-detail") is { } collections ? Text(collections) : null,
            Text(row.QuerySelector(".publisher-website")!),
            Text(row.QuerySelector(".publisher-catalogue")!)));

        // The website without its scheme, « www. » nor final slash, announced as leaving the application. Its numbers in a
        // single column, each followed by what it counts, in the order of the entity types, an intent never one of the
        // editions; a zero is left out beside the others, and takes the dash of a missing data alone
        // (visuel/listes/liste-par-liste.md, visuel/charte-graphique/convivialite-et-efficacite.md). Under the name, a column of
        // a card, no collection shows nothing (#476).
        Assert.Equal(
            [
                ("Casterman", "Écritures, Fac-similé, Univers d'auteurs", "casterman.com, site externe", "3 collections · 412 éditions · 2 intentions"),
                ("Dargaud", "Long courrier", "dargaud.com/bd, site externe", "1 collection · 1 intention"),
                ("Futuropolis", null, "—Non renseigné", "—Ni collection, ni édition, ni intention"),
            ],
            rows);
        Assert.Equal("Catalogue", Text(page.Find(".publisher-row-head .publisher-catalogue")));
    }

    [Fact]
    public void Rows_MarkWhatIsMissing_ByThePresenceOfTheirAttribute()
    {
        // A boolean attribute of Blazor has no value: present when true, absent when false, which the styles select on.
        var rows = Open("").FindAll(".publisher-row:not(.publisher-row-head)").Select(row =>
            row.QuerySelector(".publisher-catalogue")!.HasAttribute("data-zero"));

        Assert.Equal([false, false, true], rows);
    }

    [Fact]
    public void Rows_LeadToTheEntryFormAndToTheWebsite_AndOpenTheirDialogsInTheList()
    {
        var rows = Open("q=c").FindAll(".publisher-row:not(.publisher-row-head)");
        var id = Casterman.Id;

        // « Modifier » alone opens the record: the entry of the row is no link (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(["Modifier «\u00A0Casterman\u00A0»"], rows[0].QuerySelectorAll($"a[href='{AppPaths.AdminEditPublisher(id)}']").Select(link => link.GetAttribute("aria-label")));
        Assert.Equal("Modifier «\u00A0Casterman\u00A0»", rows[0].QuerySelector(".publisher-actions a.button")!.GetAttribute("aria-label"));
        // The website, outside the application, opens beside it.
        var website = rows[0].QuerySelector(".publisher-website a")!;
        Assert.Equal(("https://www.casterman.com/", "_blank", "noopener noreferrer"),
            (website.GetAttribute("href"), website.GetAttribute("target"), website.GetAttribute("rel")));
        // Marked as leaving the application, the whole address in its tooltip, which an ellipsis may cut
        // (visuel/listes/liste-par-liste.md).
        Assert.Equal("https://www.casterman.com/", website.GetAttribute("title"));
        Assert.Equal("external-mark", website.LastElementChild?.ClassName);
        Assert.Equal(
            [
                ("Ouvrir le site web, site externe", "https://www.casterman.com/", "_blank"),
                ("Fusionner avec un autre éditeur…", $"{AppPaths.AdminPublishers}?q=c&merge={id}", null),
                ("Supprimer…", $"{AppPaths.AdminPublishers}?q=c&delete={id}", null),
            ],
            rows[0].QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"), item.GetAttribute("target"))));
    }

    [Fact]
    public void Rows_OfAPublisherWithoutWebsite_HaveNoWebsiteInTheirMenu()
    {
        var row = Open("").FindAll(".publisher-row:not(.publisher-row-head)")[2];

        Assert.Equal(
            ["Fusionner avec un autre éditeur…", "Supprimer…"],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(Text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("entry=D")]
    [InlineData("q=dar")]
    // No count, as in any list of the administration: its title gives the total of the collection, its pagination the
    // number of records of the list (#824).
    public void Summary_TheOrderAlone_WithoutCount(string criteria)
    {
        var summary = Open(criteria).Find(".list-summary");

        Assert.Equal(["Triés par nom"], summary.Children.Select(Text));
    }

    [Fact]
    public void Empty_ASearchWithoutResult_SaysItAndOffersToClearItOrToCreateThePublisher()
    {
        Answer([], totalCount: 0);

        var empty = Open("q=Zorglub").Find(".empty-list");

        Assert.Equal("Aucun éditeur ne correspond à « Zorglub ».", Text(empty.QuerySelector("strong")!));
        Assert.Equal("La recherche porte sur le nom de l'éditeur, sans tenir compte des majuscules ni des accents.", Text(empty.QuerySelector("strong + span")!));
        Assert.Equal(
            [("Effacer la recherche", AppPaths.AdminPublishers), ("Créer l'éditeur « Zorglub »", AppPaths.NewWithSearched(AppPaths.AdminNewPublisher, "Zorglub"))],
            empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Empty_WithoutAnyPublisher_OffersToCreateOne()
    {
        Answer([], totalCount: 0);

        var empty = Open("").Find(".empty-list");

        Assert.Equal("Aucun éditeur n'est encore enregistré.", Text(empty.QuerySelector("strong")!));
        Assert.Equal([("Nouvel éditeur", AppPaths.AdminNewPublisher)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Deletion_ADialogThatAnnouncesTheImpact_AndConfirmsWithTheVersionAndTheFingerprint()
    {
        var id = Futuropolis.Id;
        _api.Answers[$"/admin/publishers/{id}/deletion-impact"] = new DeletionImpact([], [], [new ImpactCount(EntityKind.PublisherCollection, 2)], [], "f1");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(("Supprimer cet éditeur ?", "Futuropolis"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La suppression est définitive.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Contains("2 collections", Text(dialog.QuerySelector(".deletion-impact")!));
        var form = dialog.QuerySelector("form[method='post']")!;
        Assert.Equal(
            [("Version", "43"), ("Fingerprint", "f1")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    [Fact]
    public void Deletion_RefusedWhileEditionsOrSeriesUseThePublisher_SaysWhatToDo()
    {
        var id = Casterman.Id;
        _api.Answers[$"/admin/publishers/{id}/deletion-impact"] = new DeletionImpact(
            [new ImpactCount(EntityKind.Edition, 412), new ImpactCount(EntityKind.Series, 3)], [], [], [], "f2");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal("Suppression impossible", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("L'éditeur est encore utilisé par :", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(
            [
                "412 éditions : rattachez-les à un autre éditeur, ou supprimez-les ;",
                "3 séries : retirez l'éditeur des valeurs de leurs nouvelles éditions.",
            ],
            dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
        Assert.Equal(["Fermer"], dialog.QuerySelectorAll(".dialog-actions .button").Select(Text));
    }

    [Fact]
    public void Deletion_RefusedWhileAPurchaseIntentTargetsAnEditionOfThePublisher_SaysWhatToDo_InTheSingular()
    {
        // fonctionnel/regles-metier/suppression-des-entites.md: an edition targeted is counted as its intent, and what to do
        // agrees with the number of records.
        var id = Casterman.Id;
        _api.Answers[$"/admin/publishers/{id}/deletion-impact"] = new DeletionImpact(
            [new ImpactCount(EntityKind.Edition, 1), new ImpactCount(EntityKind.PurchaseIntent, 1), new ImpactCount(EntityKind.SavedSearch, 1)],
            [], [], [], "f2");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(
            [
                "1 édition : rattachez-la à un autre éditeur, ou supprimez-la ;",
                "1 intention d'acquisition : rattachez son édition à un autre éditeur, ou retirez-la ;",
                "1 recherche enregistrée : retirez de ses critères l'éditeur et ses collections.",
            ],
            dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
    }

    // fonctionnel/regles-metier/fusion-des-fiches.md, fiches pressenties: before any search, the dialog proposes the records the
    // API finds resembling the record, as the dialog of every list does (pinned by AdminGenresTests).
    [Fact]
    public void Merge_BeforeAnySearch_ProposesTheRecordsThatResembleIt()
    {
        var path = $"/admin/publishers?resembling={Casterman.Id}&pageSize={MergeDialog.SuggestionCount}";
        _api.Answers[path] = new Page<PublisherAdminListItem>([Dargaud], 1, MergeDialog.SuggestionCount, 1);

        var dialog = Open($"merge={Casterman.Id}").Find("dialog");

        Assert.Equal("Éditeurs pressentis", Text(dialog.QuerySelector(".merge-suggestions")!));
        Assert.Equal(["Dargaud"], dialog.QuerySelectorAll(".merge-candidate strong").Select(Text));
        Assert.Contains("Ou recherchez l'autre éditeur par son nom.", dialog.QuerySelectorAll(".dialog-note").Select(Text));
        Assert.Contains(_api.Requested, requested => requested == path);
        Assert.Equal("true", dialog.QuerySelector("#publisher-merge-continue input[name='suggested']")!.GetAttribute("value"));
    }
    [Fact]
    public void Merge_ADialogThatSearchesTheOtherPublisher_AndContinuesWithTheOneChosen()
    {
        var dialog = Open($"merge={Casterman.Id}&mergeQ=a").Find("dialog");

        Assert.Equal("Fusionner deux éditeurs", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal(
            // Each candidate with its catalogue, as its row presents it, as the albums with their editions.
            [("Dargaud", "1 collection · 1 intention"), ("Futuropolis", "Ni collection, ni édition, ni intention")],
            dialog.QuerySelectorAll(".merge-candidate").Select(c => (Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!))));
        var next = dialog.QuerySelector("#publisher-merge-continue")!;
        Assert.Equal(AppPaths.AdminMergePublishers, next.GetAttribute("action"));
        Assert.Equal(Casterman.Id.ToString(), next.QuerySelector("input[name='publisher']")!.GetAttribute("value"));
        Assert.Contains(_api.Requested, path => path == "/admin/publishers?q=a&pageSize=11");
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/publishers"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".publisher-row"));
    }

    [Fact]
    public void Audience_TheActionOfItsCriteria_ThenTheScreen()
    {
        Open("q=dar&page=2", recorded: true);

        // The action of the list first, which displays the screen.
        Assert.Equal(["admin.publishers.page", "admin.publishers"], _audience.Functions);
    }

    [Fact]
    public void Navigation_ByInitial_KeepsTheSearch_ReturnsToTheFirstPage_AndMarksTheCurrentEntry()
    {
        var page = Open("q=dar&entry=D&page=2");

        Assert.Equal($"{AppPaths.AdminPublishers}?q=dar&entry=C", page.Find(".initial-navigation a[href*='entry=C']").GetAttribute("href"));
        Assert.Equal($"{AppPaths.AdminPublishers}?q=dar", page.Find(".initial-navigation a:first-child").GetAttribute("href"));
        Assert.Equal("D", Text(page.Find(".initial-navigation a[aria-current='page']")));
    }

    [Fact]
    public void Empty_AnEntryWithoutResult_OffersTheWholeList()
    {
        Answer([], totalCount: 0);

        var empty = Open("entry=X").Find(".empty-list");

        Assert.Equal("Aucun éditeur sous cette entrée.", Text(empty.QuerySelector("strong")!));
        Assert.Equal([("Tous les éditeurs", AppPaths.AdminPublishers)], empty.QuerySelectorAll("a").Select(link => (Text(link), link.GetAttribute("href"))));
    }

    [Fact]
    public void Audience_TheNavigationByInitial_ThenTheScreen()
    {
        Open("q=dar&entry=D", recorded: true);

        Assert.Equal(["admin.publishers.initial", "admin.publishers"], _audience.Functions);
    }

    private IRenderedComponent<AdminPublishers> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminPublishers}?{criteria}");
        return Render<AdminPublishers>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<PublisherAdminListItem> items, int totalCount) =>
        _api.Answers["/admin/publishers"] = new Page<PublisherAdminListItem>(items, 1, AdminListQuery.PageSize, totalCount);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
