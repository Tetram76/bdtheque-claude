using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Frontend.Components.Controls;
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
/// The list of the universes of the administration (visuel/listes/liste-par-liste.md): its rows in the order of the hierarchy,
/// each in retreat under its parent, and the side panel of a universe over the list (visuel/listes/saisie-selon-l-entite.md),
/// told apart by role, link and text, never by appearance. What it shares with the other lists (dialogs, empty list, errors of
/// the list) is pinned by AdminPublishersTests and AdminGenresTests.
/// </summary>
public sealed class AdminUniversesTests : BunitContext, IDisposable
{
    private static readonly UniverseListItem PrattItem = new(Guid.Parse("01900000-0000-7000-8000-000000000001"), "Univers Hugo Pratt", null, null);
    private static readonly UniverseListItem CortoItem = new(Guid.Parse("01900000-0000-7000-8000-000000000002"), "Corto Maltese", PrattItem.Id, PrattItem.Name);
    private static readonly DateTimeOffset January = new(2026, 1, 12, 9, 30, 0, TimeSpan.Zero);

    private static readonly UniverseAdminListItem Pratt = Row(PrattItem, [], 31, 4, 3, 41);
    private static readonly UniverseAdminListItem Corto = Row(CortoItem, [PrattItem], 18, 1, 1, 42);
    private static readonly UniverseAdminListItem Antilles = Row(
        new(Guid.Parse("01900000-0000-7000-8000-000000000003"), "Les Antilles", CortoItem.Id, CortoItem.Name), [PrattItem, CortoItem], 4, 0, 0, 43);
    private static readonly UniverseAdminListItem Cities = Row(
        new(Guid.Parse("01900000-0000-7000-8000-000000000004"), "Les Cités obscures", null, null), [], 14, 1, 0, 44);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminUniversesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        // The pages of the administration are only ever served to the authenticated administrator (Pages/Admin/_Imports.razor).
        AddAuthorization().SetAuthorized("admin");
        Services.AddScoped<RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        // The panel of a universe is rendered by its circuit (InteractiveServer), which its frame marks.
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        JSInterop.Mode = JSRuntimeMode.Loose;
        Answer([Pratt, Corto, Antilles, Cities], totalCount: 4);
        _api.Answers[$"/admin/universes/{Corto.Id}"] = new UniverseForm(
            Corto.Id, "Corto Maltese", "Les voyages du marin.", PrattItem.Id, new UniverseInHierarchy(PrattItem, []), January, January, 42);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void Heading_TheTitleTheNumberOfUniversesAndThePanelOfANewOne()
    {
        var page = Open("q=c");

        Assert.Equal(("Univers", "37"), (page.Find("h1").FirstChild!.TextContent.Trim(), Text(page.Find(".list-heading-count"))));
        Assert.Equal(("Nouvel univers", $"{AppPaths.AdminUniverses}?q=c&new=open"),
            (Text(page.Find(".list-heading a.button")), page.Find(".list-heading a.button").GetAttribute("href")));
        Assert.Equal(["Chaque univers suivi de ses sous-univers, dont il compte les séries et albums"], page.Find(".list-summary").Children.Select(Text));
    }

    [Fact]
    public void Rows_InRetreatUnderTheirParent_WithTheirContent_InASingleColumn()
    {
        var page = Open("");
        var rows = page.FindAll(".universe-row:not(.universe-row-head)").Select(row => (
            Text(row.QuerySelector(".row-entry")!),
            row.GetAttribute("data-depth"),
            Text(row.QuerySelector(".universe-content")!)));

        // Each number followed by what it counts, the series before the albums, then the sub-universes
        // (fonctionnel/presentation/ordre-des-types-de-fiche.md); a zero is left out beside the others
        // (visuel/listes/liste-par-liste.md).
        Assert.Equal(
            [
                ("Univers Hugo Pratt", "0", "4 séries · 31 albums · 3 sous-univers"),
                ("Corto Maltese", "1", "1 série · 18 albums · 1 sous-univers"),
                ("Les Antilles", "2", "4 albums"),
                ("Les Cités obscures", "0", "1 série · 14 albums"),
            ],
            rows);
        Assert.Equal("Contenu", Text(page.Find(".universe-row-head .universe-content")));
    }

