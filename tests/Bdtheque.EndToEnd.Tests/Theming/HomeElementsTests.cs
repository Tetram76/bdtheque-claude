extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>What a single theme adds to the home page of a collection, as its mockup shows it (visuel/dashboard/).</summary>
[Collection(CollectionApplication.Name)]
public sealed class CollectionHomeElementsTests(CollectionApplication application) : BrowserTest<CollectionApplication>(application)
{
    [Theory, InEachTheme]
    public async Task PageNumber_Imprint_Shelved_LinkToTheAlbum_AndStand_AreShownByTheirThemeOnly(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Desktop));

        Assert.Equal(theme == ThemeCatalog.Planche.Key, await page.Locator(".footer-page-number").IsVisibleAsync());
        Assert.Equal(theme == ThemeCatalog.Fanzine.Key, await page.Locator(".footer-imprint").IsVisibleAsync());
        Assert.Equal(theme == ThemeCatalog.Librairie.Key, await page.Locator(".dashboard-shelved").First.IsVisibleAsync());
        Assert.Equal(theme == ThemeCatalog.Couverture.Key, await page.Locator(".dashboard-spotlight-link").IsVisibleAsync());
        Assert.Equal(theme == ThemeCatalog.Festival.Key, await page.Locator(".dashboard-spotlight-edition .dashboard-stand").IsVisibleAsync());
        Assert.Equal(theme == ThemeCatalog.Festival.Key, await page.Locator(".dashboard-latest .dashboard-stand").First.IsVisibleAsync());
    }

    [Theory, InEachTheme]
    public async Task Footer_HasTheRuleOfTheMockupOfItsTheme(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Desktop));

        var rule = await page.Locator(".app-footer").EvaluateAsync<string>("""
            footer => {
                const style = getComputedStyle(footer);
                return `${style.borderTopWidth} ${style.borderTopStyle} ${style.borderTopColor}`;
            }
            """);

        // The other themes keep the common thin rule, or, for the bookshop and the album of stickers, the band of their own tests.
        var expected = theme switch
        {
            "gazette" => "2px solid rgb(43, 16, 48)",
            "festival" => "2px solid rgb(27, 35, 80)",
            "fanzine" => "2px dashed rgb(0, 107, 170)",
            _ => null
        };
        if (expected is null)
        {
            Assert.DoesNotContain("2px", rule, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(expected, rule);
        }
    }

    [Theory, InEachTheme]
    public async Task Smartphone_NeverScrollsSideways(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Smartphone));

        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The home page scrolls sideways.");
    }

    [Theory, InlineData(1440, "38px"), InlineData(414, "22px")]
    public async Task Planche_Counters_AreCenteredInBold_AndTheLatestAlbumsNamedInASmallerBold(int width, string figureSize)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Planche.Key, new ViewportSize { Width = width, Height = 900 });
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        Assert.Equal(["center", "15px", "700"], await StylesAsync(page.Locator(".dashboard-counters li").First));
        Assert.Equal(["center", figureSize, "900"], await StylesAsync(page.Locator(".dashboard-counters strong").First));
        Assert.Equal(["start", "13px", "700"], await StylesAsync(page.Locator(".dashboard-latest li > div > a").First));
        Assert.Equal(["start", "12px", "400"], await StylesAsync(page.Locator(".dashboard-latest-date").First));
    }

    // With the figures of thousands of albums, and as many arrivals as the home page presents, unlike the test collection.
    [Theory, InlineData(1440), InlineData(768), InlineData(414), InlineData(320)]
    public async Task Planche_CountersHoldInTheirInset_AndTheLinkToTheAlbumsNeverCoversADate(int width)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, new ViewportSize { Width = width, Height = 900 }));

        var overflow = await page.EvaluateAsync<double>("""
            () => {
                const text = element => {
                    const range = document.createRange();
                    range.selectNodeContents(element);
                    return range.getBoundingClientRect();
                };
                const counters = [...document.querySelectorAll('.dashboard-counters li')];
                for (const counter of counters) {
                    counter.style.rotate = 'none';
                    counter.querySelector('strong').textContent = '2\u202F847';
                }
                return Math.max(...counters.map(counter => text(counter).width - counter.clientWidth));
            }
            """);
        var covered = await page.EvaluateAsync<double>("""
            () => {
                const list = document.querySelector('.dashboard-latest');
                const arrivals = [...list.children];
                for (let index = arrivals.length; index < 6; index++)
                    list.append(arrivals[index % arrivals.length].cloneNode(true));
                const dates = [...document.querySelectorAll('.dashboard-latest-date')].map(date => date.getBoundingClientRect().bottom);
                return Math.max(...dates) - document.querySelector('.dashboard-caption').getBoundingClientRect().top;
            }
            """);

        Assert.True(overflow <= 0, $"A counter goes {overflow} px past its inset.");
        Assert.True(covered <= 0, $"The link to the albums covers {covered} px of a date.");
    }

    [Fact]
    public async Task Planche_Help_IsInThePinkOfTheCases()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, HomeElements.Desktop));

        await Assertions.Expect(page.Locator(".header-help")).ToHaveCSSAsync("background-color", "rgb(244, 131, 174)");
    }

    // With a title and a summary longer than those of the test collection. A narrow tablet has the smallest cover of all.
    [Theory]
    [InlineData(1440, 1 / 3.0, true)]
    [InlineData(1280, 1 / 3.0, true)]
    [InlineData(1024, 1 / 3.0, true)]
    [InlineData(768, 0.45, false)]
    [InlineData(767, 1 / 3.0, true)]
    [InlineData(414, 0.4, false)]
    [InlineData(360, 0.4, false)]
    [InlineData(320, 0.4, false)]
    public async Task Magazine_Tag_LeavesMostOfTheCoverInSight_WhateverItsTexts(int width, double hiddenAtMost, bool withSummary)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Magazine.Key, new ViewportSize { Width = width, Height = 900 }));

        // Measured upright: the box of a tilted element is larger than what it hides.
        var hidden = await page.EvaluateAsync<double>("""
            () => {
                const spotlight = document.querySelector("[data-area='spotlight']");
                const tag = spotlight.querySelector('.dashboard-spotlight > div');
                spotlight.querySelector('.dashboard-spotlight-album a').textContent = 'Les enquêtes de la rue des marins perdus '.repeat(4);
                spotlight.querySelector('.dashboard-spotlight-edition a').textContent = 'Les éditions du bout du quai '.repeat(4);
                spotlight.querySelector('.dashboard-spotlight-summary').textContent = 'Un marin disparaît, une malle voyage seule. '.repeat(10);
                document.querySelector(".home-board > [data-area='cover']").style.rotate = tag.style.rotate = 'none';
                const cover = spotlight.querySelector('.cover').getBoundingClientRect();
                const over = tag.getBoundingClientRect();
                const overlap = (start, end) => Math.max(0, Math.min(cover[end], over[end]) - Math.max(cover[start], over[start]));
                return overlap('left', 'right') * overlap('top', 'bottom') / (cover.width * cover.height);
            }
            """);

        Assert.InRange(hidden, 0.01, hiddenAtMost);
        Assert.Equal(withSummary, await page.Locator(".dashboard-spotlight-summary").IsVisibleAsync());
        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The home page scrolls sideways.");
    }

    [Theory]
    [InlineData(1440, true, 0)]
    [InlineData(1440, false, 0.999)]
    [InlineData(414, true, 0.999)]
    [InlineData(414, false, 0)]
    public async Task Fanzine_Tape_IsAcrossTheTopEdgeOfEachCover_WhateverItsFormat(int width, bool landscape, double drawn)
    {
        var blank = await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, new ViewportSize { Width = width, Height = 900 });
        await Tape.DrawAlwaysAsync(blank, drawn);
        var page = await HomeElements.OpenAsync(blank);
        await Tape.GiveCoversTheFormatAsync(page, landscape);

        var edges = await Tape.EdgesUnderAsync(page.Locator(":is(.dashboard-spotlight, .dashboard-latest) .cover-slot"));

        Assert.True(edges.Length > 1, "The spotlight and the latest arrivals have no cover.");
        Assert.All(edges, edge => Assert.InRange(edge, 0.25, 0.75));
        var offsets = await Tape.OffsetsFromTheMiddleAsync(page.Locator(":is(.dashboard-spotlight, .dashboard-latest) .cover-slot"));
        Assert.All(offsets, offset => Assert.InRange(offset, 0, Tape.FurthestFromTheMiddle));
    }

    // Of the themes that lay the covers in a grid only, hence no row per offered theme: the bookshop stands its covers on a shelf
    // (LibrairieThemeTests), and the others have no grid of covers.
    [Theory]
    [InlineData("couverture", 1440), InlineData("couverture", 414)]
    [InlineData("planche", 1440), InlineData("planche", 414)]
    [InlineData("fanzine", 1440), InlineData("fanzine", 414)]
    [InlineData("vignettes", 1440), InlineData("vignettes", 414)]
    public async Task LatestArrivals_OfARow_HaveTheirTitlesAligned_AndTheirCoversCentred_WhateverTheirFormat(string gridTheme, int width)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(gridTheme, new ViewportSize { Width = width, Height = 900 }));
        await Tape.GiveCoversTheFormatAsync(page, landscape: false);
        await Tape.GiveCoversTheFormatAsync(page, landscape: true, ".dashboard-latest li:nth-child(2) .cover");
        // A title on one line beside longer ones, whose publisher follows it all the same.
        await page.Locator(".dashboard-latest li:nth-child(1) > div > a").EvaluateAsync("link => link.textContent = 'Un titre assez long pour passer à la ligne'");
        await page.Locator(".dashboard-latest li:nth-child(2) > div > a").EvaluateAsync("link => link.textContent = 'Court'");

        // For the first two entries, side by side at any width: the top of the entry, the middle of the cover, the top and the
        // bottom of the title, the top of the mention.
        var entries = await page.Locator(".dashboard-latest li:nth-child(-n+2)").EvaluateAllAsync<double[][]>("""
            entries => entries.map(entry => {
                const cover = entry.querySelector('.cover').getBoundingClientRect();
                const title = entry.querySelector('div > a').getBoundingClientRect();
                return [entry.getBoundingClientRect().top, cover.top + cover.height / 2, title.top, title.bottom,
                    entry.querySelector('.dashboard-muted').getBoundingClientRect().top];
            })
            """);

        Assert.Equal(2, entries.Length);
        var (upright, horizontal) = (entries[0], entries[1]);
        Assert.Equal(upright[0], horizontal[0], 1.0);
        Assert.Equal(upright[1], horizontal[1], 2.0);
        Assert.Equal(upright[2], horizontal[2], 1.0);
        Assert.Equal(upright[4] - upright[3], horizontal[4] - horizontal[3], 1.0);
    }

    // The generic visual of an edition à l'italienne, which the test collection does not have: as large as the slot of the cover
    // of the magazine allows, in the proportions of a horizontal cover (fonctionnel/regles-metier/visuel-par-defaut.md, #830).
    [Theory, InlineData(1440), InlineData(1024), InlineData(768), InlineData(414), InlineData(320)]
    public async Task Magazine_HorizontalGenericVisual_FillsTheSlotOfTheCover_WithoutGoingPastIt(int width)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Magazine.Key, new ViewportSize { Width = width, Height = 900 }));

        var sizes = await page.EvaluateAsync<double[]>("""
            () => {
                const cover = document.querySelector("[data-area='spotlight'] .cover");
                const visual = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
                // The scope of the isolated styles of the component, which the application writes on every cover.
                for (const { name } of cover.attributes)
                    if (name.startsWith('b-'))
                        visual.setAttribute(name, '');
                visual.setAttribute('class', 'cover cover-generic cover-landscape');
                visual.setAttribute('viewBox', '0 0 40 30');
                cover.replaceWith(visual);
                const slot = visual.parentElement;
                return [visual.clientWidth, visual.clientHeight, slot.clientWidth, slot.clientHeight];
            }
            """);

        Assert.Equal(4 / 3.0, sizes[0] / sizes[1], 0.05);
        Assert.InRange(sizes[0], 1, sizes[2]);
        Assert.InRange(sizes[1], 1, sizes[3]);
        Assert.True(sizes[2] - sizes[0] <= 40 || sizes[3] - sizes[1] <= 40,
            $"The visual, {sizes[0]} by {sizes[1]} px, does not fill its slot of {sizes[2]} by {sizes[3]} px.");
    }

    [Fact]
    public async Task Magazine_LinkOfTheTag_IsWholeOnceReachedByTheKeyboard()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Magazine.Key, HomeElements.Desktop));
        var album = page.Locator(".dashboard-spotlight-album");
        await album.Locator("a").EvaluateAsync("link => link.textContent = 'Les enquêtes de la rue des marins perdus '.repeat(4)");
        Assert.True(await IsCutAsync(album), "A long title is not cut.");

        await page.Keyboard.PressAsync("Tab");
        await album.Locator("a").FocusAsync();

        Assert.False(await IsCutAsync(album), "The focused link is still cut, with its outline.");

        static async Task<bool> IsCutAsync(ILocator text) => await text.EvaluateAsync<bool>(
            "text => getComputedStyle(text).overflow !== 'visible' && text.scrollHeight > text.clientHeight");
    }

    [Fact]
    public async Task Magazine_Counters_AreInBold_CloseToOneAnother()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Magazine.Key, HomeElements.Desktop));

        Assert.Equal(["8px", "6px 12px", "800"], await page.Locator(".dashboard-counters").EvaluateAsync<string[]>("""
            counters => {
                const counter = getComputedStyle(counters.querySelector("[data-counter='series']"));
                return [getComputedStyle(counters).columnGap, counter.padding, counter.fontWeight];
            }
            """));
    }

    private static async Task<string[]> StylesAsync(ILocator text) => await text.EvaluateAsync<string[]>(
        "text => { const { textAlign, fontSize, fontWeight } = getComputedStyle(text); return [textAlign, fontSize, fontWeight]; }");

    [Fact]
    public async Task Librairie_PlateAndCounters_AreASingleSheet()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Librairie.Key, HomeElements.Desktop));

        var plate = await HomeElements.BoxAsync(page.Locator(".dashboard-door"));
        var counters = await HomeElements.BoxAsync(page.Locator(".dashboard-counters"));

        Assert.Equal(plate.Y + plate.Height, counters.Y, 0.5);
    }

    // With the date of the widest digits, which the font of the handwriting does not draw all of the same width.
    [Theory, InlineData(1440), InlineData(1024), InlineData(768), InlineData(414), InlineData(360), InlineData(320)]
    public async Task Librairie_DateOfAnArrival_HoldsOnOneLineOfItsCard_WithItsMention(int width)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Librairie.Key, new ViewportSize { Width = width, Height = 900 }));
        var date = page.Locator(".dashboard-latest-date").First;
        Assert.Equal("Mis en rayon le\u00A012/10/2026", await date.InnerTextAsync());

        var linesAndPastTheCard = await date.EvaluateAsync<double[]>("""
            date => {
                const range = document.createRange();
                let past = -Infinity, lines = 0;
                for (const digit of '0123456789') {
                    date.lastChild.data = `${digit}${digit}/${digit}${digit}/${digit.repeat(4)}`;
                    range.selectNodeContents(date);
                    lines = Math.max(lines, new Set([...range.getClientRects()].map(line => Math.round(line.top))).size);
                    past = Math.max(past, range.getBoundingClientRect().right - date.closest('li').getBoundingClientRect().right);
                }
                return [lines, past];
            }
            """);

        Assert.Equal(1, linesAndPastTheCard[0]);
        Assert.True(linesAndPastTheCard[1] <= 0, $"The date goes {linesAndPastTheCard[1]} px past its card.");
    }
}

