extern alias frontend;

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using SkiaSharp;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The home page (fonctionnel/page-accueil.md), on applications of their own: its rendering depends on the whole
/// collection, which the other tests change with their own data. Its captures are in
/// <see cref="Captures.EmptyCollectionHomeCaptureTests"/> and <see cref="Captures.DashboardHomeCaptureTests"/>.
/// </summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionHomeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    // The title of an empty collection, in the words of each theme (visuel/dashboard/collection-vide.md).
    private static readonly Dictionary<string, string> Titles = new()
    {
        ["planche"] = "Page blanche : le premier album reste à encrer !",
        ["gazette"] = "Exclusif : le premier album fera bientôt la une !",
        ["couverture"] = "Tout commence par un premier album.",
        ["magazine"] = "Premier album au prochain numéro !",
        ["festival"] = "Prochain arrêt : premier album !",
        ["fanzine"] = "Encre fraîche, pages blanches !",
        ["librairie"] = "Rupture de stock : premier arrivage bientôt !",
    };

    [Theory, InEachTheme]
    public async Task Visitor_IsWelcomed_AndBrowsesTheDocumentaryBase(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        // The title of the page, for screen readers, then that of the theme, a level under it (visuel/dashboard/contenu-commun.md).
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = Titles[theme] })).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("header form[role='search']")).ToHaveCountAsync(0);

        // Its name without its arrow, in every theme: a decoration that a theme may leave out (--home-browse-arrow-display),
        // hidden from assistive technologies; the exact name, the menu of the header having its own link « Albums ».
        await page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Link, new() { Name = "Albums", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.OfPath(AppPaths.Albums));
    }

    // The link to the administration of the foot stays with an empty collection (visuel/dashboard/collection-vide.md).
    [Theory, InEachTheme]
    public async Task Foot_LeadsToTheAdministration(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        await Assertions.Expect(page.Locator("footer").GetByRole(AriaRole.Link, new() { Name = "Administration" }))
            .ToHaveAttributeAsync("href", AppPaths.AdminHome);
    }

    [Theory, InEachTheme]
    public async Task Visitor_IsLedToTheAdministration(string theme)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = 1440, Height = 900 });
        await page.GotoAsync(AppPaths.Home);

        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir l'administration →" }).ClickAsync();

        // The administration asks for the login first: the address is polled rather than a load event awaited, which an
        // enhanced navigation of Blazor, patching the page instead of loading it, need not fire; on failure, it tells the
        // address reached.
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.OfPath(AppPaths.AdminLogin));
    }
}

[Collection(CollectionApplication.Name)]
public sealed partial class DashboardHomeTests(CollectionApplication application) : BrowserTest<CollectionApplication>(application)
{
    [Theory, InEachTheme]
    public async Task Visitor_SeesTheDashboard_AndGoesToTheAlbumInTheSpotlight(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");
        // The first greeting, the draws of the tests always picking the first choice.
        await Assertions.Expect(Greeting(page)).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("header form[role='search']")).ToHaveCountAsync(1);
        // Read from the accessibility tree, not from the markup: a theme that leaves a counter to its masthead, a decoration
        // hidden from assistive technologies (« Le sommaire de magazine »), still has to give it to a screen reader.
        await Assertions.Expect(page.Locator(".dashboard-counters")).ToMatchAriaSnapshotAsync("""
            - list:
              - listitem:
                - strong: "2"
                - text: albums
              - listitem:
                - strong: "1"
                - text: série
              - listitem:
                - strong: "2"
                - text: éditions
            """);

