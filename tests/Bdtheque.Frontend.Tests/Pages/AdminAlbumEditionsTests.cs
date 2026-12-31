using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The page of the editions and purchase intents of an album (visuel/editions-album/contenu.md): its heading, the album in brief,
/// its editions and its intents with their actions, the button that adds an intent according to the state of the album
/// (fonctionnel/regles-metier/intention-d-acquisition.md), its dialogs and its errors, told apart by role, link and text, never by
/// appearance.
/// </summary>
public sealed class AdminAlbumEditionsTests : BunitContext, IDisposable
{
    private static readonly Guid AlbumId = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
    private static readonly AlbumCover Cover = new(Guid.Parse("01900000-0000-7000-8000-0000000000c1"), TestCovers.Palette);

    private static readonly AlbumSummary Castafiore = new(
        AlbumId, "Les Bijoux de la Castafiore", Guid.NewGuid(), "Tintin", AlbumType.Regular, false, 21, null, null, true);

    private static readonly AlbumEditionItem Original = new(
        new EditionSummary(Guid.Parse("01900000-0000-7000-8000-0000000000e1"), Guid.NewGuid(), "Casterman", null, null, 1963, null),
        Cover, EditionCategory.FirstEdition, BindingType.Hardcover, 62, AcquisitionMode.Purchase, 1987, 2);

    private static readonly AlbumEditionItem Reissue = new(
        new EditionSummary(Guid.Parse("01900000-0000-7000-8000-0000000000e2"), Guid.NewGuid(), "Casterman", null, null, 2007, "978-2-203-00120-8"),
        TestCovers.LandscapeGeneric, null, BindingType.Hardcover, 62, AcquisitionMode.Gift, null, 0);

    private static readonly AlbumPurchaseIntentItem OnEdition = new(
        Guid.Parse("01900000-0000-7000-8000-000000000001"),
        new EditionSummary(Guid.Parse("01900000-0000-7000-8000-0000000000e3"), Guid.NewGuid(), "Casterman", Guid.NewGuid(), "Fac-similé", 2013, null),
        new EditionTraits(EditionCategory.SpecialEdition, EditionFormat.Standard, BindingType.Hardcover, BookOrientation.Portrait, null, 62, true), 2,
        false, new DateTimeOffset(2026, 10, 8, 8, 0, 0, TimeSpan.Zero));

    private static readonly AlbumPurchaseIntentItem OnAlbum = new(
        Guid.Parse("01900000-0000-7000-8000-000000000002"), null, null, 0, true, new DateTimeOffset(2026, 10, 8, 8, 0, 0, TimeSpan.Zero));

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    // A request of a visit of the browser, which the audience measurement records.
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public AdminAlbumEditionsTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        Answer(AlbumState.InCollection, [Original, Reissue], [OnEdition]);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    private enum AlbumState
    {
        InCollection,
        Intended,
        Outside,
    }

    [Fact]
    public void Heading_TheFilDAriane_TheTitleAndTheLabelOfTheAlbum_WithoutLinks()
    {
        var page = Open("");

        // Under its album, which situates the page without leading anywhere, never the path of the entry form of the album
        // (visuel/editions-album/contenu.md, #616).
        Assert.Equal(
            [
                ("Administration", AppPaths.AdminHome), ("Albums", AppPaths.AdminAlbums),
                ("Les Bijoux de la Castafiore (Tintin - T. 21)", null), ("Éditions et intentions d'acquisition", null),
            ],
            page.FindAll(".breadcrumb li").Select(item => (Text(item), item.QuerySelector("a")?.GetAttribute("href"))));
        Assert.Equal("Éditions et intentions d'acquisition", Text(page.Find("h1")));
        // The title alone: the album is named by the fil d'Ariane and by its block, no line under the title repeats it (#824).
        Assert.Equal(["H1"], page.Find(".album-editions-heading").Children.Where(child => child.LocalName != "nav").Select(child => child.TagName));
        Assert.Empty(page.Find(".album-editions-heading").QuerySelectorAll("a.button"));
    }

