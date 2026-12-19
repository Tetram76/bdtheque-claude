extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « Le fanzine en risographie » (visuel/dashboard/le-fanzine-en-risographie.md ;
/// visuel/administration/declinaison-par-theme.md), in a browser: dashed frames; titles with a pink shadow offset as a
/// print out of register; the logo in its wide capitals with its pink shadow; the active entry of the menu on pink; the
/// fonts of the theme served by the application.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class FanzineThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private const string Blue = "rgb(0, 107, 170)";
    private const string Pink = "rgb(240, 68, 166)";

    [Fact]
    public async Task Blocks_AreFramedInDashes()
    {
        var page = await OpenAsync(CasesPage.Path);

        var block = await page.Locator(".block").Nth(1).EvaluateAsync<string[]>(
            "block => [getComputedStyle(block).borderTopStyle, getComputedStyle(block).borderTopColor, getComputedStyle(block).borderTopLeftRadius]");

        Assert.Equal(["dashed", Blue, "0px"], block);
    }

    [Fact]
    public async Task BlockTitles_CastAPinkShadowOutOfRegister()
    {
        var page = await OpenAsync(CasesPage.Path);

        var shadow = await page.Locator(".block-title").First.EvaluateAsync<string>("title => getComputedStyle(title).textShadow");

        Assert.StartsWith("rgba(240, 68, 166", shadow);
    }

    [Fact]
    public async Task Logo_IsInWideCapitals_WithItsPinkShadow()
    {
        var page = await OpenAsync(AppPaths.Home);

        var logo = await page.Locator(".app-logo").First.EvaluateAsync<string[]>(
            "logo => [getComputedStyle(logo).textTransform, getComputedStyle(logo).fontFamily, getComputedStyle(logo).textShadow]");

        Assert.Equal("uppercase", logo[0]);
        Assert.StartsWith("\"Rubik Mono One\"", logo[1]);
        Assert.StartsWith("rgba(240, 68, 166", logo[2]);
    }

    [Theory]
    [InlineData("Rubik Mono One")]
    [InlineData("Space Grotesk")]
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
    public async Task SavedRow_IsAPaleYellow_WithAPinkBar()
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

        Assert.Equal(["rgb(255, 243, 154)", Pink], colors);
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}
