extern alias frontend;

using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Search;
using Bdtheque.EndToEnd.Tests.Controls;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Search;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « L'album de vignettes » (visuel/dashboard/l-album-de-vignettes.md ;
/// visuel/fiche-album/declinaison-par-theme.md ; visuel/administration/declinaison-par-theme.md), in a browser: the pages of
/// the album under a teal header, their numbered pills astride their top edge; the fonts of the theme served by the
/// application.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class VignettesThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    internal static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };
    internal const string Teal = "rgb(15, 120, 136)";

    [Fact]
    public async Task Header_IsATealBand_WithTheLogoInWhite_InTheFontOfTheTitles()
    {
        var page = await OpenAsync(AppPaths.Home);

        await Assertions.Expect(page.Locator(".app-header").First).ToHaveCSSAsync("background-color", Teal);
        var logo = await page.Locator(".app-logo").First.EvaluateAsync<string[]>(
            "logo => [getComputedStyle(logo).fontFamily, getComputedStyle(logo).color]");
        Assert.StartsWith("\"Baloo 2\"", logo[0]);
        Assert.Equal("rgb(255, 255, 255)", logo[1]);
    }

    // The foot of every page: a band of teal painted across the whole screen without making it scroll sideways.
    [Fact]
    public async Task Footer_IsATealBand_AcrossTheScreen()
    {
        var page = await OpenAsync(AppPaths.Home);

        var footer = await page.Locator(".app-footer").EvaluateAsync<string[]>("""
            footer => [
                getComputedStyle(footer).borderImageSource,
                getComputedStyle(footer.querySelector('a')).color,
                String(parseFloat(getComputedStyle(footer).borderImageOutset.split(' ').at(-1)) >= innerWidth),
                String(document.documentElement.scrollWidth <= document.documentElement.clientWidth)]
            """);

        Assert.Equal([$"linear-gradient({Teal}, {Teal})", "rgb(255, 255, 255)", "true", "true"], footer);
    }

    // The pill of a page, « Page n · its subject », half above the top edge of its block. Its number is drawn by the theme, and
    // left out of what a screen reader says.
    [Fact]
    public async Task Pill_IsAstrideTheTopEdgeOfItsPage_AndGivesItsNumber()
    {
        var page = await OpenAsync(CasesPage.Path);
        var pill = page.Locator(".block-kicker").First;

        var edge = await pill.EvaluateAsync<double>("""
            pill => {
                const box = pill.getBoundingClientRect();
                return (pill.closest('.block').getBoundingClientRect().top - box.top) / box.height;
            }
            """);
        var number = await pill.EvaluateAsync<string>("pill => getComputedStyle(pill, '::before').content");

        Assert.InRange(edge, 0.4, 0.7);
        Assert.Equal("\"Page \" counter(album-page) \" · \" / \"\"", number);
    }

    [Theory]
    [InlineData("Baloo 2")]
    [InlineData("Nunito")]
    public async Task Page_UsesTheFontsOfTheTheme_ServedByTheApplication(string family)
    {
        var page = await OpenAsync(CasesPage.Path);

        Assert.True(await page.EvaluateAsync<bool>(
            "family => [...document.fonts].some(font => font.family.replaceAll('\"', '') === family && font.status === 'loaded')", family),
            $"No face of {family} was loaded from the Application.");
    }

    // The room above the title is that of the pill: a page without one, of an error here, has the same on its four sides.
    [Theory, InlineData(1440), InlineData(390)]
    public async Task PageWithoutPill_HasNoRoomForIt(int width)
    {
        const string Padding = "block => [getComputedStyle(block).paddingTop, getComputedStyle(block).paddingLeft]";
        var page = await OpenAsync(CasesPage.Path, width);
        var withPill = await page.Locator(".block:has(> header > .block-kicker)").First.EvaluateAsync<string[]>(Padding);
        await PageReadiness.GotoAsync(page, "/no-such-page");
        var withoutPill = await page.Locator(".app-main .block").First.EvaluateAsync<string[]>(Padding);

        Assert.Equal("26px", withPill[0]);
        Assert.Equal(withPill[1], withoutPill[1]);
        Assert.Equal(withoutPill[1], withoutPill[0]);
    }

    // The row of the record just saved (visuel/listes/declinaison-par-theme.md), read from its contracts: the rows of a list
    // only show it after a record is saved.
    [Fact]
    public async Task SavedRow_IsALightYellow_WithATealBar()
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

        Assert.Equal(["rgb(255, 240, 184)", Teal], colors);
    }

    private async Task<IPage> OpenAsync(string path, int width = 1440)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, new ViewportSize { Width = width, Height = Desktop.Height });
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

