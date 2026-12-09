extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The rows of the lists of the administration as cards, on a smartphone (visuel/listes/principes-communs.md, ligne): the actions
/// centred on the height of the card, the entry and what goes under it close to each other, without going under the actions,
/// and neither a zero nor a data absent shown, which only a column has a dash for. On the application of the administration
/// (<see cref="AdministrationApplication"/>), whose lists all have rows, absent data included.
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
                const bottom = Math.max(main.bottom, ...meta.map(cell => cell.bottom));
                return {
                    entry: row.querySelector('.row-entry')?.textContent.trim() ?? '',
                    gap: meta.length > 0 ? Math.min(...meta.map(cell => cell.top)) - main.bottom : 0,
                    offCentre: Math.abs((actions.top + actions.bottom) / 2 - (Math.min(top, actions.top) + Math.max(bottom, actions.bottom)) / 2),
                    underActions: meta.some(cell => cell.right > actions.left),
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
    public async Task Cards_ActionsCentredOnTheCard_TheEntryCloseToWhatGoesUnderIt_AndNoDash(string theme, string path)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = 414, Height = 900 });
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);

        var cards = await page.EvaluateAsync<CardMeasure[]>(MeasureCards);

        Assert.NotEmpty(cards);
        foreach (var card in cards)
        {
            var where = $"{theme}, {path}, « {card.Entry} »";
            // The actions centred on the card, to within the rounding of a pixel.
            Assert.True(card.OffCentre <= 1, $"{where}: the actions are {card.OffCentre}px off the centre of the card.");
            // Close: no more than the gap between two lines of a card, the actions taking no height from them.
            Assert.True(card.Gap <= 12, $"{where}: {card.Gap}px between the entry and what goes under it.");
            Assert.False(card.UnderActions, $"{where}: what goes under the entry runs under the actions.");
            Assert.Equal(0, card.Dashes);
        }
    }
}
