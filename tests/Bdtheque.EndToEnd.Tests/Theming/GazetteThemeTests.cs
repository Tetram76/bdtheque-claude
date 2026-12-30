extern alias frontend;

using System.Text.Json;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;
using Bdtheque.EndToEnd.Tests.Headers;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « La gazette » (visuel/dashboard/la-gazette.md ; visuel/administration/declinaison-par-theme.md),
/// in a browser: blocks opened by a rule of ink without a frame, a mention in capitals above their title, a double rule
/// under the header, the current entry of the menu underlined with the accent, and the floating panel of the menu of the
/// administration opaque, bordered and shadowed although the blocks are not.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class GazetteThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    internal static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal const string Ink = "rgb(43, 16, 48)";
    private const string Paper = "rgb(251, 243, 234)";
    internal const string Amber = "rgb(255, 181, 71)";
    internal const string PaleRule = "rgb(217, 198, 207)";

    internal static readonly ViewportSize Smartphone = new() { Width = 414, Height = 900 };

    [Fact]
    public async Task Blocks_AreOpenedByARuleOfInk_WithoutAFrame()
    {
        var page = await OpenAsync(CasesPage.Path);

        var blocks = JsonSerializer.Deserialize<Edges[]>(await page.Locator(".block").EvaluateAllAsync<JsonElement>("""
            blocks => blocks.map(block => {
                const style = getComputedStyle(block);
                return {
                    top: style.borderTopWidth, topColor: style.borderTopColor, topStyle: style.borderTopStyle,
                    sides: [style.borderRightWidth, style.borderBottomWidth, style.borderLeftWidth],
                    background: style.backgroundColor, shadow: style.boxShadow,
                };
            })
            """), Json)!;

        Assert.Equal(CasesPage.Titles.Length, blocks.Length);
        Assert.All(blocks, block =>
        {
            Assert.Equal(("2px", Ink, "solid"), (block.Top, block.TopColor, block.TopStyle));
            Assert.All(block.Sides, width => Assert.Equal("0px", width));
            Assert.Equal("rgba(0, 0, 0, 0)", block.Background);
            Assert.Equal("none", block.Shadow);
        });
    }

    [Fact]
    public async Task BlockTitles_HaveTheirMentionInCapitals_AboveThem()
    {
        var page = await OpenAsync(CasesPage.Path);
        var kicker = page.Locator(".block-kicker").First;

        await Assertions.Expect(kicker).ToBeVisibleAsync();
        Assert.Equal("uppercase", await kicker.EvaluateAsync<string>("kicker => getComputedStyle(kicker).textTransform"));
        var (mention, title) = (await kicker.BoundingBoxAsync(), await page.Locator(".block-title").First.BoundingBoxAsync());
        Assert.True(mention!.Y + mention.Height <= title!.Y, "The mention is not above the title.");
    }

    [Fact]
    public async Task Header_IsSetApartByADoubleRule()
    {
        var page = await OpenAsync(AppPaths.Home);

        var rule = await page.Locator(".app-header").EvaluateAsync<string[]>(
            "header => [getComputedStyle(header).borderBottomStyle, getComputedStyle(header).borderBottomColor]");

        Assert.Equal(["double", Ink], rule);
    }

    [Fact]
    public async Task ConsultationMenu_UnderlinesItsCurrentEntryWithTheAccent()
    {
        var page = await OpenAsync(AppPaths.Home);
        var current = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" }).Locator("a[aria-current='page']");

        var entry = await current.EvaluateAsync<string[]>(
            "entry => [getComputedStyle(entry).backgroundColor, getComputedStyle(entry).color, getComputedStyle(entry, '::after').backgroundColor]");

        Assert.Equal(["rgba(0, 0, 0, 0)", Ink, Amber], entry);
    }

    [Fact]
    public async Task AdministrationMenu_IsOpaqueBorderedAndShadowed_ThoughTheBlocksAreNot()
    {
        var page = await OpenAsync(AdminFramePage.Path);

        await page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true }).ClickAsync();
        var menu = page.Locator("#admin-menu");
        await Assertions.Expect(menu).ToBeVisibleAsync();

        var panel = await menu.EvaluateAsync<string[]>("""
            menu => [getComputedStyle(menu).backgroundColor, getComputedStyle(menu).borderTopWidth,
                     getComputedStyle(menu).borderTopColor, getComputedStyle(menu).boxShadow]
            """);
        Assert.Equal(Paper, panel[0]);
        Assert.Equal(("2px", Ink), (panel[1], panel[2]));
        Assert.NotEqual("none", panel[3]);
    }

    [Fact]
    public async Task Page_UsesTheFontsOfTheTheme_ServedByTheApplication()
    {
        var page = await OpenAsync(CasesPage.Path);

        foreach (var family in new[] { "DM Sans", "Fraunces" })
            Assert.True(await page.EvaluateAsync<bool>(
                "family => [...document.fonts].some(font => font.family.replaceAll('\"', '') === family && font.status === 'loaded')", family),
                $"No face of {family} was loaded from the Application.");
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Gazette.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    private sealed record Edges(string Top, string TopColor, string TopStyle, string[] Sides, string Background, string Shadow);
}