/// <summary>The dashboard as the first pages of the album.</summary>
[Collection(CollectionApplication.Name)]
public sealed class CollectionVignettesThemeTests(CollectionApplication application) : BrowserTest<CollectionApplication>(application)
{
    // The greeting and the counters are the first page: a single frame, side by side then one under the other.
    [Theory, InlineData(1440), InlineData(768), InlineData(414)]
    public async Task GreetingAndCounters_AreASinglePage(int width)
    {
        var page = await OpenAsync(width);

        var greeting = await BoxAsync(page.Locator("[data-area='greeting']"));
        var counters = await BoxAsync(page.Locator("[data-area='counters']"));

        if (width == 1440)
        {
            Assert.Equal(greeting.X + greeting.Width, counters.X, 0.5);
            Assert.Equal(greeting.Height, counters.Height, 0.5);
        }
        else
        {
            Assert.Equal(greeting.Y + greeting.Height, counters.Y, 0.5);
            Assert.Equal(greeting.Width, counters.Width, 0.5);
        }
    }

    // Each arrival is on the place of its number, which it leaves in sight under it.
    [Theory, InlineData(1440), InlineData(414), InlineData(320)]
    public async Task Arrival_IsOnItsPlace_WhoseNumberIsWrittenUnderIt(int width)
    {
        var page = await OpenAsync(width);
        var arrival = page.Locator(".dashboard-latest li").First;

        var place = await BoxAsync(arrival.Locator(".dashboard-slot"));
        var cover = await BoxAsync(arrival.Locator(".cover"));
        var number = arrival.Locator(".dashboard-slot-number");

        Assert.Equal(place.X + place.Width / 2, cover.X + cover.Width / 2, 4.0);
        Assert.Equal(place.Y + place.Height / 2, cover.Y + cover.Height / 2, 4.0);
        await Assertions.Expect(number).ToHaveTextAsync("N°\u00A02");
        Assert.True((await BoxAsync(number)).Y >= place.Y + place.Height, "The number is not under its place.");
    }

    // With the figures of thousands of albums, unlike the test collection.
    [Theory, InlineData(1440), InlineData(960), InlineData(768), InlineData(414), InlineData(320)]
    public async Task Counters_HoldOnOneLine_WithinTheirPage_AndTheirFigureWithinItsSticker(int width)
    {
        var page = await OpenAsync(width);

        var sizes = await page.Locator(".dashboard-counters").EvaluateAsync<double[]>("""
            counters => {
                const items = [...counters.children];
                const text = document.createRange();
                for (const item of items) {
                    item.style.rotate = 'none';
                    item.querySelector('strong').textContent = '12\u202F847';
                }
                const past = Math.max(...items.map(item => {
                    text.selectNodeContents(item);
                    return text.getBoundingClientRect().width - item.clientWidth;
                }));
                const block = counters.closest('.block').getBoundingClientRect();
                const tops = items.map(item => item.offsetTop);
                return [
                    past,
                    Math.max(...tops) - Math.min(...tops),
                    block.left - items[0].getBoundingClientRect().left,
                    items.at(-1).getBoundingClientRect().right - block.right];
            }
            """);

        Assert.True(sizes[0] <= 0, $"A figure goes {sizes[0]} px past its sticker.");
        Assert.Equal(0, sizes[1], 1.0);
        Assert.True(sizes[2] < 0 && sizes[3] < 0, "The counters go past their page.");
        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The home page scrolls sideways.");
    }