        var spotlight = page.Locator("section.block", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = SpotlightTitle(theme) }) });
        // Its publisher leads to its site, as in the latest entries (fonctionnel/presentation/libelle-d-une-edition.md); the
        // album, to its record.
        await Assertions.Expect(spotlight.GetByRole(AriaRole.Link, new() { NameRegex = PublisherLeavingTheApplication() }))
            .ToHaveAttributeAsync("href", "https://www.casterman.com");
        await spotlight.GetByRole(AriaRole.Link, new() { Name = "Le Port des brumes (Nestor Burma - T. 3)" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"{Regex.Escape(AppPaths.AlbumsSection)}/[0-9a-f-]+$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Le Port des brumes");
    }

    private static ILocator Greeting(IPage page) =>
        page.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Entrez donc, il y a de quoi lire !" });

    // From the narrowest screen where the menu and the search share a line, the header stays on it, and the placeholder of its
    // search is read whole, in every theme (visuel/charte-graphique/apparence-propre-a-chaque-alternative.md, #822).
    [Theory]
    [InEachTheme(768)]
    [InEachTheme(1024)]
    [InEachTheme(1440)]
    public async Task HeaderSearch_OnAWideScreen_ShowsItsWholePlaceholder_BesideTheMenu(string theme, int width)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        var search = page.Locator("header form[role='search']");

        await PlaceholderFit.AssertWholeAsync(search.GetByRole(AriaRole.Searchbox), theme);
        var menu = (await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" }).BoundingBoxAsync())!;
        var field = (await search.BoundingBoxAsync())!;
        Assert.True(field.Y < menu.Y + menu.Height && menu.Y < field.Y + field.Height, $"{theme}: the search is not on the line of the menu.");
    }

    // As in the mockup of « La vitrine de librairie », the cover of a latest arrival rises when its entry is hovered, its link
    // turning to terracotta, and sets down again.
    [Fact]
    public async Task Bookshop_LatestArrivalHovered_RaisesItsCover()
    {
        var page = await NewPageAsync("librairie", new BrowserNewContextOptions { ReducedMotion = ReducedMotion.NoPreference });
        await page.GotoAsync(AppPaths.Home);
        var entry = page.Locator(".dashboard-latest li").First;
        var link = entry.GetByRole(AriaRole.Link).First;
        var cover = entry.Locator(".cover");

        await link.HoverAsync();

        await Assertions.Expect(cover).ToHaveCSSAsync("transform", "matrix(1, 0, 0, 1, 0, -6)");
        await Assertions.Expect(link).ToHaveCSSAsync("color", "rgb(163, 71, 47)");

        await page.Mouse.MoveAsync(0, 0);

        await Assertions.Expect(cover).ToHaveCSSAsync("transform", "none");
    }

    // The reader who asks for fewer animations keeps the covers on their shelf.
    [Fact]
    public async Task Bookshop_LatestArrivalHovered_WithFewerAnimations_KeepsItsCoverDown()
    {
        var page = await NewPageAsync("librairie");
        await page.GotoAsync(AppPaths.Home);
        var entry = page.Locator(".dashboard-latest li").First;

        await entry.GetByRole(AriaRole.Link).First.HoverAsync();

        await Assertions.Expect(entry.Locator(".cover")).ToHaveCSSAsync("transform", "none");
    }

    // The title of the spotlight, in the words of the theme (visuel/dashboard/), or in the common ones.
    private static string SpotlightTitle(string theme) => theme switch
    {
        "librairie" => "Le coup de cœur du jour",
        "couverture" => "À la une aujourd'hui",
        "festival" => "À l'affiche aujourd'hui !",
        "fanzine" => "À la une !",
        _ => "À la une aujourd'hui !",
    };

    // The accessible name of a publisher leading to its site: its name, then the announcement of a site out of the application.
    [GeneratedRegex("^Casterman.*site externe$")]
    private static partial Regex PublisherLeavingTheApplication();

    // The day of the spotlight and the dates of the entries are those of the browser (fonctionnel/page-accueil.md): the
    // welcome screen gives its time zone before the dashboard of a first visit.
    [Theory, InEachTheme]
    public async Task FirstVisit_GetsTheDashboard_InTheTimeZoneOfTheBrowser(string theme)
    {
        var context = await NewContextAsync(theme, new BrowserNewContextOptions
        {
            TimezoneId = "Pacific/Kiritimati",
        });
        var page = await context.NewPageAsync();

        await page.GotoAsync(AppPaths.Home);

        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-time-zone", "Pacific/Kiritimati");
        await Assertions.Expect(Greeting(page)).ToBeVisibleAsync();
    }

    // At the time of the application of the tests, the date of the browser is already the next day while it is still the day
    // before in universal time (ApplicationHost.Origin). The edition in the spotlight is drawn, and recorded, for the date of
    // the browser only (#340): had a day been drawn in universal time, the only edition with a cover would have been recent
    // the next day, and the dashboard of the date of the browser would have presented the other one.
    [Theory, InEachTheme]
    public async Task Spotlight_IsDrawnForTheDateOfTheBrowserOnly_WhenItIsNotTheDateInUniversalTime(string theme)
    {
        var universalDay = DateOnly.FromDateTime(Application.Clock.GetUtcNow().UtcDateTime);
        Assert.NotEqual(universalDay, Application.TodayIn(ApplicationHost.BrowserTimeZoneId));
        var page = await NewPageAsync(theme);

        await page.GotoAsync(AppPaths.Home);

        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-time-zone", ApplicationHost.BrowserTimeZoneId);
        var spotlight = page.Locator("section.block", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = SpotlightTitle(theme) }) });
        await Assertions.Expect(spotlight.GetByRole(AriaRole.Link, new() { Name = "Le Port des brumes (Nestor Burma - T. 3)" })).ToBeVisibleAsync();
        Assert.DoesNotContain(universalDay, await Application.SpotlightDaysAsync());
    }

    // A browser without scripts never gives its time zone: the welcome screen sends it to the dashboard, whose spotlight says
    // what it does without the date, and what would show the edition (visuel/dashboard/contenu-commun.md, À la une); nothing
    // is drawn for a day the visitor does not live (choix-implementation/socle/transverse/internationalisation.md).
    [Theory, InEachTheme]
    public async Task VisitorWithoutScripts_GetsTheDashboard_WithoutAnyEditionInTheSpotlight(string theme)
    {
        var spotlightDays = await Application.SpotlightDaysAsync();
        var context = await NewContextAsync(theme, new BrowserNewContextOptions { JavaScriptEnabled = false });
        var page = await context.NewPageAsync();

        await page.GotoAsync(AppPaths.Home);

        await Assertions.Expect(Greeting(page)).ToBeVisibleAsync();
        var spotlight = page.Locator("section.block", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = SpotlightTitle(theme) }) });
        await Assertions.Expect(spotlight).ToContainTextAsync(
            "Pas d'édition à la une sans la date de votre navigateur : elle apparaît dès qu'il accepte les cookies et les scripts de BDthèque.");
        await Assertions.Expect(spotlight.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        Assert.Equal(spotlightDays.Order(), (await Application.SpotlightDaysAsync()).Order());
    }

    [Theory, InEachTheme]
    public async Task Foot_LeadsToTheAdministration(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        await page.Locator("footer").GetByRole(AriaRole.Link, new() { Name = "Administration" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"^[a-z]+://[^/]+{Regex.Escape(AppPaths.AdminLogin)}\?"));
    }

    // The link belongs to the home page: the other pages of the consultation keep their foot as it is.
    [Theory, InEachTheme]
    public async Task OtherPagesOfTheConsultation_HaveNoLinkToTheAdministrationInTheirFoot(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AudienceInformation);

        await Assertions.Expect(page.Locator("footer").GetByRole(AriaRole.Link, new() { Name = "Administration" })).ToHaveCountAsync(0);
    }

    [Theory, InEachTheme]
    public async Task LatestEntries_FromTheMostRecentAcquisition(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        var latest = page.Locator("section.block", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Tout juste arrivés !" }) });
        await Assertions.Expect(latest.Locator("li")).ToHaveCountAsync(2);
        await Assertions.Expect(latest.Locator("li").First).ToContainTextAsync("Le Port des brumes");
        await Assertions.Expect(latest.Locator("li").First).ToContainTextAsync("12/10/2026");
    }

    [Theory, InEachTheme]
    public async Task LatestEntries_ThePublisherLeadsToItsWebsite_BesideTheApplication(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Home);

        // Its site out of the application, opened in a new tab, the dashboard staying as it was
        // (choix-implementation/socle/frontend/listes-de-l-administration.md, site extérieur).
        var latest = page.Locator("section.block", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Tout juste arrivés !" }) });
        var publisher = latest.Locator("li").First.GetByRole(AriaRole.Link, new() { NameRegex = CastermanLeavingTheApplication() });
        await Assertions.Expect(publisher).ToHaveAttributeAsync("href", "https://www.casterman.com");
        await Assertions.Expect(publisher).ToHaveAttributeAsync("target", "_blank");
        await Assertions.Expect(publisher).ToHaveAttributeAsync("rel", "noopener noreferrer");
    }

    // Its accessible name, which Chromium composes with a space before the mention hidden but to screen readers.
    [GeneratedRegex(@"^Casterman\s*, site externe$")]
    private static partial Regex CastermanLeavingTheApplication();
}