/// <summary>
/// The front page of a collection (visuel/dashboard/la-gazette.md, Présentation): its greeting is the headline, in italics, its
/// columns are set apart by a rule of ink, its counters are large figures between pale rules, its spotlight is announced by an
/// amber label, and its latest entries are lines dated at their end.
/// </summary>
[Collection(CollectionApplication.Name)]
public sealed class CollectionGazetteThemeTests(CollectionApplication application) : BrowserTest<CollectionApplication>(application)
{
    // In the italic face of Fraunces served by the application, never slanted by the browser.
    [Fact]
    public async Task Greeting_IsAHeadlineInItalics()
    {
        var page = await OpenAsync(GazetteThemeTests.Desktop);

        await HeadlineAssertions.IsInItalicsAsync(page, "greeting");
    }

    [Fact]
    public async Task Columns_AreSetApartByARuleOfInk_OnAWideScreenOnly()
    {
        var wide = await OpenAsync(GazetteThemeTests.Desktop);
        var narrow = await OpenAsync(GazetteThemeTests.Smartphone);

        await ColumnAssertions.AreSetApartByARuleAsync(wide, "greeting", "value");
        await ColumnAssertions.HaveNoRuleAsync(narrow);
    }

    [Fact]
    public async Task Counters_AreLargeFigures_BetweenPaleRules()
    {
        var page = await OpenAsync(GazetteThemeTests.Desktop);

        var counters = await page.Locator(".dashboard-counters li").EvaluateAllAsync<string[]>("""
            items => items.map(item => {
                const style = getComputedStyle(item), figure = getComputedStyle(item.querySelector('strong'));
                const rule = parseFloat(style.borderLeftWidth) > 0 ? style.borderLeftColor : 'no rule';
                return [rule, style.textTransform, figure.fontSize].join(' ');
            })
            """);

        Assert.Equal(["no rule uppercase 60px", $"{GazetteThemeTests.PaleRule} uppercase 60px", $"{GazetteThemeTests.PaleRule} uppercase 60px"], counters);
    }

    [Fact]
    public async Task Spotlight_IsAnnouncedByAnAmberLabel()
    {
        var page = await OpenAsync(GazetteThemeTests.Desktop);
        var title = page.Locator("[data-area='spotlight'] .block-title");

        var label = await title.EvaluateAsync<string[]>(
            "title => [getComputedStyle(title).backgroundColor, getComputedStyle(title).color, getComputedStyle(title).textTransform]");

        Assert.Equal([GazetteThemeTests.Amber, GazetteThemeTests.Ink, "uppercase"], label);
        Assert.True((await BoxAsync(title)).Width < (await BoxAsync(page.Locator("[data-area='spotlight']"))).Width / 2,
            "The label is as wide as its block.");
    }

    [Theory, InlineData(1440), InlineData(768), InlineData(414), InlineData(320)]
    public async Task LatestEntries_AreLinesDatedAtTheirEnd(int width)
    {
        var page = await OpenAsync(new ViewportSize { Width = width, Height = 900 });

        var lines = await page.Locator(".dashboard-latest li").AllAsync();
        Assert.NotEmpty(lines);
        foreach (var line in lines)
        {
            var (box, album) = (await BoxAsync(line), await BoxAsync(line.Locator("a").First));
            var (publisher, date) = (await BoxAsync(line.Locator(".dashboard-latest-publisher")), await BoxAsync(line.Locator(".dashboard-latest-date")));
            Assert.Equal(box.X + box.Width, date.X + date.Width, 1.0);
            Assert.True(date.X >= album.X + album.Width, "The date is not after the album.");
            Assert.True(date.Y < publisher.Y, "The date is not on the line of the album.");
            Assert.True(publisher.Y >= album.Y + album.Height - 1, "The publisher is not under the album.");
            Assert.False(await line.Locator(".dashboard-latest-separator").IsVisibleAsync());
            Assert.Equal(["1px", "solid", GazetteThemeTests.PaleRule], await line.EvaluateAsync<string[]>(
                "line => (({ borderBottomWidth, borderBottomStyle, borderBottomColor }) => [borderBottomWidth, borderBottomStyle, borderBottomColor])(getComputedStyle(line))"));
        }
    }

