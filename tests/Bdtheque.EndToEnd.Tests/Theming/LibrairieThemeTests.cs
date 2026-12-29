extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « La vitrine de librairie » (visuel/dashboard/la-vitrine-de-librairie.md ;
/// visuel/fiche-album/declinaison-par-theme.md ; visuel/administration/declinaison-par-theme.md), in a browser: the titles
/// of the blocks in the sign serif, in italics, of bottle green, the title of a page upright; the logo in brass letters;
/// the sign of the shop over the home page; the fonts of the theme served by the application.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class LibrairieThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    internal static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private const string BottleGreen = "rgb(30, 59, 47)";

    [Fact]
    public async Task BlockTitles_AreInTheSignSerif_InItalics_OfBottleGreen()
    {
        var page = await OpenAsync(CasesPage.Path);

        var title = await page.Locator(".block-title").First.EvaluateAsync<string[]>(
            "title => [getComputedStyle(title).fontFamily, getComputedStyle(title).fontStyle, getComputedStyle(title).color]");

        Assert.StartsWith("\"DM Serif Display\"", title[0]);
        Assert.Equal(["italic", BottleGreen], title[1..]);
    }

    // Only the titles of the blocks are in italics: the title of a page stays upright, of the color of the text.
    [Fact]
    public async Task PageTitle_IsUpright()
    {
        var page = await OpenAsync(CasesPage.Path);

        var title = await page.Locator("h1").First.EvaluateAsync<string[]>(
            "title => [getComputedStyle(title).fontStyle, getComputedStyle(title).color]");

        Assert.Equal(["normal", "rgb(42, 36, 32)"], title);
    }

    [Fact]
    public async Task Logo_IsInBrassLetters_OfTheSignSerif()
    {
        var page = await OpenAsync(AppPaths.Home);

        var logo = await page.Locator(".app-logo").First.EvaluateAsync<string[]>(
            "logo => [getComputedStyle(logo).fontFamily, getComputedStyle(logo).color]");

        Assert.StartsWith("\"DM Serif Display\"", logo[0]);
        Assert.Equal("rgb(216, 185, 114)", logo[1]);
    }

    // The sign of the shop, over its window and its door, whether the collection is empty or not: a decoration, hidden from
    // assistive technologies.
    [Fact]
    public async Task HomePage_HasTheSignOfTheShop()
    {
        var page = await OpenAsync(AppPaths.Home);

        var sign = page.Locator(".shop-sign").First;

        await Assertions.Expect(sign).ToBeVisibleAsync();
        await Assertions.Expect(sign).ToHaveAttributeAsync("aria-hidden", "true");
    }

    // The foot of every page, as in the mockup of the dashboard: a band of bottle green under a brass rule, painted across the
    // whole screen without making it scroll sideways, its links in a pale cream.
    [Fact]
    public async Task Footer_IsABottleGreenBand_UnderABrassRule_AcrossTheScreen()
    {
        var page = await OpenAsync(AppPaths.Home);

        var footer = await page.Locator(".app-footer").EvaluateAsync<string[]>("""
            footer => [
                getComputedStyle(footer).borderImageSource,
                getComputedStyle(footer.querySelector('a')).color,
                String(parseFloat(getComputedStyle(footer).borderImageOutset.split(' ').at(-1)) >= innerWidth),
                String(document.documentElement.scrollWidth <= document.documentElement.clientWidth)]
            """);

        Assert.Equal(
            ["linear-gradient(rgb(184, 146, 74) 4px, rgb(30, 59, 47) 0px)", "rgb(217, 210, 192)", "true", "true"], footer);
    }

    [Theory]
    [InlineData("DM Serif Display")]
    [InlineData("Karla")]
    public async Task Page_UsesTheFontsOfTheTheme_ServedByTheApplication(string family)
    {
        var page = await OpenAsync(CasesPage.Path);

        Assert.True(await page.EvaluateAsync<bool>(
            "family => [...document.fonts].some(font => font.family.replaceAll('\"', '') === family && font.status === 'loaded')", family),
            $"No face of {family} was loaded from the Application.");
    }

    // The row of the record just saved (visuel/listes/declinaison-par-theme.md), read from its contracts: the rows of a list
    // only show it after a record is saved.
    [Fact]
    public async Task SavedRow_IsAVeryPaleBrass_WithABottleGreenBar()
    {
        var page = await OpenAsync(AppPaths.Home);

        var colors = await page.EvaluateAsync<string[]>("""
            () => ['--color-saved-row', '--color-saved-row-mark'].map(property => {
                const probe = document.createElement('span');
                probe.style.color = `var(${property})`;
                document.body.append(probe);
                const color = getComputedStyle(probe).color;
                probe.remove();
                return color;
            })
            """);

        Assert.Equal(["rgb(240, 231, 212)", BottleGreen], colors);
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Librairie.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

/// <summary>The welcome screen of an empty collection: its brass plaques.</summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionLibrairieThemeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    // As in the mockup, a plaque of the home of an empty collection does not change when hovered: no terracotta, unreadable
    // on the bottle green, nor the underline of the shared component (decision of the user, #808).
    [Theory]
    [InlineData("albums")]
    [InlineData("search")]
    public async Task EmptyCollection_PlaqueHovered_DoesNotChange(string link)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Librairie.Key, LibrairieThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        var plaque = page.Locator($".home-board-empty .empty-collection-links a[data-link=\"{link}\"]");
        const string Look = "plaque => [getComputedStyle(plaque).color, getComputedStyle(plaque).textDecorationLine]";

        var atRest = await plaque.EvaluateAsync<string[]>(Look);
        await plaque.HoverAsync();
        var hovered = await plaque.EvaluateAsync<string[]>(Look);

        Assert.Equal(atRest, hovered);
        Assert.Equal("none", hovered[1]);
    }
}
