extern alias frontend;

using System.Globalization;
using System.Net.Http.Json;
using Bdtheque.Contracts.Catalog;
using Bdtheque.EndToEnd.Tests.Headers;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;
using SkiaSharp;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// « La couverture du jour » (visuel/dashboard/la-couverture-du-jour.md), in a browser: the colours of the cover of the
/// edition in the spotlight on every page, the header of its deep colour and the help a disk of its accent; the albums
/// put forward as books in volume, whose spine is the deep colour of their own cover; their moves left out when the reader
/// asks for fewer animations.
/// </summary>
[Collection(CollectionApplication.Name)]
public sealed class CouvertureThemeTests(CollectionApplication application) : BrowserTest<CollectionApplication>(application)
{
    internal static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    [Fact]
    public async Task Page_TakesTheColorsOfTheCoverOfTheDay_InItsHeader()
    {
        var palette = await ColorsOfTheDayAsync();
        var page = await OpenAsync(AppPaths.Home);

        Assert.Equal(palette.Deep, await CustomPropertyAsync(page, "--day-deep"));
        Assert.Equal(palette.Dominant, await CustomPropertyAsync(page, "--day-dominant"));
        Assert.Equal(Rgb(palette.Deep), await page.Locator(".app-header").EvaluateAsync<string>("header => getComputedStyle(header).backgroundColor"));
    }

    [Fact]
    public async Task AlbumsPutForward_AreBooksInVolume_WhoseSpineIsTheDeepColorOfTheirCover()
    {
        var palette = await ColorsOfTheDayAsync();
        var page = await OpenAsync(AppPaths.Home);

        var spotlight = page.Locator("[data-area='spotlight'] .cover-volume");
        Assert.Equal(palette.Deep, (await spotlight.EvaluateAsync<string>("book => book.style.getPropertyValue('--cover-spine')")).Trim());
        Assert.NotEqual("none", await spotlight.EvaluateAsync<string>("book => getComputedStyle(book).transform"));
        Assert.Equal(Rgb(palette.Deep), await spotlight.EvaluateAsync<string>(
            "book => getComputedStyle(book, '::before').backgroundImage.match(/rgb\\([^)]*\\)/)[0]"));
        Assert.Equal(["2px", "5px"], await page.Locator("[data-area='spotlight'] .cover").EvaluateAsync<string[]>(
            "cover => [getComputedStyle(cover).borderTopLeftRadius, getComputedStyle(cover).borderTopRightRadius]"));
        await Assertions.Expect(page.Locator("[data-area='latest'] .cover-volume")).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task AlbumsInVolume_AreFlatDrawingsTurnedAsAWhole_NeverA3DContext()
    {
        var page = await OpenAsync(AppPaths.Home);

        // Firefox draws the elements of a 3D context without anti-aliasing their edges, and cuts them into pieces whose
        // seams flicker as the book floats: the spine is drawn in the plane of the cover, which alone is turned.
        Assert.All(await page.Locator(".cover-volume").EvaluateAllAsync<string[]>(
                "books => books.map(book => getComputedStyle(book).transformStyle)"),
            style => Assert.Equal("flat", style));
        Assert.Equal(["none", "none"], await page.Locator("[data-area='spotlight'] .cover-volume").EvaluateAsync<string[]>(
            "book => [getComputedStyle(book, '::before').transform, getComputedStyle(book, '::after').content]"));
        // Drawn flat, the spine keeps the perspective it had in space: its back edge, further away, is shorter.
        Assert.StartsWith("polygon(0px 1.25%", await page.Locator("[data-area='spotlight'] .cover-volume").EvaluateAsync<string>(
            "book => getComputedStyle(book, '::before').clipPath"));
    }

    [Fact]
    public async Task AlbumsInVolume_AreSolidBooks_TheGenericVisualOfAnAlbumWithoutCoverIncluded()
    {
        var page = await OpenAsync(AppPaths.Home);

        // The scene behind a book in volume shows through anything but an opaque face: the translucent stripes of the
        // generic visual are painted over the surface of the theme.
        await Assertions.Expect(page.Locator("[data-area='latest'] .cover-volume .cover-generic")).ToHaveCountAsync(1);
        var surface = Rgb((await CustomPropertyAsync(page, "--day-surface"))!);
        Assert.All(await page.Locator(".cover-volume .cover").EvaluateAllAsync<string[]>(
                "covers => covers.map(cover => getComputedStyle(cover).backgroundColor)"),
            face => Assert.Equal(surface, face));
    }

    [Fact]
    public async Task Moves_AreLeftOut_WhenTheReaderAsksForFewerAnimations()
    {
        var reduced = await OpenAsync(AppPaths.Home);
        var moving = await NewPageAsync(ThemeCatalog.Couverture.Key, new BrowserNewContextOptions
        {
            ViewportSize = Desktop,
            ReducedMotion = ReducedMotion.NoPreference,
        });
        await PageReadiness.GotoAsync(moving, AppPaths.Home);

        const string Moves = """
            () => [document.querySelector("[data-area='spotlight'] .cover-volume"), document.querySelector("[data-area='latest'] li")]
                .map(element => getComputedStyle(element).animationName)
            """;
        Assert.Equal(["couverture-float", "couverture-arrive"], await moving.EvaluateAsync<string[]>(Moves));
        Assert.Equal(["none", "none"], await reduced.EvaluateAsync<string[]>(Moves));
    }

    [Fact]
    public async Task Stage_PaintsItsLightsBeyondTheContent_UpToTheEdgesOfTheScreen()
    {
        var page = await OpenAsync(AppPaths.Home);
        var deep = (await CustomPropertyAsync(page, "--day-deep"))!;

        // Lit by the reflection, to the left of the latest arrivals, and by the halo, to the right of the spotlight: the
        // stage beside the content is never the plain deep colour that cut them at its edge (#662).
        await page.Locator("[data-area='latest']").ScrollIntoViewIfNeededAsync();
        var board = (await page.Locator(".home-board").BoundingBoxAsync())!;
        var latest = (await page.Locator("[data-area='latest']").BoundingBoxAsync())!;
        await AssertLitAsync(page, deep, board.X - 2, latest.Y + latest.Height / 2);
        await page.Locator("[data-area='spotlight']").ScrollIntoViewIfNeededAsync();
        board = (await page.Locator(".home-board").BoundingBoxAsync())!;
        var spotlight = (await page.Locator("[data-area='spotlight']").BoundingBoxAsync())!;
        await AssertLitAsync(page, deep, board.X + board.Width + 2, spotlight.Y + spotlight.Height / 2);
        Assert.False(await ScrollsSidewaysAsync(page), "The stage makes the page scroll sideways.");
    }

    [Fact]
    public async Task Stage_NeverMakesThePageScrollSideways_OnASmartphone()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = 414, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.False(await ScrollsSidewaysAsync(page), "The stage makes the page scroll sideways.");
    }

