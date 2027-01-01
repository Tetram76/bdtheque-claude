extern alias frontend;

using System.Text.RegularExpressions;
using Bdtheque.EndToEnd.Tests.Theming;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The record of a series in the consultation (visuel/fiche-serie/contenu.md), as its visitor goes through it: under the series
/// of the menu, from the record of one of its albums, and back to the record of another, on the application of the records
/// (<see cref="RecordsApplication"/>).
/// </summary>
[Collection(RecordsApplication.Name)]
public sealed class SeriesRecordTests(RecordsApplication application) : BrowserTest<RecordsApplication>(application)
{
    [Theory, InEachTheme]
    public async Task Record_IsUnderTheSeriesOfTheMenu_AndNamesTheSeries(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.SeriesRecord(Application.SeriesId));

        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Corto Maltese");
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" })
            .GetByRole(AriaRole.Link, new() { Name = "Séries" })).ToHaveAttributeAsync("aria-current", "page");
    }

    // Within the frame a theme gives the pile of a record, a volume without cover keeps the stripes of the generic visual
    // (fonctionnel/regles-metier/visuel-par-defaut.md, #326).
    [Theory, InEachTheme]
    public async Task Pile_ShowsTheGenericVisualOfAVolumeWithoutCover(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.SeriesRecord(Application.SeriesId));
        await Assertions.Expect(page.Locator(".series-pile .cover-generic").First)
            .ToHaveCSSAsync("background-image", CoverBackgrounds.GenericVisual());
    }

    // No room is kept for the pile a series without volume does not have: the title is right under the mention of its kind, on
    // the same edge, and no theme lays anything there, e.g. a piece of tape (visuel/fiche-serie/contenu.md, #928).
    [Theory, InEachTheme]
    public async Task SeriesWithoutVolume_HasItsTitleRightUnderTheMentionOfItsKind(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.SeriesRecord(Application.EmptySeriesId));

        foreach (var width in (int[])[1440, 414])
        {
            await page.SetViewportSizeAsync(width, 900);
            var head = await page.EvaluateAsync<double[]>("""
                () => {
                    const kind = document.querySelector('.record-kind').getBoundingClientRect();
                    const title = document.querySelector('.series-identity h1').getBoundingClientRect();
                    return [title.left - kind.left, title.top - kind.bottom];
                }
                """);
            Assert.Equal(0, head[0], 1d);
            Assert.InRange(head[1], 0, 16);
        }

        Assert.Equal("none", await page.EvaluateAsync<string>(
            "() => { const tape = getComputedStyle(document.querySelector('.record-visual'), '::after'); return tape.content === 'none' ? 'none' : tape.display; }"));
    }

    [Theory, InEachTheme]
    public async Task RecordOfAnAlbum_LeadsToTheRecordOfItsSeries_WhichLeadsToAnotherAlbum(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Album(Application.AlbumId));

        // The series above the title of the album, not the universe of the same name.
        await page.Locator(".album-title").GetByRole(AriaRole.Link, new() { Name = "Corto Maltese" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/series/{Application.SeriesId}$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Corto Maltese");

        await page.Locator("[data-part='albums']").GetByRole(AriaRole.Link, new() { Name = "Les Celtiques" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/albums/{Application.IntendedAlbumId}$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Les Celtiques");
    }

    // In « La vitrine de librairie », the cover of an album stands on a walnut shelf; the pile of a series never does: a shelf is
    // for albums (visuel/fiche-album/declinaison-par-theme.md, decision of the user, #808).
    [Fact]
    public async Task Bookshop_ShelvesTheCoverOfAnAlbum_NeverThePileOfASeries()
    {
        var page = await NewPageAsync("librairie");
        await page.GotoAsync(AppPaths.Album(Application.AlbumId));
        await Assertions.Expect(page.Locator(".album-cover")).ToHaveCountAsync(1);
        Assert.Equal("block", await ShelfDisplayAsync(page));

        await page.GotoAsync(AppPaths.SeriesRecord(Application.SeriesId));
        await Assertions.Expect(page.Locator(".series-pile")).ToHaveCountAsync(1);
        Assert.Equal("none", await ShelfDisplayAsync(page));
    }

    // The shelf drawn under the visual of the head of the record, or none.
    private static Task<string> ShelfDisplayAsync(IPage page) =>
        page.EvaluateAsync<string>("() => { const stand = document.querySelector('.record-visual .record-stand'); return stand ? getComputedStyle(stand, '::before').display : 'none'; }");

    // The cover of an album, and each card of the pile of a series, which a single tape would leave held by nothing (decision of
    // the user, #830); at both ends of what is drawn at random.
    [Theory]
    [InlineData(1440, true, 0)]
    [InlineData(1440, false, 0.999)]
    [InlineData(414, true, 0.999)]
    [InlineData(414, false, 0)]
    public async Task Fanzine_Tape_IsAcrossTheTopEdgeOfEachCover_WhateverItsFormat(int width, bool landscape, double drawn)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, new ViewportSize { Width = width, Height = 900 });
        await Tape.DrawAlwaysAsync(page, drawn);
        foreach (var (record, holders, count) in new[]
        {
            (AppPaths.Album(Application.AlbumId), ".record-visual", 1),
            (AppPaths.SeriesRecord(Application.SeriesId), ".record-visual .cover-slot", 3),
        })
        {
            await PageReadiness.GotoAsync(page, record);
            await Tape.GiveCoversTheFormatAsync(page, landscape);

            var edges = await Tape.EdgesUnderAsync(page.Locator(holders));

            Assert.Equal(count, edges.Length);
            Assert.All(edges, edge => Assert.InRange(edge, 0.25, 0.75));
            Assert.All(await Tape.OffsetsFromTheMiddleAsync(page.Locator(holders)), offset => Assert.InRange(offset, 0, Tape.FurthestFromTheMiddle));
        }

        // No tape left over the whole pile.
        Assert.Equal("none", await page.Locator(".record-visual").EvaluateAsync<string>("visual => getComputedStyle(visual, '::after').content"));
    }

    // Each piece its own, drawn at each display of a page and kept as long as it is displayed, at another address of its own too.
    [Fact]
    public async Task Fanzine_PiecesOfTape_AreEachLaidTheirOwnWay_DrawnAgainAtEachDisplay()
    {
        const string Cards = ".record-visual .cover-slot";
        var record = AppPaths.SeriesRecord(Application.SeriesId);
        var page = await NewPageAsync(ThemeCatalog.Fanzine.Key);
        await PageReadiness.GotoAsync(page, record);
        var laid = await Tape.LaidAsync(page.Locator(Cards));

        Assert.Equal(3, laid.Distinct().Count());
        Assert.All(laid, tape => Assert.Contains("polygon(", tape));

        // An enhanced navigation to the same page, which sets its attributes again, then to another and back.
        await NavigateAsync(page, $"{record}?again=1");
        Assert.Equal(laid, await Tape.LaidAsync(page.Locator(Cards)));

        await NavigateAsync(page, AppPaths.Album(Application.AlbumId));
        await NavigateAsync(page, record);
        Assert.Empty(laid.Intersect(await Tape.LaidAsync(page.Locator(Cards))));
    }

    // The navigation of a link of the application, which keeps the document and its scripts, awaited to its end.
    private static async Task NavigateAsync(IPage page, string path) => await page.EvaluateAsync("""
        path => new Promise(resolve => {
            const loaded = () => {
                Blazor.removeEventListener('enhancedload', loaded);
                resolve();
            };
            Blazor.addEventListener('enhancedload', loaded);
            Blazor.navigateTo(path);
        })
        """, path);

    // Centred in the place of an upright cover, but in the bookshop, which stands it on its shelf (visuel/fiche-album/contenu.md).
    [Theory, InEachTheme]
    public async Task HorizontalCover_OfAnAlbum_IsCentredInTheHeightOfAnUprightOne(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.Album(Application.AlbumId));
        await Tape.GiveCoversTheFormatAsync(page, landscape: false);
        var upright = await page.Locator(".album-cover .cover").BoundingBoxAsync();
        await Tape.GiveCoversTheFormatAsync(page, landscape: true);
        var horizontal = await page.Locator(".album-cover .cover").BoundingBoxAsync();

        Assert.NotNull(upright);
        Assert.NotNull(horizontal);
        Assert.True(horizontal.Height < upright.Height * 0.75, "The cover is not horizontal.");
        var (above, below) = (horizontal.Y - upright.Y, upright.Y + upright.Height - horizontal.Y - horizontal.Height);
        if (theme == ThemeCatalog.Librairie.Key)
        {
            Assert.Equal(0, below, 2.0);
        }
        else
        {
            Assert.Equal(above, below, 3.0);
        }
    }

    [Theory, InEachTheme]
    public async Task RestOfTheSeries_LeadsToTheRecordOfTheSeries(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Album(Application.AlbumId));

        // The name of the series opens its record, and folds nothing (#554).
        await page.Locator("[data-part='series']").GetByRole(AriaRole.Link, new() { Name = "Corto Maltese" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/series/{Application.SeriesId}$"));
    }
}