/// <summary>An application without any data: the welcome screen of an empty collection.</summary>
public sealed class EmptyCollectionApplication : ApplicationHost
{
    public const string Name = "Empty collection";

    protected override bool PaintedByItsSpotlight => true;
}

[CollectionDefinition(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionCollection : ICollectionFixture<EmptyCollectionApplication>;

/// <summary>
/// An application whose collection holds two owned editions, one of an album of a series with its summary, and an album
/// catalogued without any owned edition, which the dashboard does not count.
/// </summary>
public sealed class CollectionApplication : ApplicationHost
{
    public const string Name = "Collection";

    protected override bool PaintedByItsSpotlight => true;

    protected override async Task SeedAsync()
    {
        using var api = CreateApiClient();
        var publisher = await PostAsync<PublisherContent, PublisherForm>(api, "/admin/publishers", new("Casterman", "https://www.casterman.com", []));
        var series = await PostAsync<SeriesContent, SeriesForm>(api, "/admin/series", new SeriesContent(
            "Nestor Burma", null, null, null, false, false, false, null, null,
            new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null), [], [], []));

        // The only edition with a cover: the draw of the spotlight keeps only those (fonctionnel/page-accueil.md), so the
        // spotlight is the same at each capture.
        var spotlight = await OwnedAsync(api, publisher.Id, new("Le Port des brumes", null, series.Id, AlbumType.Regular, false, 3, null,
            null, 1990, null, "Un hiver brumeux sur le port.", null, null, [], [], []), new DateOnly(2026, 10, 12));
        await AddCoverAsync(api, spotlight);
        await OwnedAsync(api, publisher.Id, new("Brouillard au pont de Tolbiac", null, series.Id, AlbumType.Regular, false, 1, null, null,
            1982, null, null, null, null, [], [], []), new DateOnly(2026, 9, 3));
        await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", new("Album catalogué", null, null, AlbumType.Regular, false, null,
            null, null, 2001, null, null, null, null, [], [], []));
    }

    private static async Task<EditionForm> OwnedAsync(HttpClient api, Guid publisher, AlbumContent album, DateOnly acquired)
    {
        var created = await PostAsync<AlbumContent, AlbumForm>(api, "/admin/albums", album);
        return await PostAsync<CreateEditionRequest, EditionForm>(api, $"/admin/albums/{created.Id}/editions", new(
            new(publisher, null, album.FirstPublicationYear, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Purchase, false, acquired, null, null, false, null, null, null, null),
            created.Version));
    }

    private static async Task AddCoverAsync(HttpClient api, EditionForm edition)
    {
        using var bitmap = new SKBitmap(300, 400);
        bitmap.Erase(SKColors.SteelBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);

        var file = new ByteArrayContent(png.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent
        {
            { file, UploadVisualFields.File, "cover.png" },
            { new StringContent(nameof(VisualType.Cover)), UploadVisualFields.Type },
            { new StringContent(edition.AlbumVersion.ToString(CultureInfo.InvariantCulture)), UploadVisualFields.AlbumVersion },
        };
        using var response = await api.PostAsync($"/admin/albums/{edition.AlbumId}/editions/{edition.Id}/visuals", form);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<TResponse> PostAsync<TRequest, TResponse>(HttpClient api, string path, TRequest request)
    {
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TResponse>())!;
    }
}

[CollectionDefinition(CollectionApplication.Name)]
public sealed class CollectionCollection : ICollectionFixture<CollectionApplication>;
