extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The rows of the lists of the administration as cards, on a smartphone (visuel/listes/principes-communs.md, ligne): the actions
/// centred on the height of the card, the entry and what goes under it close to each other, without going under the actions,
/// and neither a zero nor a data absent shown, which only a column has a dash for; on a screen too narrow for what goes under
/// the entry beside the actions, the actions on the line of the entry and what goes under it under them, and, where the entry
/// holds an ISBN, which a line never breaks, the entry alone on its line, the actions under it. On the application of
/// the administration (<see cref="AdministrationApplication"/>), whose lists all have rows, absent data included.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class AdminListCardsTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    // Each card of the list, measured: its entry, what goes under it, its actions, and the dashes it shows.
    private const string MeasureCards =
        """
        () => [...document.querySelectorAll('[role=table] [role=row]')]
            .filter(row => getComputedStyle(row).display !== 'none' && row.querySelector(':scope > [class$="-actions"]'))
            .map(row => {
                const box = element => element.getBoundingClientRect();
                const main = box(row.querySelector(':scope > [class$="-main"]'));
                const shown = [...(row.querySelector(':scope > [class$="-meta"]')?.children ?? [])].filter(cell => cell.getClientRects().length > 0);
                const meta = shown.length > 0 ? shown.map(box) : [];
                const actions = box(row.querySelector(':scope > [class$="-actions"]'));
                const top = main.top;
                // What goes under the entry passed under the actions, which went up on the line of the entry.
                const areas = getComputedStyle(row).gridTemplateAreas;
                const below = areas.includes('main actions') && areas.includes('meta meta');
                // The entry alone on its line, the actions under it.
                const alone = areas.includes('main main');
                const bottom = Math.max(main.bottom, ...meta.map(cell => cell.bottom));
                return {
                    entry: row.querySelector('.row-entry')?.textContent.trim() ?? '',
                    gap: meta.length > 0 ? Math.min(...meta.map(cell => cell.top)) - Math.max(main.bottom, below ? actions.bottom : 0) : 0,
                    offCentre: alone
                        ? Math.max(0, main.bottom - actions.top)
                        : below
                        ? Math.abs((actions.top + actions.bottom) / 2 - (main.top + main.bottom) / 2)
                        : Math.abs((actions.top + actions.bottom) / 2 - (Math.min(top, actions.top) + Math.max(bottom, actions.bottom)) / 2),
                    below,
                    underActions: meta.some(cell => cell.right > actions.left && cell.top < actions.bottom && cell.bottom > actions.top),
                    dashes: [...row.querySelectorAll('.not-set')].filter(dash => dash.getClientRects().length > 0).length,
                };
            })
        """;

    // Read from the page by Playwright, which fills the properties of a new instance.
    public sealed class CardMeasure
    {
        public string Entry { get; set; } = "";
        public double Gap { get; set; }
        public double OffCentre { get; set; }
        public bool Below { get; set; }
        public bool UnderActions { get; set; }
        public int Dashes { get; set; }
    }

    [Theory]
    [InEachTheme(AppPaths.AdminAlbums)]
    [InEachTheme(AppPaths.AdminSeries)]
    [InEachTheme(AppPaths.AdminEditions)]
    [InEachTheme(AppPaths.AdminInvalidIsbns + "?state=All")]
    [InEachTheme(AppPaths.AdminPurchaseIntents)]
    [InEachTheme(AppPaths.AdminAuthors)]
    [InEachTheme(AppPaths.AdminPublishers)]
    [InEachTheme(AppPaths.AdminGenres)]
    [InEachTheme(AppPaths.AdminUniverses)]
    [InEachTheme(AppPaths.AdminSavedSearches)]
    public Task Cards_ActionsCentredOnTheCard_TheEntryCloseToWhatGoesUnderIt_AndNoDash(string theme, string path) =>
        AssertCardsAsync(theme, path, 414, expectBelow: false);

    // A small smartphone: in the lists whose cells under the entry would not hold beside the actions, they go under them.
    [Theory]
    [InEachTheme(AppPaths.AdminAlbums)]
    [InEachTheme(AppPaths.AdminSeries)]
    [InEachTheme(AppPaths.AdminEditions)]
    [InEachTheme(AppPaths.AdminInvalidIsbns + "?state=All")]
    [InEachTheme(AppPaths.AdminPurchaseIntents)]
    [InEachTheme(AppPaths.AdminAuthors)]
    [InEachTheme(AppPaths.AdminPublishers)]
    [InEachTheme(AppPaths.AdminGenres)]
    [InEachTheme(AppPaths.AdminUniverses)]
    [InEachTheme(AppPaths.AdminSavedSearches)]
    public Task Cards_OnASmallSmartphone_NothingRunsUnderTheActions(string theme, string path) =>
        AssertCardsAsync(theme, path, 320, expectBelow: null);

    private async Task AssertCardsAsync(string theme, string path, int width, bool? expectBelow)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);

        var cards = await page.EvaluateAsync<CardMeasure[]>(MeasureCards);

        Assert.NotEmpty(cards);
        foreach (var card in cards)
        {
            var where = $"{theme}, {path}, {width}px, « {card.Entry} »";
            if (expectBelow is { } below)
            {
                Assert.Equal(below, card.Below);
            }

            // The actions centred on the card, or on the entry when what goes under it is under them, to within the rounding
            // of a pixel.
            Assert.True(card.OffCentre <= 1, $"{where}: the actions are {card.OffCentre}px off centre.");
            // Close: no more than the gap between two lines of a card, the actions taking no height from them.
            Assert.True(card.Gap <= 12, $"{where}: {card.Gap}px between the entry and what goes under it.");
            Assert.False(card.UnderActions, $"{where}: what goes under the entry runs under the actions.");
            Assert.Equal(0, card.Dashes);
        }
    }
}
