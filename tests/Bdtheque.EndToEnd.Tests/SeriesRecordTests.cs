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

    // Within the frame a theme gives the pile of a record, a volume without cover keeps the stripes of the generic visual, and a
    // place beyond the volumes its grey card (fonctionnel/regles-metier/visuel-par-defaut.md, visuel/fiche-serie/, #326).
    [Theory, InEachTheme]
    public async Task Pile_ShowsTheGenericVisualOfAVolumeWithoutCover_AndTheBlankCardOfAPlaceWithoutVolume(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.SeriesRecord(Application.SeriesId));
        await Assertions.Expect(page.Locator(".series-pile .cover-generic").First)
            .ToHaveCSSAsync("background-image", CoverBackgrounds.GenericVisual());

        await page.GotoAsync(AppPaths.SeriesRecord(Application.EmptySeriesId));
        await Assertions.Expect(page.Locator(".series-pile .cover-blank").First)
            .ToHaveCSSAsync("background-image", CoverBackgrounds.BlankCard());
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

    // The cover of an album as the pile of a series, whose highest card the tape holds.
    [Theory]
    [InlineData(1440, true)]
    [InlineData(1440, false)]
    [InlineData(414, true)]
    [InlineData(414, false)]
    public async Task Fanzine_Tape_IsAcrossTheTopEdgeOfTheVisual_WhateverTheFormatOfItsCovers(int width, bool landscape)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Fanzine.Key, new ViewportSize { Width = width, Height = 900 });
        foreach (var record in new[] { AppPaths.Album(Application.AlbumId), AppPaths.SeriesRecord(Application.SeriesId) })
        {
            await PageReadiness.GotoAsync(page, record);
            await Tape.GiveCoversTheFormatAsync(page, landscape);

            var edge = Assert.Single(await Tape.EdgesUnderAsync(page.Locator(".record-visual")));

            Assert.True(edge is >= 0.25 and <= 0.75, $"{record}: the edge of the cover is at {edge} of the height of the tape.");
            var offset = Assert.Single(await Tape.OffsetsFromTheMiddleAsync(page.Locator(".record-visual")));
            Assert.True(offset <= 0.05, $"{record}: the tape is {offset} of the width of the cover away from its middle.");
        }
    }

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