    // A sticker hovered straightens and rises, then lies askew again.
    [Fact]
    public async Task ArrivalHovered_StraightensAndRaisesItsSticker()
    {
        var page = await NewPageAsync(ThemeCatalog.Vignettes.Key, new BrowserNewContextOptions { ReducedMotion = ReducedMotion.NoPreference });
        await page.GotoAsync(AppPaths.Home);
        var arrival = page.Locator(".dashboard-latest li").First;
        var cover = arrival.Locator(".cover");
        await Assertions.Expect(cover).ToHaveCSSAsync("rotate", "-2deg");

        await arrival.GetByRole(AriaRole.Link).First.HoverAsync();

        await Assertions.Expect(cover).ToHaveCSSAsync("rotate", "0deg");
        await Assertions.Expect(cover).ToHaveCSSAsync("translate", "0px -4px");

        await page.Mouse.MoveAsync(0, 0);

        await Assertions.Expect(cover).ToHaveCSSAsync("rotate", "-2deg");
    }

    // The reader who asks for fewer animations keeps the stickers as they were pasted.
    [Fact]
    public async Task ArrivalHovered_WithFewerAnimations_KeepsItsStickerAskew()
    {
        var page = await NewPageAsync(ThemeCatalog.Vignettes.Key);
        await page.GotoAsync(AppPaths.Home);
        var arrival = page.Locator(".dashboard-latest li").First;

        await arrival.GetByRole(AriaRole.Link).First.HoverAsync();

        await Assertions.Expect(arrival.Locator(".cover")).ToHaveCSSAsync("rotate", "-2deg");
    }

    private async Task<IPage> OpenAsync(int width)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} is not displayed.");
}

/// <summary>
/// The records and the lists as pages of the album (visuel/fiche-album/declinaison-par-theme.md): the visual of a record on a
/// sticker, dotted lines, and the pill of a page clear of what is above it.
/// </summary>
[Collection(RecordsApplication.Name)]
public sealed class RecordsVignettesThemeTests(RecordsApplication application) : BrowserTest<RecordsApplication>(application)
{
    private const string EmptyPlace = "rgb(157, 184, 189)";

    // The white edge is that of the visual itself, a generic one included, whose stripes would otherwise cover it.
    [Theory, InlineData(true), InlineData(false)]
    public async Task RecordVisual_IsAStickerWithAWhiteEdge_LaidAskew(bool hasCover)
    {
        var page = await OpenAsync(AppPaths.Album(hasCover ? Application.AlbumId : Application.CataloguedAlbumId), 1440);
        var cover = page.Locator(".record-visual .cover").First;

        await Assertions.Expect(cover).ToHaveCSSAsync("rotate", "-2deg");
        await Assertions.Expect(cover).ToHaveCSSAsync("padding", "10px");
        await Assertions.Expect(cover).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");
        Assert.Equal(hasCover, await cover.EvaluateAsync<bool>("cover => cover.localName === 'img'"));
        if (!hasCover)
        {
            await Assertions.Expect(cover).ToHaveCSSAsync("background-clip", "content-box, border-box");
        }
    }

    // The covers of a list stay straight (choix-implementation/socle/themes.md), its lines dotted.
    [Fact]
    public async Task List_HasDottedLines_AndStraightCovers()
    {
        var page = await OpenAsync(AppPaths.Series, 1440);

        var row = page.Locator(".series-row:not(.series-row-head)").First;
        await Assertions.Expect(row).ToHaveCSSAsync("border-bottom", $"2px dotted {EmptyPlace}");
        await Assertions.Expect(row.Locator(".cover").First).ToHaveCSSAsync("rotate", "none");
    }

    [Fact]
    public async Task RestOfSeries_IsFramedInDashes()
    {
        var page = await OpenAsync(AppPaths.Album(Application.AlbumId), 1440);

        await Assertions.Expect(page.Locator(".series-albums")).ToHaveCSSAsync("border", $"2px dashed {EmptyPlace}");
    }

