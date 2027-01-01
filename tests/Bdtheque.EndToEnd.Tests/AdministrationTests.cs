extern alias frontend;

using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The access to the administration (contraintes-techniques/architecture-deploiement/authentification.md): the login, back to
/// the page asked for, the refusal of wrong credentials, and the logout from the menu.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed partial class AdministrationAccessTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    [Theory, InEachTheme]
    public async Task Administrator_SignsIn_AndIsLedBackToThePageAskedFor(string theme)
    {
        var page = await NewPageAsync(theme);

        await page.GotoAsync(AppPaths.AdminHome);

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminLogin, $"?{AppPaths.ReturnUrlParameter}=%2Fadmin"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Connexion à l'administration");
        await page.GetByLabel("Identifiant").FillAsync(ApplicationHost.AdminLogin);
        await page.GetByLabel("Mot de passe").FillAsync(ApplicationHost.AdminPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Se connecter" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminHome));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Administration");
    }

    [Theory, InEachTheme]
    public async Task WrongPassword_IsRefused_AsAnErrorToCorrect(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AdminLogin);

        await page.GetByLabel("Identifiant").FillAsync(ApplicationHost.AdminLogin);
        await page.GetByLabel("Mot de passe").FillAsync("not-the-password");
        await page.GetByRole(AriaRole.Button, new() { Name = "Se connecter" }).ClickAsync();

        var error = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(error).ToHaveAttributeAsync("data-error-category", "business");
        await Assertions.Expect(error).ToContainTextAsync("Connexion refusée");
        await Assertions.Expect(error).ToContainTextAsync("Identifiant ou mot de passe incorrect");
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminLogin));
        // Still refused at the address of the administration: no cookie was given.
        await page.GotoAsync(AppPaths.AdminHome);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"{Regex.Escape(AppPaths.AdminLogin)}\?"));

        // Signed in, which forgets the failure: the attempts are counted for the whole application, which the other tests
        // of the collection share, and failures left behind, one per theme, would end up refusing their logins.
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);
    }

    [Theory, InEachTheme]
    public async Task ReturnPage_OfAnotherSite_IsNeverFollowed(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync($"{AppPaths.AdminLogin}?{AppPaths.ReturnUrlParameter}=%2F%2Fother.example%2F");

        await page.GetByLabel("Identifiant").FillAsync(ApplicationHost.AdminLogin);
        await page.GetByLabel("Mot de passe").FillAsync(ApplicationHost.AdminPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Se connecter" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminHome));
    }

    [Theory, InEachTheme]
    public async Task Administrator_SignsOutFromTheMenu_AndTheAdministrationAsksForTheLoginAgain(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.GetByRole(AriaRole.Button, new() { Name = "Menu" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Se déconnecter" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.Home));
        await page.GotoAsync(AppPaths.AdminHome);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"{Regex.Escape(AppPaths.AdminLogin)}\?"));
    }

    [Theory, InEachTheme]
    public async Task LoginPage_OnceSignedIn_LeadsStraightToTheAdministration(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.GotoAsync(AppPaths.AdminLogin);

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminHome));
    }
}