    [Fact]
    public async Task HelpButton_IsADiskOfTheAccent()
    {
        var page = await OpenAsync(AppPaths.Home);

        var help = await page.Locator(".header-help").EvaluateAsync<string[]>(
            "help => [getComputedStyle(help).backgroundColor, getComputedStyle(help).borderTopLeftRadius]");

        Assert.Equal([Rgb((await CustomPropertyAsync(page, "--day-accent"))!), "50%"], help);
    }

    [Fact]
    public async Task FocusInTheHeader_IsOfItsWhiteText()
    {
        var page = await OpenAsync(AppPaths.Home);
        var help = page.Locator(".header-help");

        await help.FocusAsync();

        Assert.Equal("rgb(255, 255, 255)", await help.EvaluateAsync<string>("help => getComputedStyle(help).outlineColor"));
    }

    [Fact]
    public async Task Page_UsesInterTight_ServedByTheApplication()
    {
        var page = await OpenAsync(AppPaths.Home);

        Assert.True(await page.EvaluateAsync<bool>(
            "() => [...document.fonts].some(font => font.family.replaceAll('\"', '') === 'Inter Tight' && font.status === 'loaded')"),
            "No face of Inter Tight was loaded from the application.");
    }

    [Fact]
    public async Task LinkToTheAlbums_IsUnderTheTitleOfTheLatestArrivals_WhenTheScreenIsTooNarrowForBoth()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = 320, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        var title = (await page.Locator("[data-area='latest'] .block-title").BoundingBoxAsync())!;
        var link = (await page.Locator(".dashboard-caption a").BoundingBoxAsync())!;
        var covers = (await page.Locator(".dashboard-latest").BoundingBoxAsync())!;