/// <summary>The home page of an empty collection, as the mockup of each theme lays it out (visuel/dashboard/, Collection vide).</summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionHomeElementsTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    [Theory, InEachTheme]
    public async Task Smartphone_NeverScrollsSideways(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Smartphone));

        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The home page scrolls sideways.");
    }

    [Theory, InEachTheme]
    public async Task CallToTheAdministration_IsPaintedAboveItsBlock(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Desktop));

        // What the reader sees and clicks at the middle of the text and of the button: never the drawing of the block.
        Assert.All(await page.Locator(".empty-collection-start > *").EvaluateAllAsync<bool[]>("""
            elements => elements.map(element => {
                element.scrollIntoView({ block: 'center' });
                const box = element.getBoundingClientRect();
                return element.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
            })
            """), Assert.True);
    }

    [Theory, InEachTheme]
    public async Task ThreeLists_HoldOnOneLine_OnASmartphone(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Smartphone));

        // Within a pixel or two: the paper cut-outs of the fanzine are tilted.
        var tops = await page.Locator("ul.empty-collection-links li").EvaluateAllAsync<double[]>(
            "items => items.map(item => item.getBoundingClientRect().top)");
        Assert.Equal(3, tops.Length);
        Assert.InRange(tops.Max() - tops.Min(), 0, 4);
    }

    // The links drawn as buttons follow the smallest size of a button on a smartphone (visuel/charte-graphique/
    // convivialite-et-efficacite.md); those of the gazette are links of its text. The height before any tilt.
    [Theory, InEachTheme]
    public async Task ButtonsToTheLists_AreHighEnoughForAFinger_OnASmartphone(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Smartphone));

        var heights = await page.Locator(".empty-collection-links a").EvaluateAllAsync<double[]>("""
            links => links.filter(link => getComputedStyle(link).backgroundColor !== 'rgba(0, 0, 0, 0)').map(link => link.offsetHeight)
            """);

        Assert.Equal(theme == ThemeCatalog.Gazette.Key ? 0 : 4, heights.Length);
        Assert.All(heights, height => Assert.True(height >= 40, $"A button is only {height} px high."));
    }

    [Fact]
    public async Task Planche_ThreeLists_HoldOnOneLine_OnANarrowSmartphone()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, new() { Width = 360, Height = 900 }));

        var tops = await page.Locator("ul.empty-collection-links li").EvaluateAllAsync<double[]>(
            "items => items.map(item => item.getBoundingClientRect().top)");
        Assert.Equal(3, tops.Length);
        Assert.Single(tops.Distinct());
    }

    [Theory, InlineData(1440), InlineData(1024), InlineData(768), InlineData(414), InlineData(360), InlineData(320)]
    public async Task Librairie_ArrowOfAPlaque_StaysOnTheLineOfItsName_WithinThePlaque(int width)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Librairie.Key, new() { Width = width, Height = 900 }));

        var held = await page.Locator(".empty-collection-links a").EvaluateAllAsync<bool[]>("""
            links => links.map(link => {
                const arrow = link.querySelector('.empty-collection-arrow').getBoundingClientRect();
                const name = document.createRange();
                name.selectNodeContents([...link.childNodes].find(node => node.nodeType === Node.TEXT_NODE && node.data.trim()));
                const right = link.getBoundingClientRect().right - parseFloat(getComputedStyle(link).paddingRight);
                return arrow.width > 0 && Math.abs(arrow.top - name.getBoundingClientRect().top) < 2 && arrow.right <= right + 0.5;
            })
            """);

        Assert.Equal(4, held.Length);
        Assert.All(held, Assert.True);
    }

    [Fact]
    public async Task Planche_MentionOfTheLogin_IsInTheCornerOfItsCase()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, HomeElements.Desktop));

        var block = await HomeElements.BoxAsync(page.Locator("[data-area='start']"));
        var mention = await HomeElements.BoxAsync(page.Locator(".empty-collection-start .empty-collection-aside"));

        Assert.InRange(Math.Abs(block.X + block.Width - (mention.X + mention.Width)), 0, 6);
        Assert.InRange(Math.Abs(block.Y + block.Height - (mention.Y + mention.Height)), 0, 6);
    }

    [Theory, InlineData(1440, true), InlineData(768, true), InlineData(414, false), InlineData(320, false)]
    public async Task Planche_Shelf_OpensWithTheFirstVolume_BeforeThePlacesOfTheOthers(int width, bool besideTheTexts)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, new() { Width = width, Height = 900 }));

        var text = await HomeElements.BoxAsync(page.Locator(".empty-collection-text"));
        var lead = await HomeElements.BoxAsync(page.Locator(".empty-collection-lead"));
        var shelf = await HomeElements.BoxAsync(page.Locator(".empty-collection-shelf"));
        var volume = await HomeElements.BoxAsync(page.Locator(".shelf-book"));
        var place = await HomeElements.BoxAsync(page.Locator(".shelf-slot").First);

        Assert.True(volume.X < place.X, "The first volume is not at the start of the shelf.");
        Assert.True(volume.X >= shelf.X && volume.Y >= shelf.Y, "The first volume sticks out of the shelf.");
        Assert.Equal("Tome 1", await page.Locator(".shelf-title").InnerHTMLAsync());
        // Up to the end of the case: from its middle beside the texts, on its whole width under them.
        Assert.Equal(text.X + text.Width, shelf.X + shelf.Width, 1.0);
        Assert.Equal(besideTheTexts, shelf.X >= lead.X + lead.Width);
        Assert.Equal(!besideTheTexts, Math.Abs(shelf.Width - text.Width) < 1);
    }

    [Fact]
    public async Task Planche_Cases_AreCloserOnASmartphone()
    {
        var wide = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, HomeElements.Desktop));
        var narrow = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Planche.Key, HomeElements.Smartphone));

        Assert.Equal("26px", await RowGapAsync(wide));
        Assert.Equal("14px", await RowGapAsync(narrow));

        static async Task<string> RowGapAsync(IPage page) =>
            await page.Locator(".home-board").EvaluateAsync<string>("board => getComputedStyle(board).rowGap");
    }

    [Fact]
    public async Task Couverture_FirstAlbum_IsBesideTheTexts_AndAboveThemOnASmartphone()
    {
        var wide = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, HomeElements.Desktop));
        var narrow = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Couverture.Key, HomeElements.Smartphone));

        var (album, badge, title) = await PlacesAsync(wide);
        Assert.True(album.X > title.X + title.Width, "The place of the first album is not beside the title.");
        Assert.True(badge.Y + badge.Height <= title.Y, "The badge is not above the title.");

        (album, badge, title) = await PlacesAsync(narrow);
        Assert.True(album.Y + album.Height <= badge.Y, "The place of the first album is not above the badge.");
        Assert.True(badge.Y + badge.Height <= title.Y, "The badge is not above the title.");
    }

    // The four buttons open a page, as the one of the administration does: all five say so by the same arrow.
    [Theory, InEachTheme]
    public async Task EveryButton_HasItsArrow(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, HomeElements.Desktop));

        var labels = await page.Locator(".empty-collection-links a, .empty-collection-start a").EvaluateAllAsync<string[]>(
            "links => links.map(link => link.innerText.trim())");

        Assert.Equal(5, labels.Length);
        Assert.All(labels, label => Assert.EndsWith("→", label));
    }

    [Fact]
    public async Task Magazine_Editorial_ItsNoteIsMuted_AndTheCrossOfItsFramePale()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Magazine.Key, HomeElements.Desktop));

        await Assertions.Expect(page.Locator(".empty-collection-text .empty-collection-aside")).ToHaveCSSAsync("color", "rgb(92, 92, 92)");
        await Assertions.Expect(page.Locator(".empty-collection-cover-frame path").First).ToHaveCSSAsync("stroke", "rgb(201, 193, 178)");
        await Assertions.Expect(page.Locator("ul.empty-collection-links")).ToHaveCSSAsync("column-gap", "8px");
    }

    [Theory, InEachTheme]
    public async Task NarrowestSmartphone_NeverScrollsSideways(string theme)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(theme, new() { Width = 320, Height = 900 }));

        Assert.False(await CouvertureThemeTests.ScrollsSidewaysAsync(page), "The home page scrolls sideways.");
    }

    // On one line with the rest of the foot, or, for lack of room on a smartphone, alone on the line under it.
    [Theory, InlineData(1440, true), InlineData(768, true), InlineData(414, false), InlineData(360, false), InlineData(320, false)]
    public async Task Fanzine_Imprint_IsInTheFoot(int width, bool onTheLineOfTheFoot)
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, new() { Width = width, Height = 900 }));

        var imprint = await HomeElements.BoxAsync(page.Locator(".footer-imprint"));
        var administration = await HomeElements.BoxAsync(page.Locator(".footer-administration"));

        Assert.Equal("Imprimé en deux couleurs et demie", (await page.Locator(".footer-imprint").InnerTextAsync()).Trim());
        Assert.Equal(onTheLineOfTheFoot, imprint.Y < administration.Y + administration.Height);
        Assert.Equal(onTheLineOfTheFoot, imprint.X + imprint.Width < administration.X);
    }

    [Fact]
    public async Task Fanzine_WelcomeText_IsAsNarrowAsAPageOfText_AndTheButtonsAreClose()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, HomeElements.Desktop));

        // In the characters of its font, as the rule of the mockup: the width of a « 0 ».
        var characters = await page.Locator("[data-area='main'] .empty-collection-lead + p").EvaluateAsync<double>("""
            text => {
                const digit = document.createElement('span');
                digit.style.cssText = 'position: absolute; inline-size: 1ch';
                text.append(digit);
                const width = digit.getBoundingClientRect().width;
                digit.remove();
                return text.getBoundingClientRect().width / width;
            }
            """);
        Assert.InRange(characters, 40, 58.1);
        var text = await HomeElements.BoxAsync(page.Locator("[data-area='browse'] p:visible").First);
        var lists = await HomeElements.BoxAsync(page.Locator("ul.empty-collection-links"));
        var search = await HomeElements.BoxAsync(page.Locator("p.empty-collection-links"));
        Assert.Equal(14, lists.Y - (text.Y + text.Height), 1.0);
        Assert.Equal(14, search.Y - (lists.Y + lists.Height), 1.0);
    }

    [Fact]
    public async Task Fanzine_PlaceOfTheCover_StandsBesideTheMasthead()
    {
        var page = await HomeElements.OpenAsync(await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, HomeElements.Desktop));

        var place = await HomeElements.BoxAsync(page.Locator(".empty-collection-paste"));
        var title = await HomeElements.BoxAsync(page.Locator("[data-area='main'] .block-title"));

        Assert.True(place.X > title.X + title.Width, "The place of the cover is not beside the title.");
        Assert.True(place.Y < title.Y, "The place of the cover starts under the masthead.");
    }

    private static async Task<(LocatorBoundingBoxResult Album, LocatorBoundingBoxResult Badge, LocatorBoundingBoxResult Title)> PlacesAsync(IPage page) => (
        await HomeElements.BoxAsync(page.Locator(".empty-collection-first-album")),
        await HomeElements.BoxAsync(page.Locator(".empty-collection-badge")),
        await HomeElements.BoxAsync(page.Locator("[data-area='main'] .block-title")));
}

file static class HomeElements
{
    public static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };
    public static readonly ViewportSize Smartphone = new() { Width = 414, Height = 900 };

    public static async Task<IPage> OpenAsync(IPage page)
    {
        await PageReadiness.GotoAsync(page, AppPaths.Home);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }

    public static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} is not displayed.");
}