    [Theory, InlineData(1440), InlineData(768), InlineData(390), InlineData(320)]
    public async Task Pills_StayWithinTheirPage_ClearOfThePreviousOne(int width)
    {
        string[] records =
        [
            AppPaths.Album(Application.AlbumId),
            AppPaths.SeriesRecord(Application.SeriesId),
            AppPaths.AuthorRecord(Application.AuthorId),
            AppPaths.UniverseRecord(Application.UniverseId),
        ];
        foreach (var path in records)
        {
            var page = await OpenAsync(path, width);

            var faults = await page.EvaluateAsync<string[]>("""
                () => {
                    const blocks = [...document.querySelectorAll('.app-main .block')].filter(block => block.querySelector('.block-kicker'));
                    return blocks.flatMap((block, index) => {
                        const pill = block.querySelector('.block-kicker').getBoundingClientRect();
                        const box = block.getBoundingClientRect();
                        const previous = blocks[index - 1]?.getBoundingClientRect().bottom ?? -Infinity;
                        return pill.right > box.right || pill.left < box.left || pill.top < previous + 4
                            ? [block.querySelector('.block-kicker').textContent.trim()] : [];
                    });
                }
                """);

            Assert.True(faults.Length == 0, $"{path}: {string.Join(", ", faults)}");
            Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), $"{path} scrolls sideways.");
        }
    }

    private async Task<IPage> OpenAsync(string path, int width)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