        Assert.True(title.Y + title.Height <= link.Y, "The link runs into the title.");
        Assert.True(link.Y + link.Height <= covers.Y, "The link runs into the covers.");
    }

    [Theory, InlineData(1440), InlineData(768), InlineData(414)]
    public async Task LinkToTheAlbums_IsOnTheLineOfTheTitleOfTheLatestArrivals(int width)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        // The text of the title, not its box, which is as wide as its block.
        var title = await page.Locator("[data-area='latest'] .block-title").EvaluateAsync<double[]>("""
            title => {
                const range = document.createRange();
                range.selectNodeContents(title);
                const text = range.getBoundingClientRect();
                return [text.right, text.top, text.bottom];
            }
            """);
        var link = (await page.Locator(".dashboard-caption a").BoundingBoxAsync())!;
        var block = (await page.Locator("[data-area='latest']").BoundingBoxAsync())!;

        Assert.True(title[0] < link.X, "The link runs into the title.");
        Assert.InRange(link.Y + link.Height / 2, title[1], title[2]);
        Assert.Equal(block.X + block.Width, link.X + link.Width, 1.0);
    }

    [Theory, InlineData(1440, "32px"), InlineData(414, "22px")]
    public async Task Albums_AreNamedInBold_TheOneInTheSpotlightTheLargest(int width, string spotlightSize)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.Equal([spotlightSize, "800"], await FontAsync(page.Locator(".dashboard-spotlight-album a")));
        Assert.Equal(["14px", "700"], await FontAsync(page.Locator(".dashboard-latest li > div > a").First));
        Assert.Equal(["13px", "400"], await FontAsync(page.Locator(".dashboard-latest-date").First));
    }

    internal static async Task<string[]> FontAsync(ILocator text) =>
        await text.EvaluateAsync<string[]>("text => [getComputedStyle(text).fontSize, getComputedStyle(text).fontWeight]");

    private async Task<CoverPalette> ColorsOfTheDayAsync()
    {
        using var api = Application.CreateApiClient();
        // The day of the browser of the tests (Europe/Paris), that of the spotlight; a single edition has a cover.
        var day = Application.TodayIn(ApplicationHost.BrowserTimeZoneId);
        var colors = await api.GetFromJsonAsync<SpotlightColors>($"/catalog/spotlight/colors?day={day:yyyy-MM-dd}");
        return colors!.Palette!;
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    /// <summary>
    /// A point of the stage lit by one of its lights: the browser paints it neither of the plain deep colour, where the light
    /// would be cut, nor of the background of the page, where the stage would not be painted at all.
    /// </summary>
    internal static async Task AssertLitAsync(IPage page, string deep, float x, float y)
    {
        var pixel = await PixelAsync(page, x, y);
        Assert.NotEqual(Rgb(deep), pixel);
        Assert.NotEqual(await page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor"), pixel);
    }

    /// <summary>The colour of a pixel of the viewport, as the browser paints it, in the form getComputedStyle gives.</summary>
    private static async Task<string> PixelAsync(IPage page, float x, float y)
    {
        var png = await page.ScreenshotAsync(new PageScreenshotOptions { Clip = new Clip { X = x, Y = y, Width = 1, Height = 1 } });
        using var bitmap = SKBitmap.Decode(png);
        var pixel = bitmap.GetPixel(0, 0);
        return $"rgb({pixel.Red}, {pixel.Green}, {pixel.Blue})";
    }

    internal static Task<bool> ScrollsSidewaysAsync(IPage page) =>
        page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");

    internal static async Task<string?> CustomPropertyAsync(IPage page, string name) =>
        (await page.EvaluateAsync<string>("name => getComputedStyle(document.documentElement).getPropertyValue(name)", name))?.Trim();

    internal static string Rgb(string hex)
    {
        int Channel(int start) => int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return $"rgb({Channel(1)}, {Channel(3)}, {Channel(5)})";
    }
}

/// <summary>Without an edition in the spotlight, the page takes the colours of the theme, and awaits its first album.</summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionCouvertureThemeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    [Fact]
    public async Task Page_TakesTheOwnColorsOfTheTheme_AndAwaitsItsFirstAlbum()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.Equal(DayPalette.Own.Deep, await CouvertureThemeTests.CustomPropertyAsync(page, "--day-deep"));
        Assert.Equal(DayPalette.Own.Accent, await CouvertureThemeTests.CustomPropertyAsync(page, "--day-accent"));
        await Assertions.Expect(page.Locator(".empty-collection-first-album")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".empty-collection-badge")).ToHaveTextAsync("Collection à démarrer");
        await Assertions.Expect(page.Locator(".empty-collection-shelf")).ToBeHiddenAsync();
    }

    [Theory, InlineData(1440, "20px"), InlineData(414, "17px")]
    public async Task Lead_IsLargerThanTheTextsThatFollow(int width, string size)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.Equal([size, "700"], await CouvertureThemeTests.FontAsync(page.Locator(".empty-collection-lead")));
    }

    [Fact]
    public async Task LinksToTheLists_AreEachWrittenInAColorOfItsOwn()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.Equal(["rgb(151, 36, 30)", "rgb(32, 97, 52)", "rgb(95, 58, 122)"], await page.Locator("ul.empty-collection-links a")
            .EvaluateAllAsync<string[]>("links => links.map(link => getComputedStyle(link).color)"));
    }

    [Theory, InlineData(1440), InlineData(768)]
    public async Task BlocksUnderTheStage_AreOfTheSameHeight(int width)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        var browse = (await page.Locator("[data-area='browse']").BoundingBoxAsync())!;
        var start = (await page.Locator("[data-area='start']").BoundingBoxAsync())!;

        Assert.Equal(browse.Y, start.Y, 0.5);
        Assert.Equal(browse.Height, start.Height, 0.5);
    }

    [Fact]
    public async Task Stage_PaintsItsReflectionBeyondTheContent_UpToTheEdgeOfTheScreen()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        // The main block, the first row, is the stage; its reflection lights the bottom left corner beyond the content (#662).
        var board = (await page.Locator(".home-board").BoundingBoxAsync())!;
        var main = (await page.Locator("[data-area='main']").BoundingBoxAsync())!;
        await CouvertureThemeTests.AssertLitAsync(page, DayPalette.Own.Deep, board.X - 2, main.Y + main.Height * 0.9f);
        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The stage makes the page scroll sideways.");
    }
}