    private async Task<IPage> OpenAsync(ViewportSize viewport)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Gazette.Key, viewport);
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} is not displayed.");
}

/// <summary>
/// The front page of an empty collection (visuel/dashboard/la-gazette.md, Collection vide): its headline in italics above a rule
/// of ink, its lead in the face of the titles, the drop cap of its text, the rule above the mention of the documentary base, the
/// shelf of the books to come, the columns set apart by a rule of ink on a wide screen, by a double rule on a smartphone, and
/// the amber button of the administration.
/// </summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionGazetteThemeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    [Fact]
    public async Task Title_IsAHeadlineInItalics()
    {
        var page = await OpenAsync();

        await HeadlineAssertions.IsInItalicsAsync(page, "main");
    }

    [Fact]
    public async Task Title_IsAboveARuleOfInk()
    {
        var page = await OpenAsync();

        Assert.Equal(["2px", "solid", GazetteThemeTests.Ink], await BorderAsync(page.Locator("[data-area='main'] .block-title"), "Bottom"));
    }

    [Fact]
    public async Task Lead_IsInTheFaceOfTheTitles_LargerThanTheText()
    {
        var page = await OpenAsync();

        var lead = await page.GetByText("La collection ne compte encore aucune édition.").EvaluateAsync<string[]>(
            "lead => (({ fontFamily, fontSize, fontWeight }) => [fontFamily.split(',')[0].replaceAll('\"', ''), fontSize, fontWeight])(getComputedStyle(lead))");

        Assert.Equal(["Fraunces", "24px", "600"], lead);
    }

    [Fact]
    public async Task Columns_AreSetApartByARuleOfInk_OnAWideScreen_ByADoubleRuleOnASmartphone()
    {
        var wide = await OpenAsync();
        var narrow = await OpenAsync(GazetteThemeTests.Smartphone);
        var browse = "[data-area='browse']";

        await ColumnAssertions.AreSetApartByARuleAsync(wide, "main", "browse");
        Assert.Equal(["2px", "solid", GazetteThemeTests.Ink], await BorderAsync(wide.Locator(browse), "Top"));
        await ColumnAssertions.HaveNoRuleAsync(narrow);
        Assert.Equal(["4px", "double", GazetteThemeTests.Ink], await BorderAsync(narrow.Locator(browse), "Top"));
    }

    // Only the outlines of the books to come, never the book in color of the shelf of the other themes.
    [Theory, InlineData(1440), InlineData(414), InlineData(320)]
    public async Task Shelf_HoldsTheOutlinesOfTheBooksToCome_OnTheWholeWidthOfTheText(int width)
    {
        var page = await OpenAsync(new ViewportSize { Width = width, Height = 900 });

        var shelf = await page.Locator(".empty-collection-bare-shelf").BoundingBoxAsync();
        var text = await page.Locator(".empty-collection-text").BoundingBoxAsync();

        Assert.NotNull(shelf);
        Assert.Equal((text!.X, text.Width), (shelf.X, shelf.Width));
        Assert.False(await page.Locator(".shelf-book").IsVisibleAsync());
    }

    [Fact]
    public async Task LinksOfTheDocumentaryBase_AreBold_UnderAPaleRule()
    {
        var page = await OpenAsync();
        var browse = page.Locator("[data-area='browse']");

        Assert.Equal(["1px", "solid", GazetteThemeTests.PaleRule], await BorderAsync(browse.Locator("ul"), "Top"));
        var weights = await browse.Locator("a").EvaluateAllAsync<string[]>("links => links.map(link => getComputedStyle(link).fontWeight)");
        Assert.Equal(["700", "700", "700", "700"], weights);
    }

    [Fact]
    public async Task Text_OpensWithADropCap()
    {
        var page = await OpenAsync();

        var letter = await page.GetByText("Le tableau de bord s'affichera").EvaluateAsync<string[]>("""
            text => {
                const letter = getComputedStyle(text, '::first-letter');
                return [letter.float, String(parseFloat(letter.fontSize) > 3 * parseFloat(getComputedStyle(text).fontSize))];
            }
            """);

        Assert.Equal(["left", "true"], letter);
    }

    [Fact]
    public async Task DocumentaryMention_IsUnderAPaleRule()
    {
        var page = await OpenAsync();

        var rule = await page.GetByText("restent consultables").EvaluateAsync<string[]>(
            "text => [getComputedStyle(text).borderTopWidth, getComputedStyle(text).borderTopStyle, getComputedStyle(text).borderTopColor]");

        Assert.Equal(["1px", "solid", GazetteThemeTests.PaleRule], rule);
    }

    [Fact]
    public async Task AdministrationButton_IsAmber()
    {
        var page = await OpenAsync();

        var button = await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir l'administration" }).EvaluateAsync<string[]>(
            "button => [getComputedStyle(button).backgroundColor, getComputedStyle(button).color]");

        Assert.Equal([GazetteThemeTests.Amber, GazetteThemeTests.Ink], button);
    }

    // At the narrowest width with a side column, where the gap between the columns leaves it the least room.
    [Fact]
    public async Task AdministrationButton_HoldsInItsBlock_OnTheNarrowestSideColumn()
    {
        var page = await OpenAsync(new ViewportSize { Width = 768, Height = 900 });

        var button = await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir l'administration" }).BoundingBoxAsync();
        var block = await page.Locator(".empty-collection-start").BoundingBoxAsync();

        Assert.True(button!.X + button.Width <= block!.X + block.Width, "The button sticks out of its block.");
    }

    private static async Task<string[]> BorderAsync(ILocator element, string side) => await element.EvaluateAsync<string[]>(
        "(element, side) => ['Width', 'Style', 'Color'].map(part => getComputedStyle(element)[`border${side}${part}`])", side);

    private async Task<IPage> OpenAsync(ViewportSize? viewport = null)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Gazette.Key, viewport ?? GazetteThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