    [Fact]
    public void Rows_OfAnEmptyUniverse_TheDashOfAMissingData_MarkedAsAZero()
    {
        // A boolean attribute of Blazor has no value: present when true, absent when false, which the styles select on: on
        // two lines, a zero is withdrawn (visuel/charte-graphique/convivialite-et-efficacite.md, nombre nul).
        var empty = Row(new(Guid.Parse("01900000-0000-7000-8000-000000000005"), "Les Terres creuses", null, null), [], 0, 0, 0, 45);
        Answer([Cities, empty], totalCount: 2);

        var rows = Open("").FindAll(".universe-row:not(.universe-row-head) .universe-content")
            .Select(cell => (Text(cell), cell.HasAttribute("data-zero")));

        Assert.Equal([("1 série · 14 albums", false), ("—Ni série, ni album, ni sous-univers", true)], rows);
    }

    [Fact]
    public void Rows_WhoseParentIsNotOnThePage_NameTheirAncestors()
    {
        Answer([Antilles, Cities], totalCount: 2);

        var rows = Open("q=les").FindAll(".universe-row:not(.universe-row-head)");

        // Found without its ancestors, a sub-universe is no longer in retreat, and says where it belongs.
        Assert.Equal(("0", "Univers Hugo Pratt › Corto Maltese"), (rows[0].GetAttribute("data-depth"), Text(rows[0].QuerySelector(".universe-path")!)));
        Assert.Null(rows[1].QuerySelector(".universe-path"));
    }

