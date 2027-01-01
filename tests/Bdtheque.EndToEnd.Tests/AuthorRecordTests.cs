extern alias frontend;

using System.Text.RegularExpressions;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The record of an author in the consultation (visuel/fiche-auteur/contenu.md), as its visitor goes through it: from the
/// record of an album, under the authors of the menu, its series unfolded and folded one by one or all at once, on the
/// application of the records (<see cref="RecordsApplication"/>).
/// </summary>
[Collection(RecordsApplication.Name)]
public sealed partial class AuthorRecordTests(RecordsApplication application) : BrowserTest<RecordsApplication>(application)
{
    [Theory, InEachTheme]
    public async Task Record_IsReachedFromTheAuthorsOfAnAlbum_UnderTheAuthorsOfTheMenu(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.Album(Application.AlbumId));

        await page.Locator(".contributions").GetByRole(AriaRole.Link, new() { Name = "Hugo Pratt" }).First.ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/authors/{Application.AuthorId}$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Hugo Pratt");
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" })
            .GetByRole(AriaRole.Link, new() { Name = "Auteurs" })).ToHaveAttributeAsync("aria-current", "page");
    }

    [Theory, InEachTheme]
    public async Task Series_OfMoreThanSixAlbums_IsFoldedOnArrival_AndEachSeriesUnfoldsAndFolds(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AuthorRecord(Application.AuthorId));
        var kirk = Series(page, "Sergent Kirk");
        var corto = Series(page, "Corto Maltese");

        await Assertions.Expect(AlbumOf(kirk, "Le Fort de l'Ouest")).ToBeHiddenAsync();
        await Assertions.Expect(AlbumOf(corto, "Les Celtiques")).ToBeVisibleAsync();

        await kirk.Locator("summary").ClickAsync();
        await Assertions.Expect(AlbumOf(kirk, "Le Fort de l'Ouest")).ToBeVisibleAsync();
        await corto.Locator("summary").ClickAsync();
        await Assertions.Expect(AlbumOf(corto, "Les Celtiques")).ToBeHiddenAsync();
    }

    [Theory, InEachTheme]
    public async Task UnfoldAll_ThenFoldAll_ActOnEverySeries(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AuthorRecord(Application.AuthorId));
        var kirk = AlbumOf(Series(page, "Sergent Kirk"), "Le Fort de l'Ouest");
        var corto = AlbumOf(Series(page, "Corto Maltese"), "Les Celtiques");

        await page.GetByRole(AriaRole.Button, new() { Name = "Tout déplier" }).ClickAsync();
        await Assertions.Expect(kirk).ToBeVisibleAsync();
        await Assertions.Expect(corto).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Tout replier" }).ClickAsync();
        await Assertions.Expect(kirk).ToBeHiddenAsync();
        await Assertions.Expect(corto).ToBeHiddenAsync();
    }

    [Theory, InEachTheme]
    public async Task AnAlbumOfTheBibliography_LeadsToItsRecord(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AuthorRecord(Application.AuthorId));

        await AlbumOf(Series(page, "Corto Maltese"), "Lointaines îles du vent").ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/albums/{Application.AlbumId}$"));
    }

    // The roles, the rating and the possession, each a column aligned from one line to the next, the albums of an unfolded series
    // sharing them with the albums without series (#636): on a large screen, each column starts at the same place on every line;
    // on a smartphone, under the title, the possession ends at the same place on every line of a level.
    [Theory, InEachTheme]
    public async Task Columns_AreAlignedFromOneLineToTheNext(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AuthorRecord(Application.AuthorId));
        await page.GetByRole(AriaRole.Button, new() { Name = "Tout déplier" }).ClickAsync();

        foreach (var column in new[] { "entry-roles", "entry-rating", "entry-state" })
            Assert.Single(await Edges(page, $".bibliography-entry[data-kind='album'] > .entry-row > .{column}, li.entry-row > .{column}", "left"));

        await page.SetViewportSizeAsync(414, 900);
        Assert.Single(await Edges(page, "li.entry-row > .entry-state", "right"));
    }

    // The pile of a series of any number of volumes, none included, and the cover of an album without series take the same room
    // (visuel/fiche-auteur/contenu.md, #928).
    [Theory, InEachTheme]
    public async Task Titles_AreAligned_WhateverTheNumberOfCoversInFrontOfThem(string theme)
    {
        var page = await NewPageAsync(theme);
        await page.GotoAsync(AppPaths.AuthorRecord(Application.AuthorId));

        var covers = await page.Locator(".bibliography-entry > .entry-row").EvaluateAllAsync<int[]>(
            "rows => rows.map(row => row.querySelectorAll('.cover').length)");
        Assert.Contains(0, covers);
        Assert.Contains(1, covers);
        Assert.Contains(3, covers);
        Assert.Single(await Edges(page, ".bibliography-entry > .entry-row > .entry-text", "left"));
    }

    // The distinct edges, to the pixel, of the elements, each read in a single call of the page.
    private static async Task<HashSet<int>> Edges(IPage page, string selector, string edge) =>
        [.. await page.EvaluateAsync<int[]>(
            "([selector, edge]) => [...document.querySelectorAll(selector)].map(e => Math.round(e.getBoundingClientRect()[edge]))",
            new object[] { selector, edge })];

    // The entry of a series of the bibliography, by its title.
    private static ILocator Series(IPage page, string title) =>
        page.Locator(".bibliography-entry[data-kind='series']").Filter(new() { Has = page.Locator(".entry-row > .entry-text > .entry-title", new() { HasText = title }) });

    private static ILocator AlbumOf(ILocator series, string title) =>
        series.Locator("details.entry-albums").GetByRole(AriaRole.Link, new() { Name = title, Exact = true });
}
