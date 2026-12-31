using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Frontend.Api;
using Bdtheque.Frontend.Components.Layout;
using Bdtheque.Frontend.Components.Pages;
using Bdtheque.Frontend.Formatting;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Theming;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The home page of the consultation (fonctionnel/page-accueil.md): the dashboard, or the welcome screen of an empty
/// collection (visuel/dashboard/collection-vide.md), told apart by role, link and text, never by appearance.
/// </summary>
public sealed class HomeTests : BunitContext, IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 23, 30, 0, TimeSpan.Zero);

    private static readonly string[] Greetings =
    [
        "Entrez donc, il y a de quoi lire\u202F!",
        "Installez-vous, la collection vous attend\u202F!",
        "Alors, on bouquine\u202F?",
        "Encore de la place sur les étagères\u202F? Pas sûr…",
        "Attention, ça déborde des étagères\u202F!",
    ];

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeCatalogApi _catalog;

    public HomeTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _catalog = new FakeCatalogApi(_audience);
        Services.AddLocalization();
        _audience.AddServices(Services, new TestRequest(), new ApiClient(new HttpClient(_catalog) { BaseAddress = new Uri("http://api") }));
        Services.AddSingleton<TimeProvider>(new FixedClock(Now));
        // Paris, an hour ahead: the date of the browser is already the next day.
        Services.AddScoped(_ => new BrowserTimeZone { Name = "Europe/Paris" });
        Services.AddScoped<DisplayFormatter>();
        Services.AddSingleton<IsbnFormatter>().AddSingleton<RecordLabels>().AddSingleton<Citation>();
        Services.AddSingleton(new Random(7));
        Services.AddTransient<IThemeSelector>(_ => new FixedTheme(_theme));
    }

    // The theme of the request, that a test may choose before rendering the page.
    private Theme _theme = ThemeCatalog.Planche;

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    // The page is named « Accueil », for assistive technologies only: a greeting drawn at random does not name it
    // (visuel/dashboard/contenu-commun.md, titre de la page, #822).
    private static void AssertTitled(IRenderedComponent<Home> page)
    {
        var title = Assert.Single(page.FindAll("h1"));
        Assert.Equal("Accueil", title.TextContent.Trim());
        Assert.Contains("visually-hidden", title.ClassList);
    }

    // The greeting, or the title of an empty collection: the first heading under that of the page, of level 2.
    private static string Greeting(IRenderedComponent<Home> page) =>
        page.Find("[data-area='greeting'] h2, [data-area='main'] h2").TextContent.Trim();

    [Fact]
    public void EmptyCollection_WelcomesInsteadOfTheDashboard_WithoutSearchNorCounter()
    {
        _catalog.Dashboard = new Dashboard(null);

        var page = Render<Home>();

        AssertTitled(page);
        Assert.Equal("Page blanche\u00A0: le premier album reste à encrer\u202F!", Greeting(page));
        Assert.Single(page.FindComponents<NoHeaderSearch>());
        Assert.Empty(page.FindAll("[data-counter]"));
        Assert.Contains("Le tableau de bord s'affichera dès la première édition entrée", page.Markup);
    }

    // Each theme greets an empty collection in its own words (visuel/dashboard/collection-vide.md), under the hidden title
    // of the page, the only heading of level 1, whatever the decorations that paint them elsewhere (the window of a bookshop).
    [Theory]
    [InlineData("planche", "Page blanche\u00A0: le premier album reste à encrer\u202F!")]
    [InlineData("gazette", "«\u00A0Exclusif\u00A0: le premier album fera bientôt la une\u202F!\u00A0»")]
    [InlineData("couverture", "Tout commence par un premier album.")]
    [InlineData("magazine", "Premier album au prochain numéro\u202F!")]
    [InlineData("festival", "Prochain arrêt\u00A0: premier album\u202F!")]
    [InlineData("fanzine", "Encre fraîche, pages blanches\u202F!")]
    [InlineData("librairie", "Rupture de stock\u00A0: premier arrivage bientôt\u202F!")]
    [InlineData("vignettes", "La première vignette reste à coller\u202F!")]
    public void EmptyCollection_IsTitledInTheWordsOfTheTheme(string theme, string title)
    {
        _theme = ThemeCatalog.Offered.Single(offered => offered.Key == theme);
        _catalog.Dashboard = new Dashboard(null);

        var page = Render<Home>();

        AssertTitled(page);
        Assert.Equal(title, Greeting(page));
    }

    // A theme offered later has its own words too: none falls back on the name of a missing resource.
    [Fact]
    public void EveryOfferedTheme_TitlesAnEmptyCollectionInItsOwnWords()
    {
        _catalog.Dashboard = new Dashboard(null);

        var titles = ThemeCatalog.Offered.Select(theme =>
        {
            _theme = theme;
            return Greeting(Render<Home>());
        }).ToList();

        Assert.DoesNotContain(titles, title => title.StartsWith("Title.", StringComparison.Ordinal));
        Assert.Equal(titles.Count, titles.Distinct().Count());
    }

    [Fact]
    public void EmptyCollection_LeadsToTheDocumentaryBase_AndToTheAdministration()
    {
        _catalog.Dashboard = new Dashboard(null);

        var page = Render<Home>();

        Assert.Equal(["Albums", "Séries", "Auteurs", "Recherche avancée"], LinksOf(page, "On jette un œil quand même\u202F?").Select(l => l.Text));
        Assert.Equal(
            [AppPaths.Albums, AppPaths.Series, AppPaths.Authors, AppPaths.AdvancedSearch],
            LinksOf(page, "On jette un œil quand même\u202F?").Select(link => link.Href));
        Assert.Equal([("Ouvrir l'administration", AppPaths.AdminHome)], LinksOf(page, "C'est votre collection\u202F?").Select(l => (l.Text, l.Href)));
    }

    // The sheet of an album still empty (visuel/dashboard/l-album-de-vignettes.md, Collection vide): eight numbered places and a
    // pack still sealed, which say nothing the texts do not say.
    [Fact]
    public void EmptyCollection_NumbersThePlacesOfTheSheet_HiddenFromAssistiveTechnologies()
    {
        _catalog.Dashboard = new Dashboard(null);

        var sheet = Render<Home>().Find(".empty-collection-sheet");

        Assert.Equal("true", sheet.GetAttribute("aria-hidden"));
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8"], sheet.QuerySelectorAll(".sheet-slot").Select(slot => slot.TextContent));
    }

    // The books to come of the bare shelf (visuel/dashboard/la-gazette.md, Collection vide): no pattern repeats along it, and
    // two books side by side never look alike.
    [Fact]
    public void EmptyCollection_DrawsTheHeightsOfTheBooksToCome_AtEachDisplay()
    {
        _catalog.Dashboard = new Dashboard(null);

        var displays = Enumerable.Range(0, 20).Select(_ => BooksToCome(Render<Home>())).ToList();

        Assert.All(displays, books =>
        {
            Assert.Equal(28, books.Count);
            Assert.All(books, book => Assert.Equal(64, book.Top + book.Height));
            Assert.All(books, book => Assert.InRange(book.Height, 40, 63));
            Assert.All(books.Zip(books.Skip(1)), pair => Assert.True(Math.Abs(pair.First.Height - pair.Second.Height) >= 4));
        });
        Assert.Equal(displays.Count, displays.Select(books => string.Join(' ', books)).Distinct().Count());
    }

    // The leaning book shows its lower edge, which the board does not hide (visuel/dashboard/la-planche-encree.md).
    [Fact]
    public void EmptyCollection_OutlinesTheLeaningBookOnItsFourSides()
    {
        _catalog.Dashboard = new Dashboard(null);

        Assert.EndsWith("Z", Render<Home>().Find(".shelf-book").GetAttribute("d"), StringComparison.Ordinal);
    }

    private static List<(int Top, int Height)> BooksToCome(IRenderedComponent<Home> page) =>
        [.. page.FindAll(".bare-shelf-slot").Select(book => (
            int.Parse(book.GetAttribute("y")!, CultureInfo.InvariantCulture),
            int.Parse(book.GetAttribute("height")!, CultureInfo.InvariantCulture)))];

    [Fact]
    public void Dashboard_GreetsWithOneOfItsPhrases_AndCountsTheCollection()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        AssertTitled(page);
        Assert.Contains(Greeting(page), Greetings);
        Assert.Equal(["1 234 albums", "56 séries", "1 300 éditions"],
            page.FindAll("[data-counter]").Select(c => c.TextContent.Trim().Replace(' ', ' ').Replace(' ', ' ')));
        Assert.Empty(page.FindComponents<NoHeaderSearch>());
    }

    // The greeting is the headline of a newspaper, between quotation marks (visuel/dashboard/la-gazette.md); any other theme
    // shows it as it is.
    [Fact]
    public void Dashboard_GreetsBetweenQuotationMarks_InTheGazetteOnly()
    {
        _catalog.Dashboard = Collection();

        foreach (var theme in ThemeCatalog.Offered)
        {
            _theme = theme;
            var greeting = Greeting(Render<Home>());

            Assert.Contains(greeting, theme == ThemeCatalog.Gazette ? Greetings.Select(phrase => $"«\u00A0{phrase}\u00A0»") : Greetings);
        }
    }

    [Fact]
    public void Dashboard_AsksForTheDayOfTheBrowser_AndTheLatestEntriesItPresents()
    {
        _catalog.Dashboard = Collection();

        Render<Home>();

        Assert.Contains("/catalog/dashboard?day=2026-11-06&latestCount=6", _catalog.Requested);
    }

    // A request that does not bring the time zone of the browser (cookie refused, no script): no day is guessed, so nothing
    // is drawn for a day the visitor does not live (choix-implementation/socle/transverse/internationalisation.md).
    [Fact]
    public void Dashboard_WithoutTheTimeZoneOfTheBrowser_AsksForNoDay()
    {
        Services.AddScoped(_ => new BrowserTimeZone());
        _catalog.Dashboard = Collection() with { Content = Collection().Content! with { Spotlight = null } };

        Render<Home>();

        Assert.Contains("/catalog/dashboard?latestCount=6", _catalog.Requested);
    }

    // The block stays, without any edition (fonctionnel/page-accueil.md, Bloc sans donnée), for a browser that does not give
    // its time zone. Since the welcome screen gives it before the first page, such a browser never will: the text says what
    // the block does without it, and what would make the edition appear, never that it is coming
    // (visuel/dashboard/contenu-commun.md, À la une).
    [Fact]
    public void Spotlight_WithoutTheDayOfTheBrowser_PresentsNoEdition_AndSaysWhatWouldShowIt()
    {
        Services.AddScoped(_ => new BrowserTimeZone());
        _catalog.Dashboard = Collection() with { Content = Collection().Content! with { Spotlight = null } };

        var page = Render<Home>();

        var spotlight = BlockOf(page, "À la une aujourd'hui\u202F!");
        Assert.Null(spotlight.QuerySelector("a"));
        Assert.Null(spotlight.QuerySelector("img"));
        Assert.Equal(
            "Pas d'édition à la une sans la date de votre navigateur\u00A0: elle apparaît dès qu'il accepte les cookies et les scripts de BDthèque.",
            spotlight.QuerySelector("p.dashboard-muted")!.TextContent);
        Assert.Equal(3, page.FindAll("[data-counter]").Count);
    }

    // The edition in the spotlight is the favourite of the bookseller in a bookshop, on the bill of a festival: the concept of
    // each theme gives its title (visuel/dashboard/), in the common words for the others.
    [Theory]
    [InlineData("planche", "À la une aujourd'hui\u202F!")]
    [InlineData("magazine", "À la une aujourd'hui\u202F!")]
    [InlineData("couverture", "À la une aujourd'hui")]
    [InlineData("festival", "À l'affiche aujourd'hui\u202F!")]
    [InlineData("fanzine", "À la une\u202F!")]
    [InlineData("librairie", "Le coup de cœur du jour")]
    [InlineData("vignettes", "À la une aujourd'hui\u202F!")]
    public void Spotlight_IsTitledInTheWordsOfTheTheme(string theme, string title)
    {
        _theme = ThemeCatalog.Offered.Single(offered => offered.Key == theme);
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.Equal(AppPaths.Album(AlbumId), BlockOf(page, title).QuerySelector("a")!.GetAttribute("href"));
    }

    // Each heading of the contents of a magazine leads to its list (visuel/dashboard/le-sommaire-de-magazine.md).
    [Theory]
    [InlineData("magazine", AppPaths.Albums)]
    [InlineData("planche", null)]
    public void LatestTitle_LeadsToTheAlbums_InTheMagazineOnly(string theme, string? href)
    {
        _theme = ThemeCatalog.Offered.Single(offered => offered.Key == theme);
        _catalog.Dashboard = Collection();

        var title = BlockOf(Render<Home>(), "Tout juste arrivés\u202F!").QuerySelector(".block-title")!;

        Assert.Equal(href, title.QuerySelector("a")?.GetAttribute("href"));
    }

    [Fact]
    public void Spotlight_PresentsTheEdition_ItsAlbumLeadingToItsRecord()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        var spotlight = BlockOf(page, "À la une aujourd'hui\u202F!");
        Assert.Equal(AppPaths.Album(AlbumId), spotlight.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Le Lotus bleu (Tintin - T. 5)", spotlight.QuerySelector("a")!.TextContent.Trim());
        Assert.Contains("Casterman, site externe [1946]", spotlight.TextContent);
        Assert.Contains("Tintin en Chine.", spotlight.TextContent);
    }

    [Fact]
    public void Spotlight_ThePublisherOfTheLabelOfTheEdition_LeadsToItsWebsite_WhenKnown_AndIsNoLinkOtherwise()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        // The label of the edition is no link itself: its publisher leads to its site, as in the latest entries
        // (fonctionnel/presentation/libelle-d-une-edition.md, visuel/dashboard/contenu-commun.md).
        var casterman = BlockOf(page, "À la une aujourd'hui\u202F!").QuerySelector("a.publisher")!;
        Assert.Equal(("Casterman, site externe", "https://www.casterman.com", "_blank"),
            (casterman.TextContent, casterman.GetAttribute("href"), casterman.GetAttribute("target")));

        _catalog.Dashboard = Collection() with { Content = Collection().Content! with { Spotlight = Collection().Content!.Spotlight! with { PublisherWebsite = null } } };

        var unknown = BlockOf(Render<Home>(), "À la une aujourd'hui\u202F!");
        Assert.Null(unknown.QuerySelector("a.publisher"));
        Assert.Equal("Casterman", unknown.QuerySelector("span.publisher")!.TextContent);
    }

    // A line never breaks between « T. » and the number of a volume (visuel/listes/principes-communs.md, tome insécable).
    [Fact]
    public void Labels_KeepTheNumberOfAVolumeWithItsMention()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.Equal(["T. 5", "T. 5", "T. 1"], page.FindAll(".dashboard .label-volume").Select(volume => volume.TextContent));
    }

    [Fact]
    public void Labels_FollowTheFormatOfTheSettings()
    {
        _catalog.Settings = new ApplicationSettings(AlbumLabelFormat.VolumeTitleSeries, Contracts.Enums.DisplayCulture.FrenchFrance);
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.Equal("T. 5 - Le Lotus bleu (Tintin)", BlockOf(page, "À la une aujourd'hui\u202F!").QuerySelector("a")!.TextContent.Trim());
    }

    [Fact]
    public void LatestEntries_FromTheMostRecent_DatedByTheirAcquisition_OrTheirEntryInTheBrowserTimeZone()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        var entries = BlockOf(page, "Tout juste arrivés\u202F!").QuerySelectorAll("li");
        Assert.Equal(2, entries.Length);
        Assert.Contains("Le Lotus bleu (Tintin - T. 5)", entries[0].TextContent);
        Assert.Contains("01/11/2026", entries[0].TextContent);
        Assert.Contains("Astérix", entries[1].TextContent);
        // Entered at 23:30 universal time, the 4th: already the 5th in Paris.
        Assert.Contains("05/10/2026", entries[1].TextContent);
        Assert.Equal(AppPaths.Albums, BlockOf(page, "Tout juste arrivés\u202F!").QuerySelectorAll("a")[^1].GetAttribute("href"));
    }

    // The places of the album are numbered in the order of the arrivals (visuel/dashboard/l-album-de-vignettes.md, page 3): the
    // latest edition has the number of editions of the collection. Printed on the place, then written under the cover, it is
    // read once.
    [Fact]
    public void LatestEntries_HaveTheNumberOfTheirPlace_FromTheNumberOfEditions()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.Equal([("1300", "true"), ("1299", "true")],
            page.FindAll(".dashboard-latest .dashboard-slot").Select(slot => (slot.TextContent, slot.GetAttribute("aria-hidden")!)));
        Assert.Equal(["N°\u00A01300", "N°\u00A01299"], page.FindAll(".dashboard-latest .dashboard-slot-number").Select(number => number.TextContent));
    }

    // The mention above the title of each block: the pages of the album of stickers, the stations of the festival otherwise,
    // which no other theme shows on its home page.
    [Theory]
    [InlineData("vignettes", new[] { "Page 1 · Bienvenue", "Page 2 · La vignette du jour", "Page 3 · Les nouvelles vignettes", "Page 4 · La cote", "Page 5 · La planche" })]
    [InlineData("festival", new[] { "Navette du festival · Terminus Entrée", "Station Grande scène", "Station Scène des nouveautés", "Station Billetterie", "Terminus Expositions" })]
    public void Dashboard_NamesItsBlocksInTheWordsOfTheTheme(string theme, string[] kickers)
    {
        _theme = ThemeCatalog.Offered.Single(offered => offered.Key == theme);
        _catalog.Dashboard = Collection();

        Assert.Equal(kickers, Render<Home>().FindAll(".block-kicker").Select(kicker => kicker.TextContent));
    }

    [Theory]
    [InlineData("vignettes", new[] { "Page 1 · Bienvenue", "Page 2 · La base documentaire", "Page 3 · L'administration" })]
    [InlineData("festival", new[] { "Navette du festival · Terminus Entrée", "Correspondance Centre de documentation", "Terminus Espace exposants" })]
    public void EmptyCollection_NamesItsBlocksInTheWordsOfTheTheme(string theme, string[] kickers)
    {
        _theme = ThemeCatalog.Offered.Single(offered => offered.Key == theme);
        _catalog.Dashboard = new Dashboard(null);

        Assert.Equal(kickers, Render<Home>().FindAll(".block-kicker").Select(kicker => kicker.TextContent));
    }

    [Fact]
    public void LatestEntries_ThePublisherLeadsToItsWebsite_WhenKnown_AndIsNoLinkOtherwise()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        // A publisher whose website is known leads to it, and is otherwise no link (visuel/dashboard/contenu-commun.md), as on
        // the records of the consultation: the same presentation of a publisher.
        var entries = BlockOf(page, "Tout juste arrivés\u202F!").QuerySelectorAll("li");
        var casterman = entries[0].QuerySelector("a.publisher")!;
        Assert.Equal(("Casterman, site externe", "https://www.casterman.com", "_blank"),
            (casterman.TextContent, casterman.GetAttribute("href"), casterman.GetAttribute("target")));
        Assert.Null(entries[1].QuerySelector("a.publisher"));
        Assert.Equal("Dargaud", entries[1].QuerySelector("span.publisher")!.TextContent);
    }

    // fonctionnel/regles-metier/visuel-par-defaut.md.
    [Fact]
    public void GenericVisual_OfAnEditionALItalienne_HasTheShapeOfAHorizontalCover()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.NotNull(page.Find(".dashboard-spotlight svg.cover-landscape"));
        Assert.Equal([false, true], page.FindAll(".dashboard-latest svg.cover").Select(cover => cover.ClassList.Contains("cover-landscape")));
    }

    [Fact]
    public void BlocksNotComputableYet_AreShownWithoutAnyFigure()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        var value = BlockOf(page, "Ça vaut combien, tout ça\u202F?");
        Assert.DoesNotMatch(@"\d", value.TextContent);
        Assert.DoesNotContain("€", value.TextContent);
    }

    [Fact]
    public void ApiOutOfReach_PresentsATechnicalError()
    {
        _catalog.DashboardStatus = HttpStatusCode.ServiceUnavailable;

        var page = Render<Home>();

        Assert.Equal("technical", page.Find("[role='alert']").GetAttribute("data-error-category"));
    }

    [Fact]
    // Every visitor goes through it, its use tells nothing (fonctionnel/mesure-audience.md, Fonctions suivies).
    public void Display_IsNotRecorded()
    {
        _catalog.Dashboard = Collection();

        var page = Render<Home>();

        Assert.Empty(page.FindComponents<Bdtheque.Frontend.Components.Audience.AudienceScreen>());
    }

    private static readonly Guid AlbumId = Guid.CreateVersion7();

    private static Dashboard Collection()
    {
        var lotus = new AlbumSummary(AlbumId, "Le Lotus bleu", Guid.NewGuid(), "Tintin", AlbumType.Regular, false, 5, null, null, true);
        var casterman = new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "Casterman", null, null, 1946, null);
        var asterix = new AlbumSummary(Guid.NewGuid(), "Astérix le Gaulois", Guid.NewGuid(), "Astérix", AlbumType.Regular, false, 1, null, null, true);
        var dargaud = new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "Dargaud", null, null, 1961, null);
        return new Dashboard(new DashboardContent(
            new DashboardCounters(1234, 56, 1300),
            new SpotlightEdition(lotus, casterman, "https://www.casterman.com", TestCovers.LandscapeGeneric, "Tintin en Chine."),
            [
                new LatestEntry(lotus, casterman, "https://www.casterman.com", TestCovers.Generic, new DateOnly(2026, 11, 1), new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero)),
                new LatestEntry(asterix, dargaud, null, TestCovers.LandscapeGeneric, null, new DateTimeOffset(2026, 10, 4, 23, 30, 0, TimeSpan.Zero)),
            ],
            AreValueIndicatorsComputable: false,
            AreRandomStatisticsComputable: false));
    }

    private static AngleSharp.Dom.IElement BlockOf(IRenderedComponent<Home> page, string title) =>
        page.FindAll("section.block").Single(block => block.QuerySelector(".block-title")!.TextContent.Trim() == title);

    // A link and its name, without its arrow, its decorations hidden from assistive technologies left out (the mention of a
    // plate of a bookshop).
    private static IEnumerable<(string Text, string? Href)> LinksOf(IRenderedComponent<Home> page, string block) =>
        BlockOf(page, block).QuerySelectorAll("a").Select(link => (ReadText(link).TrimEnd('→').Trim(), link.GetAttribute("href")));

    private static string ReadText(AngleSharp.Dom.INode node) => node switch
    {
        AngleSharp.Dom.IElement element when element.GetAttribute("aria-hidden") == "true" => "",
        AngleSharp.Dom.IElement element => string.Concat(element.ChildNodes.Select(ReadText)).Trim(),
        _ => node.TextContent,
    };

    private sealed class FixedTheme(Theme theme) : IThemeSelector
    {
        public Theme Current => theme;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>The catalog endpoints the home page reads, answering as a test chooses; the audience ones, relayed.</summary>
    private sealed class FakeCatalogApi(FakeAudienceApi audience) : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _audience = new(audience);

        public ApplicationSettings Settings { get; set; } = new(AlbumLabelFormat.TitleSeriesVolume, Contracts.Enums.DisplayCulture.FrenchFrance);

        public Dashboard Dashboard { get; set; } = new(null);

        public HttpStatusCode DashboardStatus { get; set; } = HttpStatusCode.OK;

        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            if (path.StartsWith("/audience/", StringComparison.Ordinal))
                return _audience.SendAsync(request, cancellationToken);

            Requested.Add(path);
            if (path == "/catalog/settings")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Settings) });
            if (DashboardStatus != HttpStatusCode.OK)
                return Task.FromResult(new HttpResponseMessage(DashboardStatus)
                {
                    Content = JsonContent.Create(new { type = ProblemTypes.Technical, status = (int)DashboardStatus },
                        mediaType: new System.Net.Http.Headers.MediaTypeHeaderValue("application/problem+json")),
                });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Dashboard) });
        }
    }
}