file static class HeadlineAssertions
{
    public static async Task IsInItalicsAsync(IPage page, string area)
    {
        Assert.Equal("italic", await page.Locator($"[data-area='{area}'] h2").EvaluateAsync<string>("title => getComputedStyle(title).fontStyle"));
        Assert.True(await page.EvaluateAsync<bool>("""
            () => [...document.fonts].some(font =>
                font.family.replaceAll('"', '') === 'Fraunces' && font.style === 'italic' && font.status === 'loaded')
            """), "The italic face of Fraunces was not loaded from the application.");
    }
}

// The rule between the columns of the front page, a drawing of its board set at the end of its first column, which its margin
// leads into the gap.
file static class ColumnAssertions
{
    // Down the whole page, at the same distance from the front page and from the side column.
    public static async Task AreSetApartByARuleAsync(IPage page, string frontArea, string sideArea)
    {
        var board = await BoxAsync(page.Locator(".home-board"));
        var front = await BoxAsync(page.Locator($"[data-area='{frontArea}']"));
        var side = await BoxAsync(page.Locator($"[data-area='{sideArea}']"));
        var rule = await RuleAsync(page);
        Assert.Equal(["2px", GazetteThemeTests.Ink], [rule[0], rule[1]]);
        Assert.Equal(board.Height, Pixels(rule[2]), 1.0);
        Assert.Equal((side.X - front.X - front.Width) / 2 + 1, -Pixels(rule[3]), 1.0);
    }

    public static async Task HaveNoRuleAsync(IPage page) => Assert.Equal("none", (await RuleAsync(page))[4]);

    private static async Task<string[]> RuleAsync(IPage page) => await page.Locator(".home-board").EvaluateAsync<string[]>("""
        board => {
            const rule = getComputedStyle(board, '::after');
            return [rule.borderInlineEndWidth, rule.borderInlineEndColor, rule.height, rule.marginInlineEnd, rule.content];
        }
        """);

    private static double Pixels(string length) => double.Parse(length.Replace("px", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} is not displayed.");
}