/// <summary>On the pages of the administration too, the header of the deep colour (visuel/administration/declinaison-par-theme.md).</summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdministrationCouvertureThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    [Fact]
    public async Task Header_IsOfTheDeepColor_AndBlocksAreWhite_WithLargeRoundedCorners()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AdminFramePage.Path);

        Assert.Equal(CouvertureThemeTests.Rgb(DayPalette.Own.Deep),
            await page.Locator(".app-header").EvaluateAsync<string>("header => getComputedStyle(header).backgroundColor"));
        var block = await page.Locator(".block").First.EvaluateAsync<string[]>(
            "block => [getComputedStyle(block).borderTopWidth, getComputedStyle(block).borderTopLeftRadius, getComputedStyle(block).boxShadow]");
        Assert.Equal("0px", block[0]);
        Assert.Equal("26px", block[1]);
        Assert.NotEqual("none", block[2]);
    }
}

/// <summary>
/// The page of an address that leads nowhere takes the colours of the day as any other page: they are known before its
/// page is rendered, whatever the way the request reaches it (#437).
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class NotFoundCouvertureThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    [Fact]
    public async Task UnknownPage_TakesTheColorsOfTheDay_InItsHeader()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        var response = await page.GotoAsync("/no-such-page");

        Assert.Equal(404, response!.Status);
        Assert.Equal(DayPalette.Own.Deep, await CouvertureThemeTests.CustomPropertyAsync(page, "--day-deep"));
        await Assertions.Expect(page.Locator(".app-header")).ToHaveCSSAsync("background-color", CouvertureThemeTests.Rgb(DayPalette.Own.Deep));
    }
}

/// <summary>A thumbnail of a list is no book: its corners are regular, the profile of a book being for the albums in volume.</summary>
[Collection(AdministrationApplication.Name)]
public sealed class ListCouvertureThemeTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    [Fact]
    public async Task ThumbnailsOfAList_HaveRegularCorners()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, CouvertureThemeTests.Desktop);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminAlbums);
        await PageReadiness.WaitAsync(page);

        var corners = await page.Locator(".cover").First.EvaluateAsync<string[]>("""
            cover => ['TopLeft', 'TopRight', 'BottomRight', 'BottomLeft'].map(corner => getComputedStyle(cover)[`border${corner}Radius`])
            """);

        Assert.Equal(["6px", "6px", "6px", "6px"], corners);
    }
}
