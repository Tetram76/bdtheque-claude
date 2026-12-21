extern alias frontend;

using System.Text.RegularExpressions;
using frontend::Bdtheque.Frontend.Navigation;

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
