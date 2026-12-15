extern alias frontend;

using System.Text.Json;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;
using Bdtheque.EndToEnd.Tests.Headers;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « Le sommaire de magazine » (visuel/dashboard/le-sommaire-de-magazine.md ;
/// visuel/administration/declinaison-par-theme.md), in a browser: blocks framed by a thick black rule, their titles in
/// capitals underlined by a thick rule, a thick rule under the header, the menu in capitals with its current entry on the
/// accent, and the logo on a red label with an offset black shadow.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class SommaireThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Ink = "rgb(17, 17, 17)";
    private const string Red = "rgb(222, 28, 43)";
    private const string White = "rgb(255, 255, 255)";

    [Fact]
    public async Task Blocks_AreFramedByAThickBlackRule()
    {
        var page = await OpenAsync(CasesPage.Path);

        var blocks = JsonSerializer.Deserialize<Frame[]>(await page.Locator(".block").EvaluateAllAsync<JsonElement>("""
            blocks => blocks.map(block => {
                const style = getComputedStyle(block);
                return {
                    widths: [style.borderTopWidth, style.borderRightWidth, style.borderBottomWidth, style.borderLeftWidth],
                    color: style.borderTopColor, radius: style.borderTopLeftRadius,
                };
            })
            """), Json)!;

        Assert.Equal(CasesPage.Titles.Length, blocks.Length);
        Assert.All(blocks, block =>
        {
            Assert.All(block.Widths, width => Assert.Equal("3px", width));
            Assert.Equal((Ink, "0px"), (block.Color, block.Radius));
        });
    }

    [Fact]
    public async Task BlockTitles_AreInCapitals_UnderlinedByAThickRule()
    {
        var page = await OpenAsync(CasesPage.Path);

        var title = await page.Locator(".block-title").First.EvaluateAsync<string[]>(
            "title => [getComputedStyle(title).textTransform, getComputedStyle(title).borderBottomWidth, getComputedStyle(title).borderBottomColor]");

        Assert.Equal(["uppercase", "4px", Ink], title);
    }

    [Fact]
    public async Task Header_IsSetApartByAThickBlackRule()
    {
        var page = await OpenAsync(AppPaths.Home);

        var rule = await page.Locator(".app-header").EvaluateAsync<string[]>(
            "header => [getComputedStyle(header).borderBottomWidth, getComputedStyle(header).borderBottomStyle, getComputedStyle(header).borderBottomColor]");

        Assert.Equal(["4px", "solid", Ink], rule);
    }

    [Fact]
    public async Task ConsultationMenu_IsInCapitals_ItsCurrentEntryOnTheAccent()
    {
        var page = await OpenAsync(AppPaths.Home);
        var current = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" }).Locator("a[aria-current='page']");

        var entry = await current.EvaluateAsync<string[]>(
            "entry => [getComputedStyle(entry).textTransform, getComputedStyle(entry).backgroundColor, getComputedStyle(entry).color]");

        Assert.Equal(["uppercase", Red, White], entry);
    }

    [Fact]
    public async Task Logo_IsOnARedLabel_WithAnOffsetBlackShadow()
    {
        var page = await OpenAsync(AppPaths.Home);

        var logo = await page.Locator(".app-logo").First.EvaluateAsync<string[]>(
            "logo => [getComputedStyle(logo).backgroundColor, getComputedStyle(logo).color, getComputedStyle(logo).boxShadow]");

        Assert.Equal((Red, White), (logo[0], logo[1]));
        Assert.Equal($"{Ink} 5px 5px 0px 0px", logo[2]);
    }

    [Fact]
    public async Task Page_UsesTheFontsOfTheTheme_ServedByTheApplication()
    {
        var page = await OpenAsync(CasesPage.Path);

        foreach (var family in new[] { "Libre Franklin", "Anton" })
            Assert.True(await page.EvaluateAsync<bool>(
                "family => [...document.fonts].some(font => font.family.replaceAll('\"', '') === family && font.status === 'loaded')", family),
                $"No face of {family} was loaded from the Application.");
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Sommaire.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    private sealed record Frame(string[] Widths, string Color, string Radius);
}