/// <summary>
/// The administration as pages of the album (visuel/administration/declinaison-par-theme.md): the icons of the records on round
/// stickers, dotted lines, and the pills clear of what is above them.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed partial class AdministrationVignettesThemeTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    private const string EmptyPlace = "rgb(157, 184, 189)";

    // The pill covers thirteen pixels of the gap above its block; this is what must be left to tell it from the line above.
    private const double MinimumRoom = 10;

    [Fact]
    public async Task Home_HasRoundStickersWithAWhiteEdge_AndDottedLines()
    {
        var page = await OpenAsync(AppPaths.AdminHome, 1440);

        var chip = page.Locator(".admin-record-chip").First;
        await Assertions.Expect(chip).ToHaveCSSAsync("border-radius", "50%");
        await Assertions.Expect(chip).ToHaveCSSAsync("box-shadow", WhiteEdge());
        await Assertions.Expect(page.Locator(".admin-rows > li").First).ToHaveCSSAsync("border-bottom", $"2px dotted {EmptyPlace}");
        await Assertions.Expect(page.Locator(".admin-record").First).ToHaveCSSAsync("border", $"2px dashed {EmptyPlace}");
    }

    // A new series has no date to set its first block apart from its title, then from the error of its saving: the pill of the
    // block, half above it, stays clear of both.
    [Theory, InlineData(1440), InlineData(390), InlineData(320)]
    public async Task NewRecord_KeepsThePillOfItsFirstPage_ClearOfItsTitleAndOfTheErrorOfItsSaving(int width)
    {
        var page = await OpenAsync(AppPaths.AdminNewSeries, width);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        Assert.True(await RoomAboveFirstPillAsync(page, ".entry-form-heading") >= MinimumRoom, "The pill touches the title.");

        // Without anything entered, there is nothing to create (visuel/saisie-album/contenu.md, #909).
        await page.Locator("#series-notes").FillAsync("À compléter.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer la série" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();

        Assert.True(await RoomAboveFirstPillAsync(page, ".entry-form-problem .error-message") >= MinimumRoom, "The pill touches the error.");
        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The form scrolls sideways.");
    }

    // In the replay of a saved search and on the screen of a saved search of the administration, the breadcrumb is in the grid of the
    // blocks, whose gap leaves room for their pills: only the margin it has under it on every other page keeps it from the title.
    [Theory, InlineData(1440), InlineData(390)]
    public async Task Breadcrumb_OfTheAdvancedSearch_IsAtItsOrdinaryMarginFromTheTitle(int width)
    {
        using var api = Application.CreateApiClient();
        var searches = await api.GetFromJsonAsync<Page<SavedSearchListItem>>("/catalog/saved-searches?pageSize=100");
        var search = Assert.Single(searches!.Items, search => search.Name == "Albums par titre").Id;

        var page = await OpenAsync(AppPaths.AdminSavedSearches, width);
        var margin = await page.Locator(".breadcrumb").EvaluateAsync<double>("breadcrumb => parseFloat(getComputedStyle(breadcrumb).marginBottom)");

        foreach (var path in new[] { new SavedSearchReplayAddress(search).Href(), AppPaths.AdminEditSavedSearch(search) })
        {
            await PageReadiness.GotoAsync(page, path);
            var room = await page.EvaluateAsync<double>("""
                () => (document.querySelector('.saved-search-replay-heading') ?? document.querySelector('.list-heading')).getBoundingClientRect().top
                    - document.querySelector('.breadcrumb').getBoundingClientRect().bottom
                """);
            Assert.Equal(margin, room, 0.5);
        }
    }

    [GeneratedRegex(@"^rgb\(255, 255, 255\) 0px 0px 0px 3px,")]
    private static partial Regex WhiteEdge();

    private static async Task<double> RoomAboveFirstPillAsync(IPage page, string above) =>
        await page.EvaluateAsync<double>("""
            above => document.querySelector('.app-main .block-kicker').getBoundingClientRect().top
                - document.querySelector(above).getBoundingClientRect().bottom
            """, above);

    private async Task<IPage> OpenAsync(string path, int width)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

/// <summary>The merge of two records: the value retained, white on the cream of its page, apart from the one beside it.</summary>
[Collection(MergeApplication.Name)]
public sealed class MergeVignettesThemeTests(MergeApplication application) : BrowserTest<MergeApplication>(application)
{
    [Fact]
    public async Task ValueRetained_IsOnWhite_TheOtherOnItsPage()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, VignettesThemeTests.Desktop);
        await ApplicationHost.SignInAsync(page, $"{AppPaths.AdminMergeAuthors}?author={Application.Gotlib.Id}&other={Application.MarcelGotlib.Id}");
        await PageReadiness.WaitAsync(page);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var biography = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Biographie" });
        await biography.Locator("input[value=First]").CheckAsync();

        await Assertions.Expect(biography.Locator(".merge-choice-option[data-selected]")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");
        var other = biography.Locator(".merge-choice-option:not([data-selected])");
        await Assertions.Expect(other).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
        await Assertions.Expect(other).ToHaveCSSAsync("border-color", VignettesThemeTests.Teal);
    }
}

/// <summary>The welcome screen of an empty collection: the empty sheet of the album.</summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionVignettesThemeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    // Beside the texts on a wide screen, under them otherwise; its eight places on two lines, the pack within the page.
    [Theory, InlineData(1440, true), InlineData(960, true), InlineData(768, false), InlineData(414, false), InlineData(320, false)]
    public async Task EmptySheet_HasTwoLinesOfPlaces_AndItsPack_BesideOrUnderTheTexts(int width, bool beside)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Vignettes.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        await page.EvaluateAsync("() => document.fonts.ready");

        var text = await BoxAsync(page.Locator(".empty-collection-text"));
        var sheet = await BoxAsync(page.Locator(".empty-collection-sheet"));
        var pack = await BoxAsync(page.Locator(".sheet-pack"));
        var block = await BoxAsync(page.Locator("[data-area='main']"));
        var lines = await page.Locator(".sheet-slot").EvaluateAllAsync<double[]>("slots => slots.map(slot => slot.offsetTop)");

        Assert.Equal(beside, sheet.X >= text.X + text.Width);
        Assert.Equal(!beside, sheet.Y >= text.Y + text.Height);
        Assert.Equal(2, lines.Distinct().Count());
        Assert.True(pack.X + pack.Width <= block.X + block.Width, "The pack goes past its page.");
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} is not displayed.");
}
