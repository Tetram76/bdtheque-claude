extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « La vitrine de librairie » (visuel/dashboard/la-vitrine-de-librairie.md ;
/// visuel/administration/declinaison-par-theme.md), in a browser: the header bottle green ruled with brass; the titles of
/// the blocks in the italic of the display serif, bottle green; the logo in the gold of the sign; the sign of the shop
/// above the home page; the fonts of the theme served by the application.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class LibrairieThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private const string BottleGreen = "rgb(30, 59, 47)";
    private const string Brass = "rgb(184, 146, 74)";

    [Fact]
    public async Task Header_IsBottleGreen_RuledWithBrass()
    {
        var page = await OpenAsync(AppPaths.Home);

        var header = await page.Locator(".app-header").First.EvaluateAsync<string[]>(
            "header => [getComputedStyle(header).backgroundColor, getComputedStyle(header).borderBottomWidth, getComputedStyle(header).borderBottomColor]");

        Assert.Equal(["rgb(22, 41, 31)", "3px", Brass], header);
    }

    [Fact]
    public async Task BlockTitles_AreInTheItalicOfTheDisplaySerif_BottleGreen()
    {
        var page = await OpenAsync(CasesPage.Path);

        var title = await page.Locator(".block-title").First.EvaluateAsync<string[]>(
            "title => [getComputedStyle(title).fontStyle, getComputedStyle(title).fontFamily, getComputedStyle(title).color]");

        Assert.Equal("italic", title[0]);
        Assert.StartsWith("\"DM Serif Display\"", title[1]);
        Assert.Equal(BottleGreen, title[2]);
    }

    [Fact]
    public async Task Logo_IsInTheGoldOfTheSign()
    {
        var page = await OpenAsync(AppPaths.Home);

        var logo = await page.Locator(".app-logo").First.EvaluateAsync<string[]>(
            "logo => [getComputedStyle(logo).fontFamily, getComputedStyle(logo).color]");

        Assert.StartsWith("\"DM Serif Display\"", logo[0]);
        Assert.Equal("rgb(216, 185, 114)", logo[1]);
    }

    // The sign above the front of the shop, a decoration: shown, out of the accessibility tree, whether the collection is
    // empty or not.
    [Fact]
    public async Task HomePage_ShowsTheSignOfTheShop()
    {
        var page = await OpenAsync(AppPaths.Home);

        var sign = page.Locator(":is(.dashboard-sign, .empty-collection-sign)");

        await Assertions.Expect(sign).ToBeVisibleAsync();
        await Assertions.Expect(sign).ToHaveAttributeAsync("aria-hidden", "true");
    }

    [Theory]
    [InlineData("DM Serif Display")]
    [InlineData("Karla")]
    [InlineData("Caveat")]
    public async Task HomePage_UsesTheFontsOfTheTheme_ServedByTheApplication(string family)
    {
        var page = await OpenAsync(AppPaths.Home);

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
