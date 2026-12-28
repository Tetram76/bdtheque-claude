extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The columns whose content has a known length, in every list of the administration and of the consultation
/// (visuel/listes/principes-communs.md, largeur des colonnes, #822), on the application of the administration, whose base
/// holds a record of every type: as wide as their longest content in the widest theme, no more.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class ListColumnsTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    // Wide enough for every column, the secondary ones (the last modification) included.
    private static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    // Each value is replaced by the longest its column may hold, which the data of the tests do not have.
    [Theory]
    [InEachTheme(AppPaths.AdminAlbums), InEachTheme(AppPaths.AdminSeries), InEachTheme(AppPaths.AdminEditions)]
    [InEachTheme(AppPaths.AdminPurchaseIntents), InEachTheme(AppPaths.AdminAuthors), InEachTheme(AppPaths.AdminPublishers)]
    [InEachTheme(AppPaths.AdminGenres), InEachTheme(AppPaths.AdminUniverses), InEachTheme(AppPaths.AdminSavedSearches)]
    [InEachTheme(AppPaths.AdminInvalidIsbns), InEachTheme(AppPaths.Albums), InEachTheme(AppPaths.PurchaseIntents)]
    public async Task ColumnsOfAKnownLength_AreAsWideAsTheirLongestContent_WhichHoldsOnALine(string theme, string list)
    {
        var page = await NewPageInThemeAsync(theme, Desktop);
        await OpenAsync(page, list);

        var columns = await page.EvaluateAsync<Column[]>("""
            () => {
                const date = { width: 84, longest: '28/08/2028' };
                const known = {
                    'Parution': { width: 84, longest: 'mars 2000' }, 'Modifié': date, 'Modifiée': date, 'Posée le': date,
                    'Possession': { width: 108, longest: 'Catalogué' }, 'ISBN corrigé': { width: 152, longest: '978-2-2030-0120-6' },
                };
                return [...document.querySelectorAll('[role="columnheader"]')]
                    .filter(head => head.checkVisibility() && known[head.textContent.trim()])
                    .map(head => {
                        const { width, longest } = known[head.textContent.trim()];
                        const cell = document.querySelector(`.${head.classList[0]}[role="cell"]`);
                        const value = cell.querySelector('.tag-text, .isbn-value, time') ?? cell;
                        value.textContent = longest;
                        const text = document.createRange();
                        text.selectNodeContents(value);
                        const box = cell.getBoundingClientRect();
                        const drawn = (value.closest('.tag') ?? text).getBoundingClientRect();
                        const title = document.createRange();
                        title.selectNodeContents(head);
                        return {
                            name: head.textContent.trim(), expected: width, width: head.getBoundingClientRect().width,
                            lines: new Set([...text.getClientRects()].map(line => Math.round(line.top))).size,
                            overflow: Math.max(drawn.right - box.right, title.getBoundingClientRect().right - head.getBoundingClientRect().right),
                        };
                    });
            }
            """);

        Assert.NotEmpty(columns);
        Assert.All(columns, column =>
        {
            Assert.Equal((column.Name, column.Expected), (column.Name, Math.Round(column.Width, 1)));
            Assert.Equal((column.Name, 1), (column.Name, column.Lines));
            Assert.True(column.Overflow <= 0.5, $"{theme}, {list}: « {column.Name} » overflows by {column.Overflow}px.");
        });
    }

    // « T. » never leaves its number, however narrow the row (visuel/listes/principes-communs.md, tome insécable, #822): its
    // entry is squeezed to every width, one of which would otherwise break between the two.
    [Theory]
    [InEachTheme(AppPaths.AdminAlbums), InEachTheme(AppPaths.AdminPurchaseIntents), InEachTheme(AppPaths.Albums), InEachTheme(AppPaths.PurchaseIntents)]
    public async Task Volume_IsNeverBrokenFromItsNumber(string theme, string list)
    {
        var page = await NewPageInThemeAsync(theme, Desktop);
        await OpenAsync(page, list);

        var broken = await page.EvaluateAsync<int[]>("""
            () => {
                const volume = document.querySelector('.label-volume');
                const entry = volume.closest('.row-entry');
                entry.style.display = 'block';
                const broken = [];
                for (let width = 60; width <= 400; width += 4) {
                    entry.style.width = `${width}px`;
                    if (new Set([...volume.getClientRects()].map(line => Math.round(line.top))).size > 1)
                        broken.push(width);
                }
                return broken;
            }
            """);

        Assert.Empty(broken);
    }

    // A list of the consultation asks for no login.
    private static async Task OpenAsync(IPage page, string list)
    {
        if (list.StartsWith(AppPaths.AdminHome, StringComparison.Ordinal))
            await ApplicationHost.SignInAsync(page, list);
        else
            await page.GotoAsync(list);
        await PageReadiness.WaitAsync(page);
    }

    /// <summary>A column of a known length: its width in the list, and how its longest content holds in it.</summary>
    private sealed record Column
    {
        public string Name { get; init; } = "";

        public double Expected { get; init; }

        public double Width { get; init; }

        public int Lines { get; init; }

        public double Overflow { get; init; }
    }
}