    [Fact]
    public void Rows_OpenThePanelAndTheirDialogsInTheList()
    {
        var row = Open("q=c").FindAll(".universe-row:not(.universe-row-head)")[1];
        var id = Corto.Id;

        Assert.Equal($"{AppPaths.AdminUniverses}?q=c&edit={id}", row.QuerySelector(".universe-actions a.button")!.GetAttribute("href"));
        // « Modifier » alone opens the record: the entry of the row is no link (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(["Modifier «\u00A0Corto Maltese\u00A0»"], row.QuerySelectorAll($"a[href='{AppPaths.AdminUniverses}?q=c&edit={id}']").Select(link => link.GetAttribute("aria-label")));
        Assert.Equal(
            [
                ("Voir dans la consultation", AppPaths.UniverseRecord(id)),
                ("Fusionner avec un autre univers…", $"{AppPaths.AdminUniverses}?q=c&merge={id}"),
                ("Supprimer…", $"{AppPaths.AdminUniverses}?q=c&delete={id}"),
            ],
            row.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href"))));
    }

    [Fact]
    public void Panel_OfAUniverse_ItsFieldsItsParentWithItsAncestorsAndItsDates()
    {
        var page = Open($"q=c&edit={Corto.Id}");
        var panel = page.Find("dialog.side-panel");

        Assert.Equal("Modifier l'univers", Text(panel.QuerySelector("h2")!));
        Assert.Equal("Corto Maltese", panel.QuerySelector("#universe-name")!.GetAttribute("value"));
        // The name alone is required, the parent and the description being optional (visuel/saisie-album/contenu.md, mentions).
        Assert.Equal(["universe-name"], panel.QuerySelectorAll("label:has(.field-note)").Select(label => label.GetAttribute("for")));
        Assert.Equal("(obligatoire)", Text(panel.QuerySelector("label[for='universe-name'] .field-note")!));
        Assert.Equal("Les voyages du marin.", panel.QuerySelector("#universe-description")!.GetAttribute("value"));
        Assert.Equal("Univers Hugo Pratt", panel.QuerySelector(".record-picker input[role='combobox']")!.GetAttribute("value"));
        // No help under any field (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Null(panel.QuerySelector(".field-help"));
        // The dates at the top of the panel, above its first field.
        Assert.Equal("Univers créé le 12/01/2026 10:30.", Text(panel.QuerySelector(".side-panel-body > :first-child")!));
        Assert.Equal(
            [("Annuler", $"{AppPaths.AdminUniverses}?q=c"), ("Enregistrer", null)],
            panel.QuerySelectorAll(".side-panel-actions .button").Select(button => (Text(button), button.GetAttribute("href"))));
        // The name gets the focus at the opening, its tabindex declared: without it, Blazor, which focuses the field after an
        // enhanced navigation, would take it out of the keyboard path (#443).
        Assert.Equal([("universe-name", "0")], panel.QuerySelectorAll("[autofocus]").Select(input => (input.Id, input.GetAttribute("tabindex"))));
        Assert.Equal("true", page.Find("form.side-panel-form").GetAttribute("data-interactive"));
    }

    [Fact]
    public void Panel_OfANewUniverse_AtTheTopOfTheHierarchyByDefault()
    {
        var panel = Open("new=open").Find("dialog.side-panel");

        Assert.Equal("Nouvel univers", Text(panel.QuerySelector("h2")!));
        Assert.Equal("", panel.QuerySelector(".record-picker input[role='combobox']")!.GetAttribute("value") ?? "");
        Assert.Null(panel.QuerySelector(".field-help"));
        Assert.Null(panel.QuerySelector(".side-panel-dates"));
        Assert.Equal(["Annuler", "Créer l'univers"], panel.QuerySelectorAll(".side-panel-actions .button").Select(Text));
    }

    [Fact]
    public async Task Panel_SavesTheUniverseWithItsVersion_ThenLeadsBackToTheList()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(_api.Answers[$"/admin/universes/{Corto.Id}"]);
        var page = Open($"q=c&edit={Corto.Id}", recorded: true);

        await page.InputAsync("#universe-name", "Corto");
        await page.SubmitAsync("form.side-panel-form");

        var written = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Put, $"/admin/universes/{Corto.Id}", "Corto", "Les voyages du marin.", PrattItem.Id.ToString(), 42u),
            (written.Method, written.Path, written.Body.GetProperty("name").GetString(), written.Body.GetProperty("description").GetString(),
                written.Body.GetProperty("parentId").GetString(), written.Body.GetProperty("version").GetUInt32()));
        // Back to the list, with its criteria, which signals the universe saved (visuel/listes/principes-communs.md, fiche enregistrée).
        Assert.EndsWith($"{AppPaths.AdminUniverses}?q=c&saved={Corto.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("admin.universe.saved", _audience.Functions);
    }

    // The parent created on the spot, by the field of the panel (ParentUniverseFieldTests): sent by its name, under the key the
    // universe cites it by, and created with it.
    [Fact]
    public async Task Panel_AParentCreatedOnTheSpot_IsCreatedWithTheUniverse()
    {
        var created = new NewUniverse(Guid.NewGuid(), "Mers du Sud");
        _api.Write = (_, _, _) => FakeAdminApi.Json(_api.Answers[$"/admin/universes/{Corto.Id}"]);
        var page = Open($"edit={Corto.Id}", recorded: true);
        var field = page.FindComponent<ParentUniverseField>();

        await field.InvokeAsync(() => field.Instance.NewParentChanged.InvokeAsync(created));
        await field.InvokeAsync(() => field.Instance.ValueChanged.InvokeAsync(new RecordOption(created.Key, created.Name, null)));
        await page.SubmitAsync("form.side-panel-form");

        var body = Assert.Single(_api.Written).Body;
        Assert.Equal(created.Key.ToString(), body.GetProperty("parentId").GetString());
        var sent = Assert.Single(body.GetProperty("newRecords").GetProperty("universes").EnumerateArray());
        Assert.Equal((created.Key.ToString(), "Mers du Sud"), (sent.GetProperty("key").GetString(), sent.GetProperty("name").GetString()));
        Assert.Contains("admin.universe.parent-created", _audience.Functions);
    }

    // As on an entry form (visuel/listes/saisie-selon-l-entite.md, #411): the error at the top of the panel, the field it
    // designates bordered with its text under it, and brought into view, focused, by the script of the entry forms.
    [Fact]
    public async Task Panel_AParentThatWouldMakeACycle_IsRefusedInPlace_WithItsReason()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(
            ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Universe.HierarchyCycle", "/parentId");
        var reveal = JSInterop.SetupModule(module => module.Identifier == "import" && ((string)module.Arguments[0]!).EndsWith("entry-form.js"))
            .SetupVoid("revealProblem", _ => true);
        var page = Open($"edit={Corto.Id}");

        await page.InputAsync("#universe-description", "Un marin.");
        await page.SubmitAsync("form.side-panel-form");

        var panel = page.Find("dialog.side-panel");
        var parent = panel.QuerySelector(".record-picker input[role='combobox']")!;
        Assert.Equal("Ni lui-même, ni l'un de ses sous-univers.", Text(panel.QuerySelector(".record-picker")!.ParentElement!.QuerySelector(".field-error")!));
        Assert.Equal(["universe-parent"], panel.QuerySelectorAll("[aria-invalid='true']").Select(input => input.Id));
        Assert.Equal("Un univers ne peut pas être rangé sous lui-même, ni sous l'un de ses sous-univers.",
            Text(panel.QuerySelector("[data-error-category='business'] [data-error-text]")!));
        Assert.Single(reveal.Invocations);
    }

    [Fact]
    public async Task Panel_ANameRequired_IsRefusedAtTheName()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Universe.NameRequired", "/name");
        var page = Open("new=open");

        await page.InputAsync("#universe-description", "Un marin.");
        await page.SubmitAsync("form.side-panel-form");

        var name = page.Find("#universe-name");
        Assert.Equal("true", name.GetAttribute("aria-invalid"));
        Assert.Equal("Obligatoire.", Text(name.ParentElement!.QuerySelector(".field-error")!));
    }

    // visuel/saisie-album/contenu.md, rien à enregistrer (decisions of the user, #909).
    [Fact]
    public async Task Panel_ItsSavingIsAccessible_OnlyWhileADatumDiffersFromWhatWasRead()
    {
        var page = Open($"edit={Corto.Id}");
        Assert.False(CanSave(page));

        await page.InputAsync("#universe-name", "Autre");
        Assert.True(CanSave(page));

        await page.InputAsync("#universe-name", "Corto Maltese");
        Assert.False(CanSave(page));

        await page.SubmitAsync("form.side-panel-form");
        Assert.Empty(_api.Written);
    }

    [Fact]
    public async Task Panel_ItsCreationIsAccessible_OnlyOnceSomethingIsEntered_TheTextSearchedIncluded()
    {
        Answer([], totalCount: 0);
        Assert.False(CanSave(Open("new=open")));

        var page = Open("q=Zorglub&new=open");
        Assert.True(CanSave(page));

        await page.InputAsync("#universe-name", "");
        Assert.False(CanSave(page));
    }

    private static bool CanSave<TPage>(IRenderedComponent<TPage> page) where TPage : IComponent =>
        !page.Find(".side-panel-actions button[type=submit]").HasAttribute("disabled");

    [Fact]
    public async Task Panel_ANameAlreadyTakenUnderTheParent_IsRefusedAtTheName()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Universe.NameAlreadyUsed", "/name");
        var page = Open("new=open");
        await page.InputAsync("#universe-name", " star wars ");

        await page.SubmitAsync("form.side-panel-form");

        var panel = page.Find("dialog.side-panel");
        Assert.Equal("true", panel.QuerySelector("#universe-name")!.GetAttribute("aria-invalid"));
        Assert.Equal(
            "« star wars » est déjà pris sous ce parent : deux noms qui ne diffèrent que par la casse ou les accents désignent le même univers.",
            Text(panel.QuerySelector("#universe-name")!.ParentElement!.QuerySelector(".field-error")!));
        Assert.Equal("Saisie à corriger", Text(panel.QuerySelector("[data-error-category='business'] [data-error-label]")!));

        // The message cites the name refused, whatever is typed since (visuel/saisie-album/contenu.md, #909).
        await page.InputAsync("#universe-name", "Autre");
        Assert.StartsWith("« star wars » est déjà pris", Text(page.Find("#universe-name").ParentElement!.QuerySelector(".field-error")!));
    }

    // Deleted meanwhile, or its parent: nothing saved, what was typed staying in the panel, which offers to reload it.
    [Fact]
    public async Task Panel_AUniverseDeletedMeanwhile_OffersToReloadIt()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.NotFound);
        var page = Open($"edit={Corto.Id}");
        await page.InputAsync("#universe-name", "Corto");

        await page.SubmitAsync("form.side-panel-form");

        var error = page.Find("dialog.side-panel [data-error-category='functional']");
        Assert.Equal("L'univers, ou son univers parent, a été supprimé entre-temps : rien n'a été enregistré.",
            Text(error.QuerySelector("[data-error-text]")!));
        Assert.Equal(["Recharger la fiche"], error.QuerySelectorAll(".error-actions .button").Select(Text));
        Assert.Equal("Corto", page.Find("#universe-name").GetAttribute("value"));
    }

    [Fact]
    public async Task Panel_CreatesTheUniverse_ThenLeadsBackToTheList()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(_api.Answers[$"/admin/universes/{Corto.Id}"], HttpStatusCode.Created);
        var page = Open("new=open", recorded: true);

        await page.InputAsync("#universe-name", "Les Scorpions du désert");
        await page.SubmitAsync("form.side-panel-form");

        var written = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Post, "/admin/universes", "Les Scorpions du désert"), (written.Method, written.Path, written.Body.GetProperty("name").GetString()));
        Assert.EndsWith($"{AppPaths.AdminUniverses}?saved={Corto.Id}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("admin.universe.created", _audience.Functions);
    }

    [Fact]
    public void Panel_OfAUniverseDeletedMeanwhile_IsNotOpened()
    {
        var page = Open($"edit={Guid.NewGuid()}");

        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal(4, page.FindAll(".universe-row:not(.universe-row-head)").Count);
    }

    // visuel/saisie-album/contenu.md, données modifiées (#355): each datum of the panel, its parent included, marked once changed.
    [Fact]
    public async Task Datum_ChangedSinceTheReading_IsMarkedAfterItsLabel_UntilSetBackToWhatWasRead()
    {
        var page = Open($"edit={Corto.Id}");
        var field = page.FindComponent<ParentUniverseField>();

        await page.InputAsync("#universe-name", "Corto");
        await field.InvokeAsync(() => field.Instance.ValueChanged.InvokeAsync(null));

        Assert.Equal(["universe-name", "universe-parent"], page.FindAll("label:has(.modified-mark)").Select(label => label.GetAttribute("for")));

        await page.InputAsync("#universe-name", "Corto Maltese");

        Assert.Equal(["universe-parent"], page.FindAll("label:has(.modified-mark)").Select(label => label.GetAttribute("for")));
    }

    [Fact]
    public async Task NewUniverse_HasNoMark_AllOfItBeingNew()
    {
        var page = Open("new=open");

        await page.InputAsync("#universe-name", "Mu");
        await page.InputAsync("#universe-description", "Le continent perdu.");

        Assert.Empty(page.FindAll(".modified-mark"));
    }

    // visuel/saisie-album/contenu.md (#329): the universe reloaded within the panel, its name, its parent and its description
    // typed offered again under each, where they differ from the universe reloaded, and taken back.
    [Fact]
    public async Task Reload_AfterAModificationMeanwhile_OffersAgainWhatWasTyped_EachTakenBack()
    {
        var cities = new RecordOption(Cities.Id, "Les Cités obscures", null);
        var page = Open($"edit={Corto.Id}");
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.Conflict);
        await page.InputAsync("#universe-name", "Corto");
        await page.InputAsync("#universe-description", "Le marin.");
        var field = page.FindComponent<ParentUniverseField>();
        await field.InvokeAsync(() => field.Instance.ValueChanged.InvokeAsync(cities));
        await page.SubmitAsync("form.side-panel-form");
        // The other modification renamed the universe and moved it to the top of the hierarchy.
        _api.Answers[$"/admin/universes/{Corto.Id}"] = new UniverseForm(
            Corto.Id, "Corto Maltese, le marin", "Les voyages du marin.", null, null, January, January, 43);

        await page.ClickAsync(".side-panel .error-actions .button");

        Assert.Empty(page.FindAll(".side-panel [data-error-category]"));
        Assert.Equal(("Corto Maltese, le marin", ""),
            (page.Find("#universe-name").GetAttribute("value"), page.Find(".record-picker input[role='combobox']").GetAttribute("value") ?? ""));
        Assert.Equal(
            [("universe-name-redo", "Votre saisie : Corto"), ("universe-parent-redo", "Votre saisie : Les Cités obscures"), ("universe-description-redo", "Votre saisie : Le marin.")],
            page.FindAll(".redo-line").Select(line => (line.Id, Text(line.QuerySelector("span")!))));

        foreach (var redo in new[] { "#universe-name-redo", "#universe-parent-redo", "#universe-description-redo" })
            await page.ClickAsync(() => page.Find(redo).QuerySelectorAll("button")[0]);

        Assert.Empty(page.FindAll(".redo-line"));
        Assert.Equal(("Corto", "Les Cités obscures", "Le marin."),
            (page.Find("#universe-name").GetAttribute("value"), page.Find(".record-picker input[role='combobox']").GetAttribute("value"),
                page.Find("#universe-description").GetAttribute("value")));
        Assert.Equal(["universe-name", "universe-parent", "universe-description"], page.FindAll("label:has(.modified-mark)").Select(label => label.GetAttribute("for")));

        _api.Write = (_, _, _) => FakeAdminApi.Json(_api.Answers[$"/admin/universes/{Corto.Id}"]);
        await page.SubmitAsync("form.side-panel-form");

        var body = _api.Written[^1].Body;
        Assert.Equal((Cities.Id.ToString(), 43u), (body.GetProperty("parentId").GetString(), body.GetProperty("version").GetUInt32()));
    }

    [Fact]
    public void Empty_ASearchWithoutResult_OffersToCreateTheUniverseSearched_InThePanel()
    {
        Answer([], totalCount: 0);

        var empty = Open("q=Mu").Find(".empty-list");
        Assert.Equal("La recherche porte sur le nom de l'univers, sans tenir compte des majuscules ni des accents.", Text(empty.QuerySelector("strong + span")!));
        var link = empty.QuerySelector("a.button[data-variant='primary']")!;
        Assert.Equal(("Créer l'univers « Mu »", $"{AppPaths.AdminUniverses}?q=Mu&new=open"), (Text(link), link.GetAttribute("href")));

        Assert.Equal("Mu", Open("q=Mu&new=open").Find("#universe-name").GetAttribute("value"));
    }

    [Fact]
    public void Deletion_RefusedWhileTheUniverseHasSubUniverses_SaysWhatToDo()
    {
        var id = Pratt.Id;
        _api.Answers[$"/admin/universes/{id}/deletion-impact"] = new DeletionImpact([new ImpactCount(EntityKind.Universe, 3)], [], [], [], "f1");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal(("Suppression impossible", "Univers Hugo Pratt"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("L'univers est encore utilisé par :", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["3 univers : rangez-les sous un autre univers, ou supprimez-les."], dialog.QuerySelectorAll(".deletion-refusal li").Select(Text));
    }

    [Fact]
    public void Deletion_OfAUniverseWithoutSubUniverse_AnnouncesTheAlbumsAndSeriesItLeaves_AndConfirmsWithItsVersion()
    {
        var id = Antilles.Id;
        _api.Answers[$"/admin/universes/{id}/deletion-impact"] = new DeletionImpact([], [new ImpactCount(EntityKind.Album, 4)], [], [], "f2");

        var dialog = Open($"delete={id}").Find("dialog");

        Assert.Equal("Supprimer cet univers ?", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal("La suppression est définitive.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Contains("4 albums", Text(dialog.QuerySelector(".deletion-impact")!));
        Assert.Equal(
            [("Version", "43"), ("Fingerprint", "f2")],
            dialog.QuerySelectorAll("form[method='post'] input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
    }

    // fonctionnel/regles-metier/fusion-des-fiches.md, fiches pressenties: before any search, the dialog proposes the records the
    // API finds resembling the record, as the dialog of every list does (pinned by AdminGenresTests).
    [Fact]
    public void Merge_BeforeAnySearch_ProposesTheRecordsThatResembleIt()
    {
        var path = $"/admin/universes?resembling={Cities.Id}&pageSize={MergeDialog.SuggestionCount}";
        _api.Answers[path] = new Page<UniverseAdminListItem>([Pratt], 1, MergeDialog.SuggestionCount, 1);

        var dialog = Open($"merge={Cities.Id}").Find("dialog");

        Assert.Equal("Univers pressentis", Text(dialog.QuerySelector(".merge-suggestions")!));
        Assert.Equal(["Univers Hugo Pratt"], dialog.QuerySelectorAll(".merge-candidate strong").Select(Text));
        Assert.Contains("Ou recherchez l'autre univers par son nom.", dialog.QuerySelectorAll(".dialog-note").Select(Text));
        Assert.Contains(_api.Requested, requested => requested == path);
        Assert.Equal("true", dialog.QuerySelector("#universe-merge-continue input[name='suggested']")!.GetAttribute("value"));
    }
    [Fact]
    public void Merge_ADialogThatSearchesTheOtherUniverse_EachCandidateWithItsPlaceInTheHierarchy()
    {
        var dialog = Open($"merge={Cities.Id}&mergeQ=o").Find("dialog");

        Assert.Equal("Fusionner deux univers", Text(dialog.QuerySelector(".dialog-title")!));
        Assert.Equal(
            [
                ("Univers Hugo Pratt", "31 albums"),
                ("Corto Maltese", "Dans « Univers Hugo Pratt » · 18 albums"),
                ("Les Antilles", "Dans « Univers Hugo Pratt › Corto Maltese » · 4 albums"),
            ],
            dialog.QuerySelectorAll(".merge-candidate").Select(c => (Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!))));
        Assert.Equal(AppPaths.AdminMergeUniverses, dialog.QuerySelector("#universe-merge-continue")!.GetAttribute("action"));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfTheList()
    {
        _api.Failures["/admin/universes"] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".universe-row"));
    }

    [Fact]
    public void APageBeyondTheLast_LeadsToTheLastOne()
    {
        _api.Answers["/admin/universes"] = new Page<UniverseAdminListItem>([], 3, AdminListQuery.PageSize, 60);

        Open("q=o&page=3");

        Assert.EndsWith($"{AppPaths.AdminUniverses}?q=o&page=2", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Audience_TheActionOfItsAddress_ThenTheScreen()
    {
        Open("new=open", recorded: true);

        Assert.Equal(["admin.universes.new", "admin.universes"], _audience.Functions);
    }

    private static UniverseAdminListItem Row(UniverseListItem universe, IReadOnlyList<UniverseListItem> ancestors, int albums, int series, int subUniverses, uint version) =>
        new(universe.Id, universe.Name, universe.ParentId, ancestors, albums, series, subUniverses, January, version);

    private IRenderedComponent<AdminUniverses> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminUniverses}?{criteria}");
        return Render<AdminUniverses>(parameters =>
        {
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(IReadOnlyList<UniverseAdminListItem> items, int totalCount) =>
        _api.Answers["/admin/universes"] = new Page<UniverseAdminListItem>(items, 1, AdminListQuery.PageSize, totalCount);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