    [Fact]
    // The album is modified, or seen in the consultation, from its block (decision of the user at the functional validation).
    public void Album_ItsBlockLeadsToItsEntryForm_AndToItsRecord()
    {
        var links = Block(Open(""), "L'album").QuerySelectorAll(".album-brief-links a");

        Assert.Equal(
            [("Voir dans la consultation", null, AppPaths.Album(AlbumId)), ("Modifier", "Modifier l'album", AppPaths.AdminEditAlbum(AlbumId))],
            links.Select(link => (Text(link), link.GetAttribute("aria-label"), link.GetAttribute("href"))));
    }

    [Fact]
    public void Album_InBrief_ItsCoverLabelAuthorsDateAndMembership()
    {
        var album = Open("").Find(".album-brief");

        Assert.Equal(VisualMediaRoutes.Display(Cover.VisualId!.Value), album.QuerySelector(".cover")!.GetAttribute("src"));
        Assert.Equal("Les Bijoux de la Castafiore (Tintin - T. 21)", Text(album.QuerySelector(".album-brief-label")!));
        Assert.Equal("Hergé", Text(album.QuerySelector(".album-brief-authors")!));
        Assert.Equal("Première publication : avril 1963", Text(album.QuerySelector(".album-brief-date")!));
        Assert.Equal("Possédé", Text(album.QuerySelector(".tag")!));
        // No help: « Modifier » and the title of the page say enough (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Null(Block(Open(""), "L'album").QuerySelector(".album-editions-help"));
    }

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        Answer(AlbumState.InCollection, [Reissue], [], TestCovers.LandscapeGeneric);

        var page = Open("");