/// <summary>
/// The home page of the administration (visuel/administration/contenu.md), on an application of its own: it presents the
/// whole base, which the other tests change. Its captures are in <see cref="Captures.AdminHomeCaptureTests"/>.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class AdminHomeTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    [Theory, InEachTheme]
    public async Task Administrator_SeesTheRecordsTheChecksAndTheLatestChanges(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        // The title of a card is the link to its list (#431).
        var albumsList = page.GetByRole(AriaRole.Heading, new() { Name = "Albums, voir la liste", Exact = true }).GetByRole(AriaRole.Link);
        var albums = page.Locator(".admin-record", new() { Has = albumsList });
        await Assertions.Expect(albums.Locator(".admin-record-count")).ToHaveTextAsync("4");
        await Assertions.Expect(albums.Locator(".admin-record-detail")).ToHaveTextAsync("catalogués : 1");
        var check = page.GetByRole(AriaRole.Link, new() { Name = "ISBN au chiffre de contrôle incohérent" });
        await Assertions.Expect(check.Locator(".admin-check-count")).ToHaveTextAsync("1");
        // The genre deleted is no record any more; the album renamed, under its new title.
        var changes = page.Locator(".admin-change-label");
        await Assertions.Expect(changes.First).ToHaveTextAsync("Le Nid des Marsupilamis (Spirou et Fantasio - T. 12)");
        await Assertions.Expect(changes).Not.ToContainTextAsync(["Polar"]);

        await albumsList.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbums));
    }

    // On a smartphone, the cards of the records are on two columns, and a large number, which the data of the tests do not have,
    // stays whole in its card (visuel/administration/contenu.md, #822).
    [Theory, InEachTheme]
    public async Task Records_OnASmartphone_AreOnTwoColumns_ALargeNumberWhole(string theme)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = 414, Height = 896 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);
        await PageReadiness.WaitAsync(page);

        var layout = await page.EvaluateAsync<double[]>("""
            () => {
                const cards = [...document.querySelectorAll('.admin-record')];
                for (const card of cards)
                    card.querySelector('.admin-record-count').textContent = '12\u202f847';
                const overflow = card => Math.max(...[...card.children].map(child => child.getBoundingClientRect().right))
                    - card.getBoundingClientRect().right;
                return [
                    new Set(cards.map(card => Math.round(card.getBoundingClientRect().left))).size,
                    Math.max(...cards.map(overflow)),
                    Math.max(...cards.map(card => card.querySelector('.admin-record-count').getClientRects().length)),
                ];
            }
            """);

        Assert.Equal(2, layout[0]);
        Assert.True(layout[1] <= 0, $"{theme}: a card overflows by {layout[1]}px.");
        Assert.Equal(1, layout[2]);
    }

    // The four buttons of creation hold on one line or, too narrow for it, on two lines of two, their « + » always shown
    // (visuel/administration/contenu.md, #930), and the page never scrolls sideways.
    [Theory]
    [InEachTheme(320)]
    [InEachTheme(360)]
    [InEachTheme(375)]
    [InEachTheme(384)]
    [InEachTheme(390)]
    [InEachTheme(414)]
    [InEachTheme(1280)]
    public async Task Creations_AtEveryWidth_OnOneLineOrTwoLinesOfTwo_WithoutThePageOverflowing(string theme, int width)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 896 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);
        await PageReadiness.WaitAsync(page);

        var lines = await page.EvaluateAsync<int[]>("""
            () => Object.values(Object.groupBy(document.querySelectorAll('.admin-create .button'), button => Math.round(button.getBoundingClientRect().top)))
                .map(line => line.length)
            """);
        var cramped = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.admin-create .button')]
                .filter(button => button.scrollWidth > button.clientWidth || button.querySelector('.icon').getClientRects().length === 0
                    || button.getBoundingClientRect().right > button.closest('.admin-create').getBoundingClientRect().right + 0.5)
                .map(button => button.textContent.trim())
            """);
        var overflow = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

        Assert.True(overflow == 0, $"{theme} at {width}px: the page overflows by {overflow}px.");
        Assert.True(lines is [4] or [2, 2], $"{theme} at {width}px: lines of {string.Join(" + ", lines)} buttons.");
        Assert.Empty(cramped);
        if (width >= 414)
            Assert.Equal([4], lines);
        if (width == 320)
            Assert.Equal([2, 2], lines);
    }

    [Theory, InEachTheme]
    public async Task Menu_GivesTheNumberOfRecords_AndLeadsToTheLists(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.GetByRole(AriaRole.Button, new() { Name = "Menu" }).ClickAsync();
        var albums = page.GetByRole(AriaRole.Navigation, new() { Name = "Plan de l'administration" }).GetByRole(AriaRole.Link, new() { Name = "Albums" });
        await Assertions.Expect(albums.Locator(".admin-menu-count")).ToHaveTextAsync("4");

        await albums.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbums));
    }
}

/// <summary>
/// An application whose base holds a record of every type, an ISBN whose check digit disagrees, a record renamed and one
/// deleted, written at fixed dates: the captures show the dates of the latest changes.
/// </summary>
public sealed class AdministrationApplication : ApplicationHost
{
    public const string Name = "Administration";

    /// <summary>The ISBN of the only edition of « Le Nid des Marsupilamis », whose deletion takes the album out of the collection.</summary>
    public const string FirstEditionIsbn = "978-2-8001-0012-8";

    protected override bool PaintedByItsSpotlight => true;

    private static readonly DateTimeOffset Start = new(2026, 11, 2, 8, 0, 0, TimeSpan.Zero);

    protected override async Task SeedAsync()
    {
        using var api = CreateApiClient();
        Clock.UtcNow = Start;
        var publisher = await PostAsync<PublisherContent, PublisherForm>(api, "/admin/publishers", new("Dupuis", null, []));
        var reperages = await PostAsync<CreatePublisherCollectionRequest, PublisherCollectionForm>(api,
            $"/admin/publishers/{publisher.Id}/collections", new("Repérages", publisher.Version));
        // The cases of the list of the publishers: a website and collections without edition, and nothing but a name.
        var dargaud = await PostAsync<PublisherContent, PublisherForm>(api, "/admin/publishers", new("Dargaud", "https://www.dargaud.com/", []));
        var dargaudVersion = (await PostAsync<CreatePublisherCollectionRequest, PublisherCollectionForm>(api,
            $"/admin/publishers/{dargaud.Id}/collections", new("Poisson Pilote", dargaud.Version))).PublisherVersion;
        await PostAsync<CreatePublisherCollectionRequest, PublisherCollectionForm>(api,
            $"/admin/publishers/{dargaud.Id}/collections", new("Long courrier", dargaudVersion));
        await PostAsync<PublisherContent, PublisherForm>(api, "/admin/publishers", new("Futuropolis", null, []));
        var series = await PostAsync<SeriesContent, SeriesForm>(api, "/admin/series", Series("Spirou et Fantasio", SeriesStatus.InProgress, false));
        // The cases of the list of the authors: a pseudonym over a name, credited on a series only; one credited with several
        // roles on an album; one credited on nothing, without nationality.
        var franquin = await PostAsync<CreateAuthorRequest, AuthorForm>(api, "/admin/authors", new("Franquin", "André", null, null, "Belge"));
        var gotlib = await PostAsync<CreateAuthorRequest, AuthorForm>(api, "/admin/authors", new("Gotlieb", "Marcel", "Gotlib", null, "Française"));
        await PostAsync<CreateAuthorRequest, AuthorForm>(api, "/admin/authors", new("Gomez", "Alain", null, null, null));
        // The cases of the list of the series: a complete one, and one without status nor album. The complete one is the series
        // of the captures of its entry form, with its publisher, collection, authors and new editions.
        await PostAsync<SeriesContent, SeriesForm>(api, "/admin/series", Series("Barracuda", SeriesStatus.Completed, true) with
        {
            TheoreticalVolumeCount = 6,
            ExcludeFromReleaseEstimates = true,
            Summary = "Pirates et esclaves sur la mer des Caraïbes, au XVIIe siècle.",
            // Dupuis, whose deletion no capture shows: that of Dargaud, accepted, would be refused.
            EditionTemplate = new SeriesEditionTemplate(publisher.Id, reperages.Id, null, EditionCondition.VeryGood, BindingType.Hardcover,
                BookOrientation.Portrait, ReadingDirection.LeftToRight, EditionFormat.Large, true),
            Contributions = [new(gotlib.Id, ContributionRole.Scenarist), new(gotlib.Id, ContributionRole.Illustrator)],
        });
        await PostAsync<SeriesContent, SeriesForm>(api, "/admin/series", Series("Bone", null, false));
        var album = await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", Album("Le Nid des Marsupilamis", series.Id, 12) with
        {
            Contributions = [new(franquin.Id, ContributionRole.Scenarist), new(franquin.Id, ContributionRole.Illustrator)],
        });
        // The cases of the list of the editions: a category and an acquisition date known, and neither (the edition below).
        var owned = await PostAsync<CreateEditionRequest, EditionForm>(api, $"/admin/albums/{album.Id}/editions", new(Edition(publisher.Id, FirstEditionIsbn) with
        {
            Category = EditionCategory.FirstEdition,
            AcquisitionDate = new DateOnly(1961, 3, 4),
        }, album.Version));
        // The cases of the list of the intents: one on an edition of an album of the collection, and one on a whole album
        // (below), outside it.
        await PostAsync<CreatePurchaseIntentRequest, PurchaseIntentsForm>(api, $"/admin/albums/{album.Id}/purchase-intents", new(
            new PurchaseIntentEditionContent(publisher.Id, null, 2018, null, null, null, null, null, null, null, true), owned.AlbumVersion));
        var wanted = await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", Album("Le Prisonnier du Bouddha", series.Id, 14));
        await PostAsync<CreatePurchaseIntentRequest, PurchaseIntentsForm>(api, $"/admin/albums/{wanted.Id}/purchase-intents", new(null, wanted.Version));
        await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", Album("Z comme Zorglub", series.Id, 15));
        await PostAsync<CreateGenreRequest, GenreForm>(api, "/admin/genres", new("Humour"));
        var deleted = await PostAsync<CreateGenreRequest, GenreForm>(api, "/admin/genres", new("Polar"));
        var universe = await PostAsync<CreateUniverseRequest, UniverseForm>(api, "/admin/universes", new("Spirouverse", null, null));
        await PostAsync<CreateUniverseRequest, UniverseForm>(api, "/admin/universes", new("Champignac", null, universe.Id));
        // The cases of the list of the saved searches: one described, of which a condition is variable, and one without
        // description (fonctionnel/recherche-avancee/recherches-enregistrees.md).
        await PostAsync<SavedSearchContent, SavedSearchForm>(api, "/admin/saved-searches", new(
            "Albums par titre", "Les albums dont le titre contient le texte demandé à chaque lancement.", EntityKind.Album,
            new SearchGroup(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, ["Marsupilami"])]), ["/conditions/0"]));
        await PostAsync<SavedSearchContent, SavedSearchForm>(api, "/admin/saved-searches", new(
            "Séries terminées", null, EntityKind.Series,
            new SearchGroup(SearchOperator.And, [new SearchCriterion("status", SearchComparison.Is, ["Completed"])]), []));
        // An edition whose ISBN has a check digit that disagrees, then the latest changes: a deletion and a modification.
        var mistyped = await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", Album(null, series.Id, 13));
        await PostAsync<CreateEditionRequest, EditionForm>(api, $"/admin/albums/{mistyped.Id}/editions", new(Edition(publisher.Id, "978-2-8001-0013-1"), mistyped.Version));
        Tick();
        var impact = await api.GetFromJsonAsync<DeletionImpact>($"/admin/genres/{deleted.Id}/deletion-impact");
        (await api.DeleteAsync($"/admin/genres/{deleted.Id}?version={deleted.Version}&fingerprint={Uri.EscapeDataString(impact!.Fingerprint)}")).EnsureSuccessStatusCode();
        Tick();
        var current = await api.GetFromJsonAsync<AlbumForm>($"/admin/albums/{album.Id}");
        (await api.PutAsJsonAsync($"/admin/albums/{album.Id}", new UpdateAlbumRequest(
            current!.Content with { Rating = AlbumRating.VeryGood }, current.Version))).EnsureSuccessStatusCode();
    }

    // Each write a quarter of an hour after the one before: the latest changes in a known order and at known dates.
    private async Task<TResponse> PostAsync<TRequest, TResponse>(HttpClient api, string path, TRequest request)
    {
        Tick();
        var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TResponse>())!;
    }

    private void Tick() => Clock.UtcNow += TimeSpan.FromMinutes(15);

    private static SeriesContent Series(string title, SeriesStatus? status, bool isComplete) =>
        new(title, null, status, null, isComplete, false, false, null, null, new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null),
            [], [], []);

    private static AlbumContent Album(string? title, Guid series, int volume) =>
        new(title, null, series, AlbumType.Regular, false, volume, null, null, null, null, null, null, null, [], [], []);

    private static EditionContent Edition(Guid publisher, string isbn) =>
        new(publisher, null, 1960, isbn, null, null, null, null, null, null, false, true, null,
            AcquisitionMode.Purchase, false, null, null, null, false, null, null, null, null);
}

[CollectionDefinition(AdministrationApplication.Name)]
public sealed class AdministrationCollection : ICollectionFixture<AdministrationApplication>;
