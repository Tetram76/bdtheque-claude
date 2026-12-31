using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Audience;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The entry form of an album (visuel/saisie-album/contenu.md): its blocks, its label and sort key following the typing,
/// its saving and the three categories of its errors, told apart by role, field and text, never by appearance.
/// </summary>
public sealed class AdminAlbumFormTests : BunitContext, IDisposable
{
    private static readonly Guid AlbumId = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid SeriesId = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid OtherSeriesId = Guid.Parse("01900000-0000-7000-8000-0000000000a2");
    private static readonly Guid Herge = Guid.Parse("01900000-0000-7000-8000-0000000000b1");
    private static readonly Guid Humour = Guid.Parse("01900000-0000-7000-8000-0000000000c1");
    private static readonly Guid Moulinsart = Guid.Parse("01900000-0000-7000-8000-0000000000d2");

    private static readonly AlbumForm Bijoux = new(
        AlbumId, "Bijoux de la Castafiore [Les]",
        new AlbumContent("Les Bijoux de la Castafiore", null, SeriesId, AlbumType.Regular, false, 21, null, null, 1963, null,
            "La Castafiore s'invite à Moulinsart.", null, AlbumRating.Good, [Humour], [Moulinsart],
            [new ContributionContent(Herge, ContributionRole.Scenarist), new ContributionContent(Herge, ContributionRole.Illustrator)]),
        41,
        new AlbumFormReferences(
            new SeriesListItem(SeriesId, "Tintin"),
            [new GenreListItem(Humour, "Humour")],
            [new UniverseInHierarchy(new UniverseListItem(Moulinsart, "Moulinsart", Guid.Empty, "Univers Hergé"),
                [new UniverseListItem(Guid.Empty, "Univers Hergé", null, null)])],
            [new AuthorListItem(Herge, "Remi", "Georges", "Hergé")]),
        AlbumCollectionState.InCollection,
        new DateTimeOffset(2026, 3, 4, 10, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 11, 8, 20, 8, 0, TimeSpan.Zero));

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, whose audience visit the actions of the form are recorded in.
    private readonly TestRequest _request = new(
        new Dictionary<string, string>
        {
            [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format(),
        },
        authenticated: true);

    public AdminAlbumFormTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddScoped<RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        // The choice of a record imports its script once rendered, which these tests do not exercise.
        JSInterop.Mode = JSRuntimeMode.Loose;
        // An entry form is rendered by its circuit (InteractiveServer), which its frame marks.
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        _api.Answers[$"/admin/albums/{AlbumId}"] = Bijoux;
        _api.Answers[$"/admin/series/{SeriesId}"] = Series(SeriesId, "Tintin", ["Aventure"], ["Univers Hergé"]);
        _api.Answers[$"/admin/series/{OtherSeriesId}"] = Series(OtherSeriesId, "Blacksad", ["Polar"], []);
        _api.Answers["/admin/sort-keys/title"] = new TitleSortKey("Lotus bleu [Le]");
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void Heading_TheBreadcrumbTheTitleAndTheLabelOfTheAlbum()
    {
        var page = OpenAlbum();

        Assert.Equal(["Administration", "Albums", "Les Bijoux de la Castafiore (Tintin - T. 21)"],
            page.FindAll(".breadcrumb li").Select(item => item.TextContent.Trim()));
        Assert.Equal("Modifier l'album", page.Find("h1").TextContent.Trim());
        Assert.Equal("Les Bijoux de la Castafiore (Tintin - T. 21)", page.Find(".entry-form-subject").TextContent.Trim());
        // Neither link to the consultation, nor deletion, nor merge: those are the list's.
        Assert.Equal([AppPaths.AdminHome, AppPaths.AdminAlbums],
            page.FindAll("a").Select(link => link.GetAttribute("href")).Distinct());
    }

    [Fact]
    public void Blocks_EachWithItsTitle_InTheOrderOfTheForm()
    {
        var page = OpenAlbum();

        Assert.Equal(["L'album", "Tomaison", "Parution", "Les auteurs", "Genres et univers", "Résumé, notes et appréciation"],
            page.FindAll(".block-title").Select(title => title.TextContent.Trim()));
        Assert.Equal(["Identification", "Dans la série", "Calendrier", "Contributions", "Classement", "Lecture"],
            page.FindAll(".block-kicker").Select(kicker => kicker.TextContent.Trim()));
    }

    [Fact]
    public void Fields_TheAlbumAsRead()
    {
        var page = OpenAlbum();

        Assert.Equal("Tintin", page.Find("#album-series").GetAttribute("value"));
        Assert.Equal("Les Bijoux de la Castafiore", page.Find("#album-title").GetAttribute("value"));
        Assert.Empty(page.FindAll("label[for=album-title] .field-note"));
        Assert.Equal("Bijoux de la Castafiore [Les]", page.Find("#album-sort-key").GetAttribute("value"));
        Assert.Equal("Auto", page.Find(".sort-key-mode").TextContent);
        Assert.Equal("21", page.Find("#album-volume").GetAttribute("value"));
        Assert.Equal("1963", page.Find("#album-publication-year").GetAttribute("value"));
        Assert.Equal("La Castafiore s'invite à Moulinsart.", page.Find("#album-summary").GetAttribute("value") ?? page.Find("#album-summary").TextContent);
        Assert.Equal("Bien", page.Find(".rating-name").TextContent);
        Assert.Equal("Album créé le 04/03/2026 11:00, modifié le 08/11/2026 21:08.", page.Find(".entry-form-dates").TextContent.Trim());
    }

    [Fact]
    public void Authors_ALinePerRole_NothingWithoutAny()
    {
        var page = OpenAlbum();

        var roles = page.FindAll(".role-credits-line").Select(role => (
            role.QuerySelector(".role-credits-name")!.TextContent,
            string.Join(", ", role.QuerySelectorAll(".tag .tag-text").Select(tag => tag.TextContent.Trim())),
            role.QuerySelector(".record-tags")!.TextContent.Trim()));
        Assert.Equal([("Scénario", "Hergé", "HergéAjouter"), ("Dessin", "Hergé", "HergéAjouter"), ("Couleurs", "", "Ajouter")], roles);
        Assert.Equal("Retirer «\u00A0Hergé\u00A0» (Scénario)", page.Find(".role-credits-line .tag-remove").GetAttribute("aria-label"));
        // No help: « Ajouter » finds or creates an author as everywhere (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Empty(page.FindAll(".role-credits-help"));
    }

    [Fact]
    public void GenresAndUniverses_ThoseOfTheAlbum_ThenThoseOfItsSeries_AUniverseWithItsAncestors()
    {
        var page = OpenAlbum();

        var groups = page.FindAll(".classification-tags");
        Assert.Equal(["Humour"], groups[0].QuerySelectorAll(".record-tags .tag").Select(tag => tag.TextContent.Trim()));
        Assert.Equal(["Aventure"], groups[0].QuerySelectorAll(".inherited-tags .tag").Select(tag => tag.TextContent.Trim()));
        Assert.Equal(["Univers Hergé › Moulinsart"], groups[1].QuerySelectorAll(".record-tags .tag").Select(tag => tag.TextContent.Trim()));
        Assert.Equal(["Univers Hergé"], groups[1].QuerySelectorAll(".inherited-tags .tag").Select(tag => tag.TextContent.Trim()));
        // Those of the series are modified on its form: they cannot be removed here.
        Assert.Empty(page.FindAll(".inherited-tags .tag-remove"));
        // No help: « par la série » says where they come from (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Empty(page.FindAll(".classification-tags-help"));
    }

    [Theory]
    [InlineData(AlbumCollectionState.PurchaseIntent, "intent", "Intention")]
    [InlineData(AlbumCollectionState.OutsideCollection, "out", "Catalogué")]
    public void Album_NotInTheCollection_IsMarkedByABanner(AlbumCollectionState state, string status, string name)
    {
        _api.Answers[$"/admin/albums/{AlbumId}"] = Bijoux with { CollectionState = state };

        var page = OpenAlbum();

        var banner = page.Find(".collection-status");
        Assert.Equal(status, banner.GetAttribute("data-status"));
        Assert.Equal(name, banner.QuerySelector("strong")!.TextContent);
    }

    [Fact]
    public void Album_InTheCollection_OrNew_HasNoBanner()
    {
        Assert.Empty(OpenAlbum().FindAll(".collection-status"));
        Assert.Empty(OpenNew().FindAll(".collection-status"));
    }

    [Fact]
    public void NewAlbum_EmptyWithoutDates_AndCreated()
    {
        var page = OpenNew();

        Assert.Equal("Nouvel album", page.Find("h1").TextContent.Trim());
        Assert.Equal("<Sans titre>", page.Find(".entry-form-subject").TextContent.Trim());
        Assert.Equal("Nouvel album", page.FindAll(".breadcrumb li")[^1].TextContent.Trim());
        Assert.Equal("(obligatoire)", page.Find("label[for=album-title] .field-note").TextContent);
        Assert.Empty(page.FindAll(".entry-form-dates"));
        Assert.Equal("Nouvelle fiche", page.Find(".save-bar-state-long").TextContent);
        Assert.Equal("Créer l'album", page.Find(".save-bar button[type=submit]").TextContent.Trim());
    }

    [Fact]
    public async Task Label_FollowsTheTyping()
    {
        var page = OpenAlbum();

        await page.InputAsync("#album-title", "Le Lotus bleu");
        await page.InputAsync("#album-volume", "5");

        Assert.Equal("Le Lotus bleu (Tintin - T. 5)", page.Find(".entry-form-subject").TextContent.Trim());
        Assert.Equal("Modifications non enregistrées", page.Find(".save-bar-state-long").TextContent);
    }

    [Fact]
    public async Task SortKey_InTheAutomaticMode_IsTheDomainsForTheTitleTyped()
    {
        var page = OpenAlbum();

        await page.InputAsync("#album-title", "Le Lotus bleu");

        page.WaitForAssertion(() => Assert.Equal("Lotus bleu [Le]", page.Find("#album-sort-key").GetAttribute("value")));
        Assert.Contains("/admin/sort-keys/title?title=Le%20Lotus%20bleu", _api.Requested);
    }

    [Fact]
    public async Task SortKey_TypedByHand_IsManual_UntilReset()
    {
        var page = OpenAlbum();

        await page.InputAsync("#album-sort-key", "Castafiore");

        Assert.Equal("Manuelle", page.Find(".sort-key-mode").TextContent);
        await page.ClickAsync(".sort-key-reset");
        Assert.Equal("Auto", page.Find(".sort-key-mode").TextContent);
        Assert.Equal("Lotus bleu [Le]", page.Find("#album-sort-key").GetAttribute("value"));
    }

    [Fact]
    public async Task Omnibus_ShowsItsNumberAndTheVolumesCovered()
    {
        var page = OpenAlbum();
        Assert.Empty(page.FindAll("#album-range-start"));

        await page.ChangeAsync("input[type=checkbox]", true);

        Assert.Equal("Numéro", page.Find("label[for=album-volume]").TextContent.Trim());
        await page.InputAsync("#album-range-start", "1");
        await page.InputAsync("#album-range-end", "5");
        Assert.Equal("Les Bijoux de la Castafiore (Tintin - INT. - 21 [1 à 5])", page.Find(".entry-form-subject").TextContent.Trim());
    }

    [Theory]
    [InlineData(RecordKind.Genre)]
    [InlineData(RecordKind.Universe)]
    [InlineData(RecordKind.Author)]
    public async Task Record_Added_TellsTheAlbumChanged(RecordKind kind)
    {
        var page = OpenAlbum();
        var tags = page.FindComponents<RecordTags>().First(t => t.Instance.Kind == kind);

        await tags.InvokeAsync(() => tags.Instance.OnAdd.InvokeAsync(new RecordOption(Guid.NewGuid(), "Ajouté", null)));

        Assert.Equal("Modifications non enregistrées", page.Find(".save-bar-state-long").TextContent);
    }

    [Fact]
    public void Dates_JustAboveTheFirstBlock()
    {
        // Decision of the user at the functional validation (visuel/saisie-album/contenu.md).
        var blocks = OpenAlbum().Find(".entry-form-blocks").Children;

        Assert.Equal("entry-form-dates", blocks[0].ClassName);
        Assert.Contains("block", blocks[1].ClassList);
    }

    [Fact]
    public async Task Save_SendsTheWholeFormAtItsVersion_RecordsTheSaving_AndLeadsBackToTheList()
    {
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux with { Version = 42, Content = Bijoux.Content with { Summary = "Autre" } });

        await page.InputAsync("#album-summary", "Autre");
        await page.SubmitAsync("form");

        // A modification saved leads back to the list (visuel/saisie-album/contenu.md), placed on the album.
        Assert.EndsWith($"{AppPaths.AdminAlbums}?saved={AlbumId}", Services.GetRequiredService<NavigationManager>().Uri);
        var (method, path, body) = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Put, $"/admin/albums/{AlbumId}"), (method, path));
        var request = body.Deserialize<UpdateAlbumRequest>(JsonSerializerOptions.Web)!;
        Assert.Equal(41u, request.Version);
        Assert.Equal("Autre", request.Content.Summary);
        Assert.Equal([Herge, Herge], request.Content.Contributions.Select(c => c.AuthorId));
        Assert.Contains("admin.album.saved", _audience.Functions);
    }

    [Fact]
    public async Task Save_InProgress_DisablesTheForm_UntilItEnds()
    {
        // A field changed during the saving would be overwritten by the album as saved.
        var saved = new TaskCompletionSource();
        _api.Hold = (_, body) => body.ValueKind == JsonValueKind.Undefined ? Task.CompletedTask : saved.Task;
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        var page = OpenAlbum();
        await page.InputAsync("#album-title", "Le Lotus bleu");

        var saving = await page.StartSubmitAsync("form");

        Assert.True(page.Find(".entry-form-blocks").HasAttribute("disabled"));
        saved.SetResult();
        await saving.EndAsync("The saving");
        Assert.False(page.Find(".entry-form-blocks").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Universe_Added_IsSaved_EvenBeforeItsHierarchyIsRead()
    {
        // Its ancestors only name it: a saving made while they are read keeps the universe.
        var hierarchy = new TaskCompletionSource();
        var harbour = Guid.NewGuid();
        _api.Hold = (path, _) => path.EndsWith("/hierarchy", StringComparison.Ordinal) ? hierarchy.Task : Task.CompletedTask;
        _api.Answers[$"/admin/universes/{harbour}/hierarchy"] = new UniverseInHierarchy(
            new UniverseListItem(harbour, "Le port", Guid.Empty, "Univers Hergé"), [new UniverseListItem(Guid.Empty, "Univers Hergé", null, null)]);
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        var page = OpenAlbum();
        var tags = page.FindComponents<RecordTags>().Single(t => t.Instance.Kind == RecordKind.Universe);

        var adding = tags.InvokeAsync(() => tags.Instance.OnAdd.InvokeAsync(new RecordOption(harbour, "Le port", "Univers Hergé")));
        await page.SubmitAsync("form");

        Assert.Single(_api.Written);
        Assert.Contains(harbour.ToString(), _api.Written.Single().Body.GetProperty("content").GetProperty("universeIds").EnumerateArray().Select(u => u.GetString()));
        hierarchy.SetResult();
        await adding;
    }

    // Ancestors that cannot be read leave the universe named alone: the failure is said at the scale of the universes, as any
    // control says its own (choix-implementation/socle/frontend/presentation.md, erreur dans un contrôle, #480), until the next change of them.
    [Fact]
    public async Task Universe_WhoseAncestorsCannotBeRead_IsNamedAlone_AndTheFailureSaid()
    {
        var harbour = Guid.NewGuid();
        _api.Failures[$"/admin/universes/{harbour}/hierarchy"] = HttpStatusCode.InternalServerError;
        var page = OpenAlbum();
        var tags = page.FindComponents<RecordTags>().Single(t => t.Instance.Kind == RecordKind.Universe);

        await tags.InvokeAsync(() => tags.Instance.OnAdd.InvokeAsync(new RecordOption(harbour, "Le port", "Univers Hergé")));

        Assert.Contains("Le port", page.FindAll(".classification-tags .tag .tag-text").Select(tag => tag.TextContent.Trim()));
        var failure = page.Find(".classification-tags [role=alert]");
        Assert.Equal("technical", failure.GetAttribute("data-error-category"));
        Assert.True(failure.HasAttribute("data-error-compact"));
        Assert.Equal("La lecture des univers parents n'a pas abouti\u00A0: l'univers est présenté par son nom seul.", failure.QuerySelector("[data-error-text]")!.TextContent.Trim());

        await tags.InvokeAsync(() => tags.Instance.OnRemove.InvokeAsync(new RecordOption(harbour, "Le port", "Univers Hergé")));

        Assert.Empty(page.FindAll(".classification-tags [role=alert]"));
    }

    // A universe removed while its ancestors are read: their failure concerns a universe the record no longer cites, and says
    // nothing, as their reading, when it succeeds, names nothing.
    [Fact]
    public async Task Universe_RemovedWhileItsAncestorsAreRead_LeavesNoFailure()
    {
        var hierarchy = new TaskCompletionSource();
        var harbour = Guid.NewGuid();
        _api.Hold = (path, _) => path.EndsWith("/hierarchy", StringComparison.Ordinal) ? hierarchy.Task : Task.CompletedTask;
        _api.Failures[$"/admin/universes/{harbour}/hierarchy"] = HttpStatusCode.InternalServerError;
        var page = OpenAlbum();
        var tags = page.FindComponents<RecordTags>().Single(t => t.Instance.Kind == RecordKind.Universe);
        var universe = new RecordOption(harbour, "Le port", "Univers Hergé");

        var adding = tags.InvokeAsync(() => tags.Instance.OnAdd.InvokeAsync(universe));
        await tags.InvokeAsync(() => tags.Instance.OnRemove.InvokeAsync(universe));
        hierarchy.SetResult();
        await adding.EndAsync("The addition of the universe");

        Assert.DoesNotContain("Le port", page.FindAll(".classification-tags .tag .tag-text").Select(tag => tag.TextContent.Trim()));
        Assert.Empty(page.FindAll(".classification-tags [role=alert]"));
    }

    // A key that cannot be computed is an error with nothing to correct in the field: said under it, until the next computation.
    [Fact]
    public async Task SortKey_ComputationThatFails_IsPresentedUnderTheField_UntilTheNextOne()
    {
        var page = OpenAlbum();
        await page.InputAsync("#album-sort-key", "Castafiore");
        _api.Failures["/admin/sort-keys/title"] = HttpStatusCode.InternalServerError;

        await page.ClickAsync(".sort-key-reset");

        var failure = page.Find("#album-sort-key-failure [role=alert]");
        Assert.Equal("technical", failure.GetAttribute("data-error-category"));
        Assert.True(failure.HasAttribute("data-error-compact"));
        Assert.Equal("Le calcul de la clé de tri n'a pas abouti. Il reprendra à la prochaine modification du titre.", failure.QuerySelector("[data-error-text]")!.TextContent.Trim());

        _api.Failures.Clear();
        await page.InputAsync("#album-sort-key", "Castafiore");
        await page.ClickAsync(".sort-key-reset");

        Assert.Empty(page.FindAll("#album-sort-key-failure"));
        Assert.Equal("Lotus bleu [Le]", page.Find("#album-sort-key").GetAttribute("value"));
    }

    [Fact]
    public async Task Save_DuringTheChoiceOfASeries_WaitsForItsAuthors()
    {
        // The saving takes the form once the series chosen has given its authors: never the series without them.
        var given = new TaskCompletionSource();
        var guarnido = Guid.NewGuid();
        _api.Hold = (path, _) => path.EndsWith("/album-contributions", StringComparison.Ordinal) ? given.Task : Task.CompletedTask;
        _api.Write = (_, path, _) => path.EndsWith("/album-contributions", StringComparison.Ordinal)
            ? FakeAdminApi.Json(new SeriesAlbumContributions(true,
                [new SeriesAlbumContribution(new AuthorListItem(guarnido, "Guarnido", "Juanjo", null), ContributionRole.Illustrator)]))
            : FakeAdminApi.Json(Bijoux, HttpStatusCode.Created);
        var page = OpenNew();

        var choosing = ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));
        var saving = await page.StartSubmitAsync("form");
        given.SetResult();
        await choosing;
        await saving.EndAsync("The saving");

        Assert.Contains(_api.Written, w => w.Path == "/admin/albums");
        var saved = _api.Written.Single(w => w.Path == "/admin/albums").Body;
        Assert.Equal(guarnido.ToString(), saved.GetProperty("contributions")[0].GetProperty("authorId").GetString());
    }

    [Fact]
    public async Task Create_LeadsBackToTheList()
    {
        var page = OpenNew();
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux, HttpStatusCode.Created);

        await page.InputAsync("#album-title", "Les Bijoux de la Castafiore");
        await page.SubmitAsync("form");

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.Equal(AppPaths.AdminAlbums, new Uri(navigation.Uri).AbsolutePath);
        Assert.Equal((HttpMethod.Post, "/admin/albums"), (_api.Written.Single().Method, _api.Written.Single().Path));
        Assert.Contains("admin.album.created", _audience.Functions);
    }

    [Fact]
    public async Task BusinessError_ToCorrect_PointsToItsField()
    {
        var page = OpenNew();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(
            ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Album.TitleRequiredWithoutSeries", "/title");

        await page.InputAsync("#album-notes", "À relire.");
        await page.SubmitAsync("form");

        var error = page.Find("[role=alert]");
        Assert.Equal("business", error.GetAttribute("data-error-category"));
        Assert.Equal("Saisie à corriger", error.QuerySelector("[data-error-label]")!.TextContent);
        Assert.Equal("Le titre est obligatoire pour un album qui n'appartient à aucune série.", error.QuerySelector("[data-error-text]")!.TextContent);
        Assert.Equal("true", page.Find("#album-title").GetAttribute("aria-invalid"));
        Assert.Contains("Obligatoire pour un album sans série.", page.Find("#album-title-error").TextContent);
    }

    [Fact]
    public async Task Error_OfASaving_IsBroughtIntoView()
    {
        // visuel/saisie-album/contenu.md: the first field to correct gets the focus, the page scrolling to it. The module of
        // the frame, imported once by its first rendering (the focus of arrival), is set up before it.
        var reveal = EntryFormModule().SetupVoid("revealProblem", _ => true);
        var page = OpenNew();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Album.TitleRequiredWithoutSeries");

        await page.InputAsync("#album-notes", "À relire.");
        await page.SubmitAsync("form");

        Assert.Single(reveal.Invocations);
    }

    // The first field of the form gets the focus on arrival, once rendered by its circuit (EntryForm, decision of the user,
    // #716): asked once, on the form itself.
    [Fact]
    public void Arrival_FocusesTheFirstFieldOfTheForm_Once()
    {
        var focus = EntryFormModule().SetupVoid("focusFirstField", _ => true);

        var page = OpenAlbum();
        // Rendered again (e.g. as the user types): the focus stays where the user has it.
        page.Render();

        Assert.Single(focus.Invocations);
    }

    private BunitJSModuleInterop EntryFormModule() =>
        JSInterop.SetupModule(module => module.Identifier == "import" && ((string)module.Arguments[0]!).EndsWith("entry-form.js"));

    [Fact]
    public async Task FunctionalError_ModifiedMeanwhile_OffersToReloadAndToSeeTheChanges()
    {
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.Conflict);

        await page.InputAsync("#album-title", "Le Lotus rouge");
        // A box to check, named by the value of its datum (visuel/saisie-album/contenu.md, decision of the user, #714).
        var specialIssue = SpecialIssueBox(page).HasAttribute("checked");
        await page.ChangeAsync(() => SpecialIssueBox(page), !specialIssue);
        await page.SubmitAsync("form");

        var error = page.Find("[role=alert]");
        Assert.Equal("functional", error.GetAttribute("data-error-category"));
        Assert.Equal("Fiche modifiée entre-temps", error.QuerySelector("[data-error-label]")!.TextContent);
        // What the reload does with what was typed, the text common to the forms that offer it again (#706).
        Assert.Equal("L'album a été modifié entre-temps, depuis un autre onglet ou un autre appareil\u00A0: rien n'a été écrasé. "
            + "Rechargez la fiche pour partir de son état actuel\u202F; ce que vous avez saisi vous sera de nouveau proposé sous chaque "
            + "donnée que vous avez changée.", error.QuerySelector("[data-error-text]")!.TextContent.Trim());
        Assert.Equal(["Recharger la fiche", "Voir mes changements"], error.QuerySelectorAll("button").Select(b => b.TextContent.Trim()));

        await page.ClickAsync(() => page.Find("[role=alert]").QuerySelectorAll("button")[1]);

        var changes = page.Find("dialog .changes-dialog-list");
        Assert.Equal(["Titre", "Hors-série"], changes.QuerySelectorAll("dt").Select(dt => dt.TextContent));
        Assert.Equal(["Le Lotus rouge", specialIssue ? "Non" : "Oui"], changes.QuerySelectorAll("dd").Select(dd => dd.TextContent));
        Assert.Contains("admin.album.changes", _audience.Functions);
    }

    [Fact]
    public async Task TechnicalError_KeepsTheChanges_AndOffersToTryAgain()
    {
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Technical, HttpStatusCode.InternalServerError);

        await page.InputAsync("#album-title", "Le Lotus rouge");
        await page.SubmitAsync("form");

        var error = page.Find("[role=alert]");
        Assert.Equal("technical", error.GetAttribute("data-error-category"));
        Assert.Equal("Problème technique", error.QuerySelector("[data-error-label]")!.TextContent);
        Assert.Equal("Le Lotus rouge", page.Find("#album-title").GetAttribute("value"));

        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        await page.ClickAsync("[role=alert] button");

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Equal(2, _api.Written.Count);
    }

    [Fact]
    public async Task SortKey_WithoutTitle_IsThatOfTheSeries_ShownAsAnAutomaticKey()
    {
        // The key retained, that of the series, rather than a placeholder repeating the help (visuel/saisie-album/contenu.md, #465).
        var page = OpenNew();
        var key = page.Find("#album-sort-key");
        Assert.Equal((null, null, true), (key.GetAttribute("value"), key.GetAttribute("placeholder"), key.HasAttribute("readonly")));

        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));

        key = page.Find("#album-sort-key");
        Assert.Equal(("Blacksad", "Auto", true), (key.GetAttribute("value"), page.Find(".sort-key-mode").TextContent, key.HasAttribute("readonly")));
        Assert.Equal("Sans titre propre, l'album est rangé à la clé de sa série.", page.Find("#album-sort-key-help").TextContent);
    }

    [Fact]
    public async Task SortKey_WithoutTitle_InASeriesCreatedOnTheSpot_IsTheKeyOfItsTitle()
    {
        _api.Answers["/admin/sort-keys/title"] = new TitleSortKey("Vieux Fourneaux [Les]");
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(false, []));
        var page = OpenNew();

        await CreateSeriesOnTheSpotAsync(page, "Les Vieux Fourneaux");

        Assert.Equal("Vieux Fourneaux [Les]", page.Find("#album-sort-key").GetAttribute("value"));
        Assert.Contains("/admin/sort-keys/title?title=Les%20Vieux%20Fourneaux", _api.Requested);
    }

    [Fact]
    public async Task Series_Chosen_GivesWhatTheAlbumDisplaysThroughIt()
    {
        var page = OpenAlbum();

        await page.ClickAsync(".record-picker-clear");

        Assert.Empty(page.FindAll(".inherited-tags"));
        Assert.Equal("(obligatoire)", page.Find("label[for=album-title] .field-note").TextContent);
        Assert.Equal("Les Bijoux de la Castafiore (T. 21)", page.Find(".entry-form-subject").TextContent.Trim());
    }

    [Fact]
    public async Task Series_Chosen_GivesItsAuthorsAtOnce_AsTheDomainDecides_AndSaysSo()
    {
        // fonctionnel/regles-metier/initialisation-des-contributions-depuis-la-serie.md: as soon as the series is chosen.
        var guarnido = Guid.NewGuid();
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(true,
            [new SeriesAlbumContribution(new AuthorListItem(guarnido, "Guarnido", "Juanjo", null), ContributionRole.Illustrator)]));
        var page = OpenNew();

        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));

        var request = _api.Written.Single();
        Assert.Equal((HttpMethod.Post, $"/admin/series/{OtherSeriesId}/album-contributions"), (request.Method, request.Path));
        Assert.Equal((true, JsonValueKind.Null, 0), (request.Body.GetProperty("newAlbum").GetBoolean(),
            request.Body.GetProperty("previousSeriesId").ValueKind, request.Body.GetProperty("contributions").GetArrayLength()));
        Assert.Equal("Juanjo Guarnido", page.FindAll(".role-credits-line")[1].QuerySelector(".tag")!.TextContent.Trim());
        Assert.Contains("Auteurs repris de la série «\u00A0Blacksad\u00A0»", page.Find(".notice").TextContent);
    }

    [Fact]
    public async Task AuthorsTakenFromTheSeries_ThenChanged_NoLongerSaySo()
    {
        // Changed, they are personalized: the notice disappears.
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(true,
            [new SeriesAlbumContribution(new AuthorListItem(Herge, "Remi", "Georges", "Hergé"), ContributionRole.Scenarist)]));
        var page = OpenNew();
        await ChooseSeriesAsync(page, new RecordOption(SeriesId, "Tintin", null));
        Assert.Equal("Auteurs repris de la série «\u00A0Tintin\u00A0». Les modifier ici ne change pas ceux de la série.",
            page.Find(".notice-text").TextContent.Trim());

        await page.ClickAsync(".role-credits-line .tag-remove");

        Assert.Empty(page.FindAll(".notice"));
    }

    [Fact]
    public async Task Series_ChosenAgainAfterNone_ComparesTheAuthorsWithTheSeriesTheyWereTakenFrom()
    {
        // A new album: series A chosen, then none (the cross), then B. Its authors are still those of A, which B replaces.
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(true,
            [new SeriesAlbumContribution(new AuthorListItem(Herge, "Remi", "Georges", "Hergé"), ContributionRole.Scenarist)]));
        var page = OpenNew();
        await ChooseSeriesAsync(page, new RecordOption(SeriesId, "Tintin", null));
        await ChooseSeriesAsync(page, null);

        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));

        var sent = _api.Written.Last().Body;
        Assert.Equal((SeriesId.ToString(), 1),
            (sent.GetProperty("previousSeriesId").GetString(), sent.GetProperty("contributions").GetArrayLength()));
    }

    [Fact]
    public async Task Series_ChosenAgain_BeforeTheAnswerForTheFirst_KeepsTheAuthorsOfTheLast()
    {
        // The circuit handles the next choice while the first one awaits: a late answer never overwrites a newer one.
        var tintin = new TaskCompletionSource();
        _api.Hold = (path, _) => path.Contains(SeriesId.ToString(), StringComparison.Ordinal) ? tintin.Task : Task.CompletedTask;
        _api.Write = (_, path, _) => FakeAdminApi.Json(new SeriesAlbumContributions(true,
        [
            path.Contains(SeriesId.ToString(), StringComparison.Ordinal)
                ? new SeriesAlbumContribution(new AuthorListItem(Herge, "Remi", "Georges", "Hergé"), ContributionRole.Scenarist)
                : new SeriesAlbumContribution(new AuthorListItem(Guid.NewGuid(), "Guarnido", "Juanjo", null), ContributionRole.Scenarist),
        ]));
        var page = OpenNew();

        var first = ChooseSeriesAsync(page, new RecordOption(SeriesId, "Tintin", null));
        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));
        tintin.SetResult();
        await first;

        Assert.Equal(["Juanjo Guarnido"], page.FindAll(".role-credits-line")[0].QuerySelectorAll(".tag .tag-text").Select(t => t.TextContent.Trim()));
        Assert.Contains("Blacksad", page.Find(".notice").TextContent);
    }

    [Fact]
    public async Task Series_Chosen_ThatGivesNothing_LeavesTheAuthorsOfTheAlbum()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(false, []));
        var page = OpenAlbum();

        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));

        var sent = _api.Written.Single().Body;
        Assert.Equal((false, SeriesId.ToString(), 2),
            (sent.GetProperty("newAlbum").GetBoolean(), sent.GetProperty("previousSeriesId").GetString(), sent.GetProperty("contributions").GetArrayLength()));
        Assert.Equal(2, page.FindAll(".role-credits-line .tag").Count);
        Assert.Empty(page.FindAll(".notice"));
    }

    [Fact]
    public async Task RecordsAddedOnTheSpot_AreCreatedWithTheAlbum_WhenItIsSaved()
    {
        // Nothing is written before the album is saved: cancelling creates none of them.
        var page = OpenAlbum();
        await CreateOnTheSpotAsync(page, RecordKind.Genre, " Polar ");
        Assert.Equal("Polar", page.Find("#album-genre-creation-name").GetAttribute("value"));
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
        await CreateOnTheSpotAsync(page, RecordKind.Universe, "Le port");
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
        var tags = page.FindComponents<RecordTags>().First(t => t.Instance.Kind == RecordKind.Author);
        await tags.InvokeAsync(() => tags.Instance.OnCreate.InvokeAsync("Jean Nouveau"));
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");

        Assert.Empty(page.FindAll("dialog"));
        Assert.Empty(_api.Written);
        Assert.Contains("Polar", page.FindAll(".classification-tags")[0].QuerySelectorAll(".tag .tag-text").Select(t => t.TextContent.Trim()));
        Assert.Contains("Le port", page.FindAll(".classification-tags")[1].QuerySelectorAll(".tag .tag-text").Select(t => t.TextContent.Trim()));
        Assert.Equal(["admin.album.genre-created", "admin.album.universe-created", "admin.album.author-created"],
            _audience.Functions.Where(f => f.EndsWith("-created", StringComparison.Ordinal)));

        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        await page.SubmitAsync("form");

        Assert.Single(_api.Written);
        var added = _api.Written.Single().Body.GetProperty("content").GetProperty("newRecords");
        Assert.Equal(("Polar", "Le port", "Nouveau"), (added.GetProperty("genres")[0].GetProperty("label").GetString(),
            added.GetProperty("universes")[0].GetProperty("name").GetString(), added.GetProperty("authors")[0].GetProperty("lastName").GetString()));
    }

    [Fact]
    public async Task RecordAddedOnTheSpot_ThenRemoved_IsNotCreated()
    {
        var page = OpenAlbum();
        await CreateOnTheSpotAsync(page, RecordKind.Genre, "Polar");
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
        await page.ClickAsync(() => page.FindAll(".classification-tags")[0].QuerySelectorAll(".tag-remove")[^1]);
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);

        await page.InputAsync("#album-notes", "À relire.");
        await page.SubmitAsync("form");

        Assert.Single(_api.Written);
        Assert.Equal(JsonValueKind.Null, _api.Written.Single().Body.GetProperty("content").GetProperty("newRecords").ValueKind);
    }

    [Fact]
    public async Task BusinessError_OnAGenreCreatedOnTheSpot_DesignatesItsTag_WithTheMessageOfItsList()
    {
        // visuel/saisie-album/contenu.md (decision of the user, #413): the message the list of the genres gives, citing it.
        var page = OpenAlbum();
        await CreateOnTheSpotAsync(page, RecordKind.Genre, "polar");
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
        _api.Write = (_, _, _) => FakeAdminApi.Problem(
            ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Genre.LabelAlreadyUsed", "/newRecords/genres/0/label");

        await page.SubmitAsync("form");

        var genres = page.FindAll(".classification-tags")[0];
        var removal = AssertInError(genres, "polar");
        Assert.Equal("«\u00A0polar\u00A0» est déjà pris\u00A0: deux libellés qui ne diffèrent que par la casse ou les accents désignent le même genre.",
            page.Find($"#{removal.GetAttribute("aria-describedby")}").TextContent.Trim());
        Assert.Null(Tag(genres, "Humour").GetAttribute("data-invalid"));
    }

    [Fact]
    public async Task BusinessError_OnAnAuthorCreatedOnTheSpot_DesignatesItsTags_AsTheLastSavingSentIt()
    {
        // The second author added, as the saving sent it, credited with two roles: each of its tags; not the first one.
        var page = OpenNew();
        await CreateAuthorOnTheSpotAsync(page, ContributionRole.Scenarist, "Jean Nouveau");
        await CreateAuthorOnTheSpotAsync(page, ContributionRole.Illustrator, "Juan Diaz Canales");
        var juan = page.Instance.Entry!.Cited.NewAuthors[1].Key;
        var colorists = AuthorTags(page, ContributionRole.Colorist);
        await colorists.InvokeAsync(() => colorists.Instance.OnAdd.InvokeAsync(new RecordOption(juan, "Juan Diaz Canales", null)));
        _api.Write = (_, _, _) => FakeAdminApi.Problem(
            ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Author.DisplayNameAlreadyUsed", "/newRecords/authors/1/lastName");

        await page.SubmitAsync("form");

        var lines = page.FindAll(".role-credits-line");
        Assert.Null(Tag(lines[0], "Jean Nouveau").GetAttribute("data-invalid"));
        foreach (var line in lines.Skip(1))
        {
            var removal = AssertInError(line, "Juan Diaz Canales");
            Assert.Equal("«\u00A0Juan Diaz Canales\u00A0» est déjà pris\u00A0: deux noms qui ne diffèrent que par la casse ou les accents désignent le même auteur.",
                line.QuerySelector($"#{removal.GetAttribute("aria-describedby")}")!.TextContent.Trim());
        }
    }

    [Fact]
    public async Task SeriesCreatedOnTheSpot_IsChosen_ItsAuthorsAskedOfTheDomain_AndCreatedWithTheAlbum_WhenItIsSaved()
    {
        // visuel/saisie-album/contenu.md (decision of the user, #414): the title typed, the series created only with the album.
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(false, []));
        var page = OpenNew();

        await CreateSeriesOnTheSpotAsync(page, " Les Vieux Fourneaux ");

        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal("Les Vieux Fourneaux", page.Find("#album-series").GetAttribute("value"));
        Assert.Equal("admin.album.series-created", _audience.Functions.Last());
        // A series that does not exist yet is not read: its authors are asked of the domain as those of a series not created yet.
        var asked = _api.Written.Single();
        Assert.Equal((HttpMethod.Post, "/admin/series/new/album-contributions"), (asked.Method, asked.Path));
        Assert.DoesNotContain(_api.Requested, path => path.StartsWith("/admin/series/", StringComparison.Ordinal));
        Assert.Empty(page.FindAll(".inherited-tags"));

        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        await page.SubmitAsync("form");

        var content = _api.Written.Last().Body;
        var series = content.GetProperty("newRecords").GetProperty("series").EnumerateArray().Single();
        Assert.Equal("Les Vieux Fourneaux", series.GetProperty("title").GetString());
        Assert.Equal(series.GetProperty("key").GetString(), content.GetProperty("seriesId").GetString());
    }

    [Fact]
    public async Task SeriesCreatedOnTheSpot_ThenReplaced_IsNotCreated_ButSuggestedAgain()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(false, []));
        var page = OpenAlbum();
        await CreateSeriesOnTheSpotAsync(page, "Les Vieux Fourneaux");

        await ChooseSeriesAsync(page, new RecordOption(OtherSeriesId, "Blacksad", null));

        var picker = page.FindComponents<RecordPicker>().Single(p => p.Instance.Kind == RecordKind.Series);
        Assert.Equal(["Les Vieux Fourneaux"], picker.Instance.Pending.Select(p => p.Label));
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        await page.SubmitAsync("form");
        Assert.Equal(JsonValueKind.Null, _api.Written.Last().Body.GetProperty("content").GetProperty("newRecords").ValueKind);
    }

    [Fact]
    public async Task BusinessError_OnASeriesCreatedOnTheSpot_DesignatesTheFieldOfTheSeries()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Json(new SeriesAlbumContributions(false, []));
        var page = OpenNew();
        await CreateSeriesOnTheSpotAsync(page, "Les Vieux Fourneaux");
        _api.Write = (_, _, _) => FakeAdminApi.Problem(
            ProblemTypes.Business, HttpStatusCode.UnprocessableEntity, "Text.TooLong", "/newRecords/series/0/title");

        await page.SubmitAsync("form");

        var field = page.Find("#album-series");
        Assert.Equal("true", field.GetAttribute("aria-invalid"));
        Assert.Contains(field.GetAttribute("aria-describedby")!.Split(' '),
            id => page.Find($"#{id}").TextContent.Trim() == "Trop long\u00A0: raccourcissez ce texte.");
    }

    [Fact]
    public void LoadError_IsPresentedInsteadOfTheForm()
    {
        _api.Failures[$"/admin/albums/{AlbumId}"] = HttpStatusCode.InternalServerError;

        var page = OpenAlbum();

        Assert.Equal("technical", page.Find("[role=alert]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll("form"));
    }

    [Fact]
    public void Screen_IsRecordedWithTheAlbumItPresents()
    {
        OpenAlbum();

        var opened = _audience.Sent.Single(sent => sent.Path == "/audience/visits").Content.Deserialize<OpenVisitRequest>(JsonSerializerOptions.Web)!;
        Assert.Equal(new FunctionUse("admin.album", new PresentedRecord(RecordType.Album, AlbumId), null), opened.FirstUse);
    }

    [Fact]
    public void NewAlbum_FromASearchWithoutResult_TakesTheTextSearchedAsItsTitle_ItsAutomaticSortKeyFollowing()
    {
        var page = OpenNew("Le Lotus bleu");

        Assert.Equal("Le Lotus bleu", page.Find("#album-title").GetAttribute("value"));
        Assert.Equal("Le Lotus bleu", page.Find(".entry-form-subject").TextContent.Trim());
        page.WaitForAssertion(() => Assert.Equal("Lotus bleu [Le]", page.Find("#album-sort-key").GetAttribute("value")));
        Assert.Contains("/admin/sort-keys/title?title=Le%20Lotus%20bleu", _api.Requested);
        Assert.Equal("Nouvelle fiche", page.Find(".save-bar-state-long").TextContent);
    }

    // Saved or cancelled, the form leads back to the list with its criteria, as the user left it in the visit (decision of the
    // user, #612); saved, the list is placed on the album, which it signals (visuel/listes/principes-communs.md, fiche enregistrée).
    [Fact]
    public async Task SavedOrCancelled_LeadsBackToTheListAsLeftInTheVisit_SavedPlacingItOnTheAlbum()
    {
        _request.Context.Request.Headers.Cookie =
            $"{_request.Context.Request.Headers.Cookie}; Bdtheque.List.admin.albums={Uri.EscapeDataString($"2026-11-03|{AppPaths.AdminAlbums}?q=tintin&page=2")}";
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);

        Assert.Equal($"{AppPaths.AdminAlbums}?q=tintin&page=2", page.Find(".save-bar a").GetAttribute("href"));
        await page.InputAsync("#album-summary", "Autre");
        await page.SubmitAsync("form");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?q=tintin&page=2&saved={AlbumId}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Created_LeadsBackToTheList_PlacedOnTheNewAlbum()
    {
        var created = Guid.NewGuid();
        var page = OpenNew("Tintin au Tibet");
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux with { Id = created }, HttpStatusCode.Created);

        await page.SubmitAsync("form");

        Assert.EndsWith($"{AppPaths.AdminAlbums}?saved={created}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    // Opened from the record of the album in the consultation, the form leads back to it, saved or cancelled, its breadcrumb
    // staying that of the administration (visuel/saisie-album/contenu.md, decisions of the user, #658).
    [Fact]
    public async Task OpenedFromTheRecord_LeadsBackToIt_SavedOrCancelled()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(AppPaths.AdminEditAlbumFromRecord(AlbumId));
        var page = Render<AdminAlbumForm>(parameters => parameters.Add(p => p.Id, AlbumId).AddCascadingValue(_request.Context));
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);

        Assert.Equal(AppPaths.Album(AlbumId), page.Find(".save-bar a").GetAttribute("href"));
        Assert.Equal([AppPaths.AdminHome, AppPaths.AdminAlbums], page.FindAll("nav.breadcrumb a").Select(a => a.GetAttribute("href")));
        await page.InputAsync("#album-summary", "Autre");
        await page.SubmitAsync("form");

        Assert.Equal(AppPaths.Album(AlbumId), new Uri(Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath);
    }

    [Fact]
    public async Task Field_TypedInThenEmptied_IsTheValueRead_WhenThereWasNone()
    {
        // An emptied field is no value, as one never typed in: neither marked nor unsaved.
        var page = OpenAlbum();

        await page.InputAsync("#album-notes", "x");
        await page.InputAsync("#album-notes", "");

        Assert.Empty(page.FindAll(".modified-mark"));
        Assert.Equal("Aucune modification", page.Find(".save-bar-state-long").TextContent.Trim());
    }

    // visuel/saisie-album/contenu.md, rien à enregistrer (decisions of the user, #909).
    [Fact]
    public async Task Saving_IsAccessible_OnlyWhileADatumDiffersFromWhatWasRead()
    {
        var page = OpenAlbum();
        Assert.False(CanSave(page));

        await page.InputAsync("#album-title", "Autre");
        Assert.True(CanSave(page));

        await page.InputAsync("#album-title", "Les Bijoux de la Castafiore");
        Assert.False(CanSave(page));

        // Enter in a field, which submits the form, saves nothing either.
        await page.SubmitAsync("form");
        Assert.DoesNotContain(_api.Written, w => w.Method == HttpMethod.Put);
    }

    // Not saved, it stays accessible while it holds a change; back to what was read, nothing is left to save (decision of the
    // user, #909), by either button.
    [Fact]
    public async Task ASavingThatFailed_CanBeTriedAgain_WhileSomethingIsChanged()
    {
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Technical, HttpStatusCode.InternalServerError);
        var page = OpenAlbum();
        await page.InputAsync("#album-title", "Autre");
        await page.SubmitAsync("form");
        Assert.True(CanSave(page));
        Assert.False(Retry().HasAttribute("disabled"));

        await page.InputAsync("#album-title", "Les Bijoux de la Castafiore");
        Assert.False(CanSave(page));
        Assert.True(Retry().HasAttribute("disabled"));

        await page.InputAsync("#album-title", "Autre encore");
        await page.ClickAsync(".error-actions .button");
        Assert.Equal(2, _api.Written.Count(w => w.Method == HttpMethod.Put));

        AngleSharp.Dom.IElement Retry() => page.Find(".error-actions .button");
    }

    [Fact]
    public async Task Creation_IsAccessible_OnlyOnceSomethingIsEntered()
    {
        var page = OpenNew();
        Assert.False(CanSave(page));

        await page.InputAsync("#album-title", "Zorglub");
        Assert.True(CanSave(page));

        await page.InputAsync("#album-title", "");
        Assert.False(CanSave(page));
    }

    [Fact]
    public async Task Creation_OfATextSearched_IsAccessibleFromTheOpening_UntilItIsEmptied()
    {
        var page = OpenNew("Zorglub");
        Assert.True(CanSave(page));

        await page.InputAsync("#album-title", "");
        Assert.False(CanSave(page));
    }

    // Reloaded after it was modified meanwhile, only « Votre saisie » lines left: nothing to save (#820); the warning about them
    // remains once a datum is modified.
    [Fact]
    public async Task Saving_OfARecordReloaded_IsAccessible_OnlyOnceSomethingIsTakenOrEntered()
    {
        var page = await ReloadedWithATitleEnteredAsync();
        var written = _api.Written.Count;
        Assert.NotEmpty(page.FindAll(".redo-line"));
        Assert.False(CanSave(page));

        await page.SubmitAsync("form");
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal(written, _api.Written.Count);

        await page.ClickAsync(() => page.Find("#album-title-redo").QuerySelectorAll("button")[0]);
        Assert.True(CanSave(page));
    }

    private static bool CanSave<TPage>(IRenderedComponent<TPage> page) where TPage : IComponent =>
        !page.Find(".save-bar-actions button[type=submit]").HasAttribute("disabled");

    [Fact]
    public void Prerendered_Form_CannotBeSaved_UntilItsCircuitAnswers()
    {
        // Sent by the browser before the circuit, the form would be sent as a plain GET, losing what was typed.
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var page = OpenAlbum();

        Assert.True(page.Find(".save-bar button[type=submit]").HasAttribute("disabled"));
    }
    [Fact]
    public async Task Datum_ChangedSinceTheReading_IsMarkedAfterItsLabel_UntilSetBackToWhatWasRead()
    {
        // visuel/saisie-album/contenu.md, données modifiées (#355): the mark compares what is entered to what was read.
        var page = OpenAlbum();
        Assert.Empty(page.FindAll(".modified-mark"));

        await page.InputAsync("#album-title", "Le Lotus rouge");

        Assert.Equal("Modifié", page.Find("label[for=album-title] .modified-mark").TextContent);
        Assert.Single(page.FindAll(".modified-mark"));

        await page.InputAsync("#album-title", "Les Bijoux de la Castafiore");

        Assert.Empty(page.FindAll(".modified-mark"));
    }

    [Fact]
    public async Task NewAlbum_HasNoMark_AllOfItBeingNew()
    {
        var page = OpenNew();

        await page.InputAsync("#album-title", "Le Lotus bleu");
        await page.InputAsync("#album-summary", "Tintin en Chine.");

        Assert.Empty(page.FindAll(".modified-mark"));
    }

    [Fact]
    public async Task Tag_Removed_IsPresentedUntilTheSaving_AndRestored_WhileTheLineIsMarked()
    {
        var page = OpenAlbum();
        var genres = page.FindAll(".classification-tags")[0];

        await page.ClickAsync(() => Tag(page.FindAll(".classification-tags")[0], "Humour").QuerySelector(".tag-remove")!);

        genres = page.FindAll(".classification-tags")[0];
        Assert.NotNull(genres.QuerySelector(".classification-tags-name .modified-mark"));
        var removed = Tag(genres, "Humour");
        Assert.Equal("removed", removed.GetAttribute("data-variant"));
        var restore = removed.QuerySelector(".tag-restore")!;
        Assert.Equal(("Rétablir «\u00A0Humour\u00A0»", "Rétablir"), (restore.GetAttribute("aria-label"), restore.GetAttribute("title")));

        await page.ClickAsync(() => Tag(page.FindAll(".classification-tags")[0], "Humour").QuerySelector(".tag-restore")!);

        Assert.Equal("filled", Tag(page.FindAll(".classification-tags")[0], "Humour").GetAttribute("data-variant"));
        Assert.Empty(page.FindAll(".modified-mark"));
    }

    [Fact]
    public async Task Tag_Added_IsPresentedAsTheOthers_ItsLineMarkedModified()
    {
        var polar = Guid.NewGuid();
        var page = OpenAlbum();
        var tags = page.FindComponents<RecordTags>().Single(t => t.Instance.Kind == RecordKind.Genre);

        await tags.InvokeAsync(() => tags.Instance.OnAdd.InvokeAsync(new RecordOption(polar, "Polar", null)));

        var added = Tag(page.FindAll(".classification-tags")[0], "Polar");
        // One presentation for one meaning, in creation as in modification: the mark of its line alone says the change (#807).
        Assert.Equal("filled", added.GetAttribute("data-variant"));
        Assert.Null(added.QuerySelector(".visually-hidden"));
        Assert.NotNull(page.FindAll(".classification-tags")[0].QuerySelector(".classification-tags-name .modified-mark"));
    }

    [Fact]
    public async Task Reload_AfterAModificationMeanwhile_OffersUnderEachDatum_OnlyWhatDiffersFromTheRecordReloaded()
    {
        // visuel/saisie-album/contenu.md (#329): the record reloaded within the page, what the user had entered offered again.
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.Conflict);
        await page.InputAsync("#album-title", "Le Lotus rouge");
        await page.InputAsync("#album-summary", "Tintin en Chine.");
        await page.SubmitAsync("form");
        // The other modification entered the same summary, and a year the user did not touch.
        _api.Answers[$"/admin/albums/{AlbumId}"] = Bijoux with
        {
            Version = 42,
            Content = Bijoux.Content with { Summary = "Tintin en Chine.", FirstPublicationYear = 1964 },
        };

        await page.ClickAsync(() => page.Find("[role=alert]").QuerySelectorAll("button")[0]);

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Equal("Les Bijoux de la Castafiore", page.Find("#album-title").GetAttribute("value"));
        Assert.Equal("1964", page.Find("#album-publication-year").GetAttribute("value"));
        var line = page.Find("#album-title-redo");
        Assert.Equal("Votre saisie\u00A0: Le Lotus rouge", line.QuerySelector("span")!.TextContent.Trim());
        Assert.Equal(["Reprendre", "Rejeter"], line.QuerySelectorAll("button").Select(b => b.TextContent));
        Assert.Single(page.FindAll(".redo-line"));
        Assert.Empty(page.FindAll(".modified-mark"));
    }

    [Fact]
    public async Task Taking_WhatWasEntered_PutsItBack_TheDatumThenMarked()
    {
        var page = await ReloadedWithATitleEnteredAsync();

        await page.ClickAsync(() => page.Find("#album-title-redo").QuerySelectorAll("button")[0]);

        Assert.Equal("Le Lotus rouge", page.Find("#album-title").GetAttribute("value"));
        Assert.Empty(page.FindAll(".redo-line"));
        Assert.NotNull(page.Find("label[for=album-title] .modified-mark"));
    }

    [Fact]
    public async Task Rejecting_WhatWasEntered_LeavesTheRecordReloaded()
    {
        var page = await ReloadedWithATitleEnteredAsync();

        await page.ClickAsync(() => page.Find("#album-title-redo").QuerySelectorAll("button")[1]);

        Assert.Equal("Les Bijoux de la Castafiore", page.Find("#album-title").GetAttribute("value"));
        Assert.Empty(page.FindAll(".redo-line"));
    }

    [Fact]
    public async Task Saving_WhileWhatWasEnteredIsNeitherTakenNorRejected_WarnsFirst()
    {
        var page = await ReloadedWithATitleEnteredAsync();
        _api.Write = (_, _, _) => FakeAdminApi.Json(Bijoux);
        var written = _api.Written.Count;

        await page.InputAsync("#album-notes", "À relire.");
        await page.SubmitAsync("form");

        var dialog = page.Find("dialog");
        Assert.Equal("Saisie précédente à reprendre ou rejeter", dialog.QuerySelector(".dialog-title")!.TextContent);
        Assert.Equal(["Revenir à la fiche", "Enregistrer quand même"], dialog.QuerySelectorAll(".dialog-actions .button").Select(b => b.TextContent.Trim()));
        Assert.Equal(written, _api.Written.Count);

        await page.ClickAsync("dialog .dialog-actions .button[data-variant=primary]");

        Assert.Equal(written + 1, _api.Written.Count);
    }

    private async Task<IRenderedComponent<AdminAlbumForm>> ReloadedWithATitleEnteredAsync()
    {
        var page = OpenAlbum();
        _api.Write = (_, _, _) => FakeAdminApi.Problem(ProblemTypes.Functional, HttpStatusCode.Conflict);
        await page.InputAsync("#album-title", "Le Lotus rouge");
        await page.SubmitAsync("form");
        _api.Answers[$"/admin/albums/{AlbumId}"] = Bijoux with { Version = 42 };
        await page.ClickAsync(() => page.Find("[role=alert]").QuerySelectorAll("button")[0]);
        return page;
    }

    private IRenderedComponent<AdminAlbumForm> OpenAlbum()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(AppPaths.AdminEditAlbum(AlbumId));
        return Render<AdminAlbumForm>(parameters => parameters
            .Add(p => p.Id, AlbumId)
            .AddCascadingValue(_request.Context));
    }

    private IRenderedComponent<AdminAlbumForm> OpenNew(string? searched = null)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(searched is null ? AppPaths.AdminNewAlbum : AppPaths.NewWithSearched(AppPaths.AdminNewAlbum, searched));
        return Render<AdminAlbumForm>(parameters => parameters.AddCascadingValue(_request.Context));
    }

    // As the choice of a record offers it for the text typed.
    private static Task CreateOnTheSpotAsync(IRenderedComponent<AdminAlbumForm> page, RecordKind kind, string text)
    {
        var tags = page.FindComponents<RecordTags>().Single(t => t.Instance.Kind == kind);
        return tags.InvokeAsync(() => tags.Instance.OnCreate.InvokeAsync(text));
    }

    // As the choice of the series offers it for the title typed, then confirmed in its dialog.
    private static async Task CreateSeriesOnTheSpotAsync(IRenderedComponent<AdminAlbumForm> page, string title)
    {
        var picker = page.FindComponents<RecordPicker>().Single(p => p.Instance.Kind == RecordKind.Series);
        await picker.InvokeAsync(() => picker.Instance.OnCreate.InvokeAsync(title));
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
    }

    private static async Task CreateAuthorOnTheSpotAsync(IRenderedComponent<AdminAlbumForm> page, ContributionRole role, string name)
    {
        var tags = AuthorTags(page, role);
        await tags.InvokeAsync(() => tags.Instance.OnCreate.InvokeAsync(name));
        await page.ClickAsync(".dialog-actions .button[data-variant=primary]");
    }

    // The tags of the authors of a role, in the order of the roles.
    private static IRenderedComponent<RecordTags> AuthorTags(IRenderedComponent<AdminAlbumForm> page, ContributionRole role) =>
        page.FindComponents<RecordTags>().Where(t => t.Instance.Kind == RecordKind.Author).ElementAt((int)role - 1);

    // The tag in error, bordered; its removal, which gets the focus, described by its message.
    private static IElement AssertInError(IElement within, string label)
    {
        var tag = Tag(within, label);
        Assert.Equal("true", tag.GetAttribute("data-invalid"));
        var removal = tag.QuerySelector(".tag-remove")!;
        Assert.Equal("true", removal.GetAttribute("data-error-focus"));
        return removal;
    }

    private static IElement Tag(IElement within, string label) => within.QuerySelectorAll(".tag").Single(t => t.QuerySelector(".tag-text")!.TextContent.Trim() == label);

    private static Task ChooseSeriesAsync(IRenderedComponent<AdminAlbumForm> page, RecordOption? series)
    {
        var picker = page.FindComponents<RecordPicker>().Single(p => p.Instance.Kind == RecordKind.Series);
        return picker.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(series));
    }

    // Its sort key is its title, which none of these has an article to put at its end.
    private static SeriesForm Series(Guid id, string title, string[] genres, string[] universes) => new(
        id, title,
        new SeriesContent(title, null, null, null, false, false, false, null, null,
            new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null), [], [], []),
        1,
        new SeriesFormReferences(null, null,
            [.. genres.Select(g => new GenreListItem(Guid.NewGuid(), g))],
            [.. universes.Select(u => new UniverseInHierarchy(new UniverseListItem(Guid.NewGuid(), u, null, null), []))],
            []),
        DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private static AngleSharp.Dom.IElement SpecialIssueBox<TComponent>(IRenderedComponent<TComponent> page) where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("label.choice").Single(choice => choice.TextContent.Trim() == "Hors-série").QuerySelector("input")!;
}