        Assert.NotNull(page.Find(".album-brief-cover svg.cover-landscape"));
        Assert.NotNull(page.Find(".edition-cover svg.cover-landscape"));
    }

    [Fact]
    public void Editions_TheirCountTheNewEdition_AndEachRowWithItsDetail()
    {
        var editions = Block(Open(""), "Les éditions");

        Assert.Equal("2 éditions", Text(editions.QuerySelector(".album-editions-count")!));
        var create = editions.QuerySelector(".album-editions-toolbar a.button")!;
        Assert.Equal(("Nouvelle édition", AppPaths.AdminNewAlbumEdition(AlbumId)), (Text(create), create.GetAttribute("href")));
        Assert.Equal(
            [
                ("Casterman [1963]", "Édition originale · Cartonnée · 62 pages", "Achat, 1987 · 2 visuels"),
                ("Casterman [2007] - ISBN 978-2-203-00120-8", "Cartonnée · 62 pages", "Offerte · Aucun visuel"),
            ],
            editions.QuerySelectorAll(".edition-row").Select(row => (
                Text(row.QuerySelector(".row-entry")!), Text(row.QuerySelector(".edition-sub")!), Text(row.QuerySelector(".edition-detail")!))));
        // No help: « Modifier » of each row says enough (visuel/charte-graphique/convivialite-et-efficacite.md, notes).
        Assert.Null(editions.QuerySelector(".album-editions-help"));
    }

    [Fact]
    public void Editions_EachIsModifiedOnItsForm_SeenInTheConsultation_OrDeleted()
    {
        var row = Block(Open(""), "Les éditions").QuerySelectorAll(".edition-row")[0];
        var id = Original.Edition.Id;

        var edit = row.QuerySelector(".edition-actions a.button")!;
        Assert.Equal(
            ("Modifier", "Modifier «\u00A0Casterman [1963]\u00A0»", AppPaths.AdminEditEdition(AlbumId, id)),
            (Text(edit), edit.GetAttribute("aria-label"), edit.GetAttribute("href")));
        // « Modifier » alone opens the record: the entry of the row is no link (visuel/liste-albums/contenu.md, Actions d'une ligne).
        Assert.Equal(["Modifier «\u00A0Casterman [1963]\u00A0»"], row.QuerySelectorAll($"a[href='{AppPaths.AdminEditEdition(AlbumId, id)}']").Select(link => link.GetAttribute("aria-label")));
        Assert.Equal(
            [
                ("Voir dans la consultation", AppPaths.Album(AlbumId)),
                ("Déplacer vers un autre album…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?move={id}"),
                ("Supprimer l'édition…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?delete-edition={id}"),
            ],
            Items(row));
    }

    [Fact]
    public void Editions_None_SaysIt()
    {
        Answer(AlbumState.Outside, [], []);

        var editions = Block(Open(""), "Les éditions");

        // The sentence in place of the count, without an empty frame under it (#824).
        Assert.Equal("Aucune édition dans la collection.", Text(editions.QuerySelector(".album-editions-count")!));
        Assert.Empty(editions.QuerySelectorAll(".edition-rows"));
    }

    [Fact]
    // An album targeted by an intent on itself has no edition: its first one is added by confirming the purchase.
    public void Editions_OfAnAlbumItselfTargeted_HaveNoCreation_ButTheHelpOfThePurchase()
    {
        Answer(AlbumState.Intended, [], [OnAlbum]);

        var editions = Block(Open(""), "Les éditions");

        Assert.Empty(editions.QuerySelectorAll("a.button"));
        Assert.Equal(
            "L'album est visé par une intention d'acquisition : sa première édition s'ajoute en confirmant l'acquisition.",
            Text(editions.QuerySelector(".album-editions-help")!));
    }

    [Fact]
    public void Intents_OnAnEdition_TheEditionItsDetailAndItsDate_AndTheirActions()
    {
        var intents = Block(Open(""), "Les intentions d'acquisition");

        Assert.Equal("1 intention d'acquisition", Text(intents.QuerySelector(".album-editions-count")!));
        var row = Assert.Single(intents.QuerySelectorAll(".intent-row"));
        Assert.Equal(
            // The summary of the edition targeted, the same wherever an intent is presented, and the number of its visuals after the
            // date, as the detail of an edition (fonctionnel/regles-metier/intention-d-acquisition.md, visuel/editions-album/contenu.md).
            ("Édition", "Casterman (Fac-similé) [2013]", "Édition spéciale · Normal (A4) · Cartonnée · Portrait · 62 pages", "Posée le 08/10/2026 · 2 visuels"),
            (Text(row.QuerySelector(".tag")!), Text(row.QuerySelector(".intent-target-detail")!), Text(row.QuerySelector(".intent-sub")!),
                Text(row.QuerySelector(".intent-created")!)));
        // Its main action is « Modifier », presented as that of an edition, which opens its form; the purchase is confirmed from
        // the list of the intents, not here, and the menu does not repeat « Modifier » (#444).
        var edit = Assert.Single(row.QuerySelectorAll(".intent-actions a.button"));
        Assert.Equal(
            ("Modifier", "Modifier l'intention : « Casterman (Fac-similé) [2013] »", AppPaths.AdminEditEdition(AlbumId, OnEdition.Edition!.Id)),
            (Text(edit), Normalized(edit.GetAttribute("aria-label")!), edit.GetAttribute("href")));
        Assert.True(edit.HasAttribute("data-icon-only-on-smartphone"));
        // The album has other editions: the intent does not turn into one on the whole album; it moves to another album with its
        // edition (fonctionnel/regles-metier/deplacement-d-une-edition.md), its removal set apart.
        Assert.Equal(
            [
                ("Déplacer vers un autre album…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?move={OnEdition.Edition!.Id}"),
                ("Retirer l'intention…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?remove-intent={OnEdition.Id}"),
            ],
            Items(row));
        Assert.Single(row.QuerySelectorAll(".menu-separator"));
        Assert.Equal(
            "Une intention ne vise l'album entier que tant qu'il n'a aucune édition, possédée ou visée ; ensuite, elle vise une édition précise, saisie sans exemplaire ni valeur.",
            Text(intents.QuerySelector(".album-editions-help")!));
    }

    [Fact]
    public void Intents_OnTheAlbum_AnyEditionDoing_AndConvertibleToAnEdition()
    {
        Answer(AlbumState.Intended, [], [OnAlbum]);

        var row = Assert.Single(Block(Open(""), "Les intentions d'acquisition").QuerySelectorAll(".intent-row"));

        Assert.Equal(("Album", "toute édition"), (Text(row.QuerySelector(".tag")!), Text(row.QuerySelector(".intent-target-detail")!)));
        Assert.Null(row.QuerySelector(".intent-sub"));
        // Nothing to modify: its main action turns it into an intent on an edition, which its menu no longer repeats (#444).
        var convert = Assert.Single(row.QuerySelectorAll(".intent-actions a.button"));
        Assert.Equal(
            ("Viser une édition…", "Viser une édition plutôt que l'album", AppPaths.AdminConvertPurchaseIntentToEdition(AlbumId, OnAlbum.Id)),
            (Text(convert), Normalized(convert.GetAttribute("aria-label")!), convert.GetAttribute("href")));
        Assert.True(convert.HasAttribute("data-icon-only-on-smartphone"));
        Assert.Equal([("Retirer l'intention…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?remove-intent={OnAlbum.Id}")], Items(row));
        Assert.Empty(row.QuerySelectorAll(".menu-separator"));
    }

    [Fact]
    public void Intents_OnTheOnlyEditionOfAnAlbum_ConvertibleToTheAlbum()
    {
        Answer(AlbumState.Intended, [], [OnEdition with { IsConvertible = true }]);

        var row = Assert.Single(Block(Open(""), "Les intentions d'acquisition").QuerySelectorAll(".intent-row"));

        Assert.Equal(
            [
                ("Viser plutôt l'album…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?intent-to-album={OnEdition.Id}"),
                ("Déplacer vers un autre album…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?move={OnEdition.Edition!.Id}"),
                ("Retirer l'intention…", $"{AppPaths.AdminAlbumEditions(AlbumId)}?remove-intent={OnEdition.Id}"),
            ],
            Items(row));
        Assert.Single(row.QuerySelectorAll(".menu-separator"));
    }

    [Fact]
    // Without edition, owned or targeted, the album itself may be targeted, or a new edition: a choice of two.
    public void NewIntent_OfAnAlbumWithoutEditionNorIntent_ChoosesTheAlbumOrANewEdition()
    {
        Answer(AlbumState.Outside, [], []);

        var intents = Block(Open(""), "Les intentions d'acquisition");

        Assert.Equal("Aucune intention d'acquisition.", Text(intents.QuerySelector(".album-editions-count")!));
        Assert.Empty(intents.QuerySelectorAll(".intent-rows"));
        Assert.Equal("Nouvelle intention d'acquisition", Text(intents.QuerySelector(".actions-menu button.button")!));
        Assert.Equal(
            [
                ("Sur l'album… Toute édition de l'album fera l'affaire.", null),
                ("Sur une nouvelle édition… Une édition précise, saisie sans exemplaire ni valeur.", AppPaths.AdminNewPurchaseIntent(AlbumId)),
            ],
            Items(intents));
        // Nothing to enter for an intent on the whole album: the choice sets it at once, under the version of the album.
        var form = intents.QuerySelector(".actions-menu-panel form[method='post']")!;
        Assert.Equal(("submit", "42"), (form.QuerySelector(".menu-item")!.GetAttribute("type"), form.QuerySelector("input[name='Version']")!.GetAttribute("value")));
    }

    [Fact]
    // Once an edition is known, owned or targeted, only a precise edition may be targeted: a plain button.
    public void NewIntent_OfAnAlbumWithAnEdition_TargetsAnEdition()
    {
        var intents = Block(Open(""), "Les intentions d'acquisition");

        var create = intents.QuerySelector(".album-editions-toolbar a.button")!;
        Assert.Equal(("Nouvelle intention sur une édition…", AppPaths.AdminNewPurchaseIntent(AlbumId)), (Text(create), create.GetAttribute("href")));
    }

    [Fact]
    public void NewIntent_OfAnAlbumItselfTargeted_IsNotOffered()
    {
        Answer(AlbumState.Intended, [], [OnAlbum]);

        var intents = Block(Open(""), "Les intentions d'acquisition");

        Assert.Empty(intents.QuerySelectorAll(".album-editions-toolbar .button"));
    }

    [Fact]
    public void Dates_OfTheAlbum_InItsBlock_IntroducedByWhatTheyConcern()
    {
        Assert.Equal(
            "Album créé le 04/03/2026 11:00, modifié le 08/11/2026 21:08.", Text(Block(Open(""), "L'album").QuerySelector(".album-editions-dates")!));
        // The last of the block, nothing after them.
        Assert.EndsWith("modifié le 08/11/2026 21:08.", Text(Block(Open(""), "L'album")), StringComparison.Ordinal);
    }

    [Fact]
    public void Deletion_OfAnEdition_AnnouncesWhatGoesWithIt_AndTheAlbumLeavingTheCollection()
    {
        var id = Original.Edition.Id;
        _api.Answers[$"/admin/albums/{AlbumId}/editions/{id}/deletion-impact"] = new DeletionImpact(
            [], [], [new ImpactCount(EntityKind.EditionVisual, 2)], [new ImpactCount(EntityKind.Album, 1)], "f1");

        var dialog = Open($"delete-edition={id}").Find("dialog");

        Assert.Equal(("Supprimer cette édition ?", "Casterman [1963]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La suppression est définitive.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(
            ["Suppression aussi de 2 visuels", "Sortie de la collection de 1 album"],
            dialog.QuerySelectorAll(".deletion-impact li").Select(Text));
        var form = dialog.QuerySelector("form[method='post']")!;
        Assert.Equal(
            [("Version", "42"), ("Fingerprint", "f1")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "Version" or "Fingerprint")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        Assert.Equal(AppPaths.AdminAlbumEditions(AlbumId), dialog.QuerySelector("[data-dialog-close]")!.GetAttribute("href"));
    }

    [Fact]
    public void Removal_OfAnIntentOnAnEdition_AnnouncesTheVisualsOfTheEditionTargeted()
    {
        _api.Answers[$"/admin/albums/{AlbumId}/purchase-intents/{OnEdition.Id}/deletion-impact"] = new DeletionImpact(
            [], [], [new ImpactCount(EntityKind.EditionVisual, 1)], [], "f2");

        var dialog = Open($"remove-intent={OnEdition.Id}").Find("dialog");

        Assert.Equal(("Retirer cette intention d'acquisition ?", "Les Bijoux de la Castafiore (Tintin - T. 21) · Casterman (Fac-similé) [2013]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("Le retrait est définitif.", Text(dialog.QuerySelector(".dialog-body > p")!));
        // The edition targeted goes with its intent without being counted, the intent removed standing for it: only its visuals
        // are (fonctionnel/regles-metier/suppression-des-entites.md).
        Assert.Equal(["Suppression aussi de 1 visuel"], dialog.QuerySelectorAll(".deletion-impact li").Select(Text));
    }

    [Fact]
    public void ConversionToAlbum_ADialogThatSaysTheEditionTargetedIsDeleted_WithTheImpactOfTheRemoval()
    {
        Answer(AlbumState.Intended, [], [OnEdition with { IsConvertible = true }]);
        _api.Answers[$"/admin/albums/{AlbumId}/purchase-intents/{OnEdition.Id}/deletion-impact"] = new DeletionImpact(
            [], [], [new ImpactCount(EntityKind.EditionVisual, 1)], [], "f2");

        var dialog = Open($"intent-to-album={OnEdition.Id}", recorded: true).Find("dialog");

        Assert.Equal(("Viser plutôt l'album ?", "Les Bijoux de la Castafiore (Tintin - T. 21) · Casterman (Fac-similé) [2013]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal("La conversion est définitive : l'édition visée est supprimée.", Text(dialog.QuerySelector(".dialog-body > p")!));
        Assert.Equal(["Suppression aussi de 1 visuel"], dialog.QuerySelectorAll(".deletion-impact li").Select(Text));
        Assert.Equal("Viser l'album", Text(dialog.QuerySelector("form[method='post'] button[type='submit']")!));
        Assert.Equal(AppPaths.AdminAlbumEditions(AlbumId), dialog.QuerySelector("[data-dialog-close]")!.GetAttribute("href"));
        Assert.Contains("admin.album-editions.intent-conversion", _audience.Functions);
    }

    [Fact]
    public void ConversionToAlbum_OfAnIntentThePageDoesNotOfferToConvert_OpensNoDialog()
    {
        // Another edition of the album is known: an address written by hand opens nothing.
        Assert.Empty(Open($"intent-to-album={OnEdition.Id}").FindAll("dialog"));
    }

    [Fact]
    public void Removal_OfAnIntentOnTheAlbum_TakesNothingElse()
    {
        Answer(AlbumState.Intended, [], [OnAlbum]);
        _api.Answers[$"/admin/albums/{AlbumId}/purchase-intents/{OnAlbum.Id}/deletion-impact"] = new DeletionImpact([], [], [], [], "f3");

        var dialog = Open($"remove-intent={OnAlbum.Id}").Find("dialog");

        Assert.Equal("Les Bijoux de la Castafiore (Tintin - T. 21)", Text(dialog.QuerySelector(".dialog-subject")!));
        Assert.Equal("Aucune autre fiche n'est concernée.", Text(dialog.QuerySelector(".deletion-impact p")!));
    }

    [Fact]
    // The dialogs open on what the page offers: an address written by hand opens none.
    public void Dialogs_OnWhatThePageDoesNotOffer_OpenNone()
    {
        Assert.Empty(Open($"delete-edition={Guid.NewGuid()}").FindAll("dialog"));
        Assert.Empty(Open($"remove-intent={Guid.NewGuid()}").FindAll("dialog"));
    }

    [Fact]
    public void Error_OfTheApi_IsPresentedInsteadOfThePage()
    {
        _api.Failures[ApiPath] = HttpStatusCode.InternalServerError;

        var page = Open("");

        Assert.Equal("technical", page.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(page.FindAll(".album-brief"));
    }

    [Fact]
    public void Audience_TheScreenWithItsAlbum()
    {
        Open("", recorded: true);

        Assert.Equal(["admin.album-editions"], _audience.Functions);
    }

    [Fact]
    public void Audience_TheActionOfADialog_ThenTheScreen()
    {
        _api.Answers[$"/admin/albums/{AlbumId}/editions/{Original.Edition.Id}/deletion-impact"] = new DeletionImpact([], [], [], [], "f1");

        Open($"delete-edition={Original.Edition.Id}", recorded: true);

        Assert.Equal(["admin.album-editions.edition-deletion", "admin.album-editions"], _audience.Functions);
    }

    // Back from the saving of an edition or of an intent opened from the page, its row is signalled as the record saved of a list
    // (visuel/editions-album/contenu.md, #715), and no link of the page carries it further.
    [Fact]
    public void Saved_AnEdition_ItsRowSignalled_AndItAlone()
    {
        var page = Open($"saved={Reissue.Edition.Id}");

        var row = Assert.Single(page.FindAll(".saved-mark")).Closest("[role='row']")!;
        Assert.Contains("edition-row", row.ClassList);
        Assert.Contains("2007", Text(row));
        Assert.DoesNotContain(page.FindAll("a[href]"), link => link.GetAttribute("href")!.Contains("saved=", StringComparison.Ordinal));
    }

    [Fact]
    public void Saved_TheEditionAnIntentTargets_TheRowOfTheIntentSignalled()
    {
        var page = Open($"saved={OnEdition.Edition!.Id}");

        Assert.Contains("intent-row", Assert.Single(page.FindAll(".saved-mark")).Closest("[role='row']")!.ClassList);
    }

    // The album of destination is chosen as the other album of a merge, those that resemble the album of the edition proposed before
    // any search, the first chosen (fonctionnel/regles-metier/deplacement-d-une-edition.md).
    [Fact]
    public void Move_OfAnEdition_ProposesTheAlbumsThatResembleItsAlbum_AndContinuesOnThePage()
    {
        var path = $"/admin/albums?resembling={AlbumId}&pageSize={Components.Lists.MergeDialog.SuggestionCount}";
        _api.Answers[path] = new AlbumAdminList(new Page<AlbumAdminListItem>([LotusRow], 1, 50, 1), NoAlbumFilters);

        var dialog = Open($"move={Original.Edition.Id}", recorded: true).Find("dialog");

        Assert.Equal(("Déplacer vers un autre album", "Casterman [1963]", "Vers quel album déplacer cette édition ?"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!), Text(dialog.QuerySelector(".dialog-body > p")!)));
        Assert.Equal("Albums pressentis", Text(dialog.QuerySelector(".merge-suggestions")!));
        Assert.Equal(
            [("Le Lotus bleu (Tintin - T. 5)", "Hergé · 1936 · 1 édition")],
            dialog.QuerySelectorAll(".merge-candidate").Select(c => (Text(c.QuerySelector("strong")!), Text(c.QuerySelector("strong + span")!))));
        // The search keeps the dialog open; « Continuer » leads to its confirmation, on the page, with the album chosen.
        Assert.Equal("moveQ", dialog.QuerySelector("input[type=search]")!.GetAttribute("name"));
        var next = dialog.QuerySelector("#edition-move-continue")!;
        Assert.Equal(AppPaths.AdminAlbumEditions(AlbumId), next.GetAttribute("action"));
        Assert.Equal(
            [("move", Original.Edition.Id.ToString())],
            next.QuerySelectorAll("input[type='hidden']").Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        var choice = dialog.QuerySelector(".merge-candidate input[type='radio']")!;
        Assert.Equal(("moveTo", Lotus.Id.ToString(), "edition-move-continue"), (choice.GetAttribute("name"), choice.GetAttribute("value"), choice.GetAttribute("form")));
        Assert.Equal(["admin.album-editions.edition-move", "admin.album-editions"], _audience.Functions);
    }

    // The address of the page is read as that of a list: a blank search of the album of destination is none, the albums that resemble
    // the album of the edition proposed again; a search is read without its surrounding blanks.
    [Fact]
    public void Move_ASearchOfTheAlbumOfDestination_IsReadAsInAList()
    {
        _api.Answers[$"/admin/albums?resembling={AlbumId}&pageSize={Components.Lists.MergeDialog.SuggestionCount}"] =
            new AlbumAdminList(new Page<AlbumAdminListItem>([LotusRow], 1, 50, 1), NoAlbumFilters);
        _api.Answers["/admin/albums?q=lotus&pageSize=11"] = new AlbumAdminList(new Page<AlbumAdminListItem>([LotusRow], 1, 50, 1), NoAlbumFilters);

        var blank = Open($"move={Original.Edition.Id}&moveQ=%20%20").Find("dialog");
        var padded = Open($"move={Original.Edition.Id}&moveQ=%20lotus%20").Find("dialog");

        Assert.Equal("Albums pressentis", Text(blank.QuerySelector(".merge-suggestions")!));
        Assert.Equal("", blank.QuerySelector("input[type=search]")!.GetAttribute("value") ?? "");
        Assert.Equal("lotus", padded.QuerySelector("input[type=search]")!.GetAttribute("value"));
        Assert.Equal(["Le Lotus bleu (Tintin - T. 5)"], padded.QuerySelectorAll(".merge-candidate strong").Select(Text));
    }

    // The confirmation says the move, the edition targeted moving with its intent, then each consequence, the intent on the whole
    // album of destination set apart as a deletion (fonctionnel/regles-metier/deplacement-d-une-edition.md, confirmation).
    [Fact]
    public void Move_OfAnIntent_IsConfirmed_WithTheIntentOnTheWholeAlbumOfDestinationWithdrawn()
    {
        var edition = OnEdition.Edition!;
        _api.Answers[$"/admin/editions/{edition.Id}/move?to={Lotus.Id}"] = new EditionMovePreview(edition, true, Castafiore, 42, Lotus, 7, true, false);

        var dialog = Open($"move={edition.Id}&moveTo={Lotus.Id}").Find("dialog");

        Assert.Equal(("Déplacer vers cet album ?", "Les Bijoux de la Castafiore (Tintin - T. 21) · Casterman (Fac-similé) [2013]"),
            (Text(dialog.QuerySelector(".dialog-title")!), Text(dialog.QuerySelector(".dialog-subject")!)));
        Assert.Equal(
            "L'intention d'acquisition de l'édition « Casterman (Fac-similé) [2013] » passera, avec son édition, de l'album « Les Bijoux de la Castafiore (Tintin - T. 21) » à l'album « Le Lotus bleu (Tintin - T. 5) ».",
            Text(dialog.QuerySelector(".edition-move-sentence")!));
        Assert.Null(dialog.QuerySelector(".edition-move-leaving"));
        Assert.Equal("Sera supprimé :", Text(dialog.QuerySelector(".merge-removals-title")!));
        Assert.Equal(
            ["l'intention d'acquisition de l'album « Le Lotus bleu (Tintin - T. 5) » : l'album aura des éditions"],
            dialog.QuerySelectorAll(".merge-removals li").Select(Text));
        var form = dialog.QuerySelector("form[method='post']")!;
        Assert.Equal(
            [("FromVersion", "42"), ("ToVersion", "7")],
            form.QuerySelectorAll("input[type='hidden']").Where(input => input.GetAttribute("name") is "FromVersion" or "ToVersion")
                .Select(input => (input.GetAttribute("name"), input.GetAttribute("value"))));
        Assert.Equal("Déplacer l'intention", Text(form.QuerySelector("button[type='submit']")!));
        Assert.Equal(AppPaths.AdminAlbumEditions(AlbumId), dialog.QuerySelector("[data-dialog-close]")!.GetAttribute("href"));
    }

    [Fact]
    public void Move_OfTheLastOwnedEdition_SaysTheAlbumLeavesTheCollection_WithoutDeletion()
    {
        _api.Answers[$"/admin/editions/{Original.Edition.Id}/move?to={Lotus.Id}"] =
            new EditionMovePreview(Original.Edition, false, Castafiore, 42, Lotus, 7, false, true);

        var dialog = Open($"move={Original.Edition.Id}&moveTo={Lotus.Id}").Find("dialog");

        Assert.Equal(
            "L'édition « Casterman [1963] » passera de l'album « Les Bijoux de la Castafiore (Tintin - T. 21) » à l'album « Le Lotus bleu (Tintin - T. 5) ».",
            Text(dialog.QuerySelector(".edition-move-sentence")!));
        Assert.Equal("L'album « Les Bijoux de la Castafiore (Tintin - T. 21) » sortira de la collection.", Text(dialog.QuerySelector(".edition-move-leaving")!));
        Assert.Null(dialog.QuerySelector(".merge-removals"));
        Assert.Equal("Déplacer l'édition", Text(dialog.QuerySelector("form[method='post'] button[type='submit']")!));
    }

    [Fact]
    public void Move_OfAnEditionThePageDoesNotPresent_OpensNoDialog()
    {
        Assert.Empty(Open($"move={Guid.NewGuid()}").FindAll("dialog"));
    }

    private static readonly AlbumSummary Lotus = new(
        Guid.Parse("01900000-0000-7000-8000-0000000000a5"), "Le Lotus bleu", Guid.NewGuid(), "Tintin", AlbumType.Regular, false, 5, null, null, true);

    private static readonly AlbumAdminListItem LotusRow = new(
        Lotus, TestCovers.Generic, [new AuthorListItem(Guid.NewGuid(), null, null, "Hergé")], 1936, null, 1, 0, AlbumCollectionState.InCollection,
        new DateTimeOffset(2026, 11, 8, 20, 8, 0, TimeSpan.Zero), 7);

    private static readonly AlbumListFilters NoAlbumFilters = new(null, null, null, null, null, null);

    private static string ApiPath => $"/admin/albums/{AlbumId}/editions-and-purchase-intents";

    private IRenderedComponent<AdminAlbumEditions> Open(string criteria, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"{AppPaths.AdminAlbumEditions(AlbumId)}?{criteria}");
        return Render<AdminAlbumEditions>(parameters =>
        {
            parameters.Add(page => page.Id, AlbumId);
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private void Answer(AlbumState state, IReadOnlyList<AlbumEditionItem> editions, IReadOnlyList<AlbumPurchaseIntentItem> intents, AlbumCover? cover = null) =>
        _api.Answers[ApiPath] = new AlbumEditionsPage(
            new AlbumAdminListItem(
                Castafiore with { IsInCollection = state == AlbumState.InCollection },
                cover ?? (editions.Count > 0 ? Cover : TestCovers.Generic),
                [new AuthorListItem(Guid.NewGuid(), null, null, "Hergé")],
                1963, 4, editions.Count, intents.Count,
                state switch
                {
                    AlbumState.InCollection => AlbumCollectionState.InCollection,
                    AlbumState.Intended => AlbumCollectionState.PurchaseIntent,
                    _ => AlbumCollectionState.OutsideCollection,
                },
                new DateTimeOffset(2026, 11, 8, 20, 8, 0, TimeSpan.Zero), 42),
            new DateTimeOffset(2026, 3, 4, 10, 0, 0, TimeSpan.Zero),
            editions,
            intents);

    // A block of the page, by its title.
    private static IElement Block(IRenderedComponent<AdminAlbumEditions> page, string title) =>
        page.FindAll("section.block").Single(block => Text(block.QuerySelector(".block-title")!) == title);

    private static List<(string Text, string? Href)> Items(IElement element) =>
        [.. element.QuerySelectorAll(".actions-menu-panel .menu-item").Select(item => (Text(item), item.GetAttribute("href")))];

    private static string Text(IElement element) => Normalized(element.TextContent);

    // The non-breaking spaces of a label as plain ones.
    private static string Normalized(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
