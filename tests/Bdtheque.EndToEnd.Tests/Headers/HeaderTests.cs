extern alias frontend;

using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.EndToEnd.Tests.Controls;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Headers;

/// <summary>
/// The headers, the menus and the rows that scroll sideways, in a browser: what only a browser does — the popover of the
/// menu of the administration, the sticky header, the layout on a smartphone, and the script of the rows (wheel, chevrons,
/// centering on the current entry), which the coverage of the .NET tests does not measure.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed partial class HeaderTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    // A page of the consultation whose header is always the full one: that of the home page depends on the collection, an
    // empty one leaving out the search (visuel/dashboard/collection-vide.md).
    private const string ConsultationPage = AppPaths.AudienceInformation;

    private static readonly ViewportSize Smartphone = new() { Width = 414, Height = 896 };

    [Theory, InEachTheme]
    public async Task ConsultationMenu_OnASmartphone_ShowsAChevronOnTheSideWithEntriesOutOfView_AndItsChevronScrollsItByItsWidth(string theme)
    {
        var page = await OpenAsync(theme, ConsultationPage, Smartphone);
        var row = page.Locator("app-scroll-row.consultation-menu");
        var items = row.Locator(".scroll-row-items");

        await Assertions.Expect(row.Locator(".scroll-row-chevron[data-direction='end']")).ToBeVisibleAsync();
        await Assertions.Expect(row.Locator(".scroll-row-chevron[data-direction='start']")).ToBeHiddenAsync();
        var sizes = await items.EvaluateAsync<int[]>("items => [items.clientWidth, items.scrollWidth - items.clientWidth]");
        var (width, max) = (sizes[0], sizes[1]);
        Assert.True(max > 0, "The menu does not overflow on a smartphone.");

        await row.Locator(".scroll-row-chevron[data-direction='end']").ClickAsync();

        await page.WaitForFunctionAsync("([selector, expected]) => Math.abs(document.querySelector(selector).scrollLeft - expected) <= 1",
            new object[] { "app-scroll-row.consultation-menu .scroll-row-items", Math.Min(width, max) });
        await Assertions.Expect(row.Locator(".scroll-row-chevron[data-direction='start']")).ToBeVisibleAsync();
    }

    [Theory, InEachTheme]
    public async Task ConsultationMenu_ShowsItsChevron_WhileItsEntriesOverflow_WhateverChangesTheirWidth(string theme)
    {
        // The entries change width without the row doing so: a font that arrives once the row is laid out, as when the
        // script of the row runs before the font of the text is asked for (document.fonts.ready already resolved), #283.
        var page = await OpenAsync(theme, ConsultationPage, Smartphone);
        var row = page.Locator("app-scroll-row.consultation-menu");
        await Assertions.Expect(row).ToHaveAttributeAsync("data-more-end", "");

        // Through the style of each entry, which the content security policy of the page leaves to scripts, where it refuses
        // a style element without the nonce of the page. The entries are narrowed to a pixel, their content clipped, rather
        // than given a tiny font: their paddings do not follow the font, and the room a theme leaves beside its logo may not
        // hold them even then (« Le festival en métro », or the arrow of the saved searches at the smallest size of a button on
        // a smartphone, #825).
        var entries = row.Locator(".scroll-row-items > *");
        await entries.EvaluateAllAsync<int>("entries => entries.map(entry => Object.assign(entry.style, { width: '1px', overflow: 'hidden' })).length");
        await Assertions.Expect(row).Not.ToHaveAttributeAsync("data-more-end", "", new() { Timeout = 2000 });

        await entries.EvaluateAllAsync<int>("entries => entries.map(entry => Object.assign(entry.style, { width: '', overflow: '' })).length");
        await Assertions.Expect(row).ToHaveAttributeAsync("data-more-end", "", new() { Timeout = 2000 });
    }

    [Theory, InEachTheme]
    public async Task ConsultationMenu_MarksTheCurrentPage_AndLeadsToTheOtherEntries(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.Home);
        var menu = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" });

        await Assertions.Expect(menu.Locator("a[aria-current='page']")).ToHaveTextAsync("Accueil");

        await menu.GetByRole(AriaRole.Link, new() { Name = "Albums" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.OfPath(AppPaths.Albums));
    }

    [Theory, InEachTheme]
    public async Task InitialNavigation_IsCenteredOnItsCurrentEntry_AndScrollsWithTheWheel(string theme)
    {
        var page = await OpenAsync(theme, $"{AdminFramePage.Path}?entry=M", Smartphone);
        var row = page.Locator("app-scroll-row:has(.initial-navigation)");
        var items = row.Locator(".scroll-row-items");

        // The current entry in the middle of the visible part of the row, to the pixel.
        var offset = await items.EvaluateAsync<double>("""
            items => {
                const current = items.querySelector('[aria-current="page"]').getBoundingClientRect();
                const box = items.getBoundingClientRect();
                return (current.left + current.width / 2) - (box.left + box.width / 2);
            }
            """);
        Assert.InRange(offset, -1, 1);
        await Assertions.Expect(row.Locator(".scroll-row-chevron[data-direction='start']")).ToBeVisibleAsync();

        var before = await items.EvaluateAsync<double>("items => items.scrollLeft");
        await items.HoverAsync();
        await page.Mouse.WheelAsync(0, 120);

        await page.WaitForFunctionAsync("([selector, before]) => document.querySelector(selector).scrollLeft > before",
            new object[] { "app-scroll-row:has(.initial-navigation) .scroll-row-items", before });
    }

    [Theory, InEachTheme]
    public async Task InitialNavigation_IsCenteredAgainOnItsNewEntry_AfterAnEnhancedNavigation(string theme)
    {
        var page = await OpenAsync(theme, $"{AdminFramePage.Path}?entry=B", Smartphone);
        var navigation = page.GetByRole(AriaRole.Navigation, new() { Name = "Navigation par initiale" });

        await navigation.GetByRole(AriaRole.Link, new() { Name = "H", Exact = true }).ClickAsync();
        await Assertions.Expect(navigation.Locator("a[aria-current='page']")).ToHaveTextAsync("H");

        await page.WaitForFunctionAsync("""
            () => {
                const items = document.querySelector('app-scroll-row:has(.initial-navigation) .scroll-row-items');
                const current = items.querySelector('[aria-current="page"]').getBoundingClientRect();
                const box = items.getBoundingClientRect();
                return Math.abs((current.left + current.width / 2) - (box.left + box.width / 2)) <= 1;
            }
            """, null, new() { Timeout = 5000 });
    }

    [Theory, InEachTheme]
    public async Task InitialNavigation_ReachedByAnEnhancedNavigationFromAPageWithoutRow_WorksWithoutScriptError(string theme)
    {
        // The row inserted by the enhanced navigation is centered on the « enhancedload » of Blazor, which comes before the
        // row has run its own code: it had no observer of its sizes yet, and its script failed (#341, from the form of a
        // series back to its list).
        var page = await NewPageAsync(theme, Smartphone);
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminNewSeries);
        await PageReadiness.WaitAsync(page);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminSeries));
        await PageReadiness.WaitAsync(page);
        await Assertions.Expect(page.Locator("app-scroll-row:has(.initial-navigation) .scroll-row-chevron[data-direction='end']")).ToBeVisibleAsync();
        Assert.Empty(errors);
    }

    [Theory, InEachTheme]
    public async Task InitialNavigation_LeadsToTheListOnAnEntry(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path);
        var navigation = page.GetByRole(AriaRole.Navigation, new() { Name = "Navigation par initiale" });
        await Assertions.Expect(navigation.Locator("a[aria-current='page']")).ToHaveTextAsync("Toutes");

        await navigation.GetByRole(AriaRole.Link, new() { Name = "#", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(EntryNumberUrl());
        await Assertions.Expect(navigation.Locator("a[aria-current='page']")).ToHaveTextAsync("#");
    }

    [Theory, InEachTheme]
    public async Task Pagination_LeadsToTheNextPage(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path);
        var pagination = page.GetByRole(AriaRole.Navigation, new() { Name = "Pages de la liste" });

        await pagination.GetByRole(AriaRole.Link, new() { Name = "Suivante" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(SecondPageUrl());
        await Assertions.Expect(pagination.Locator("[aria-current='page']")).ToHaveTextAsync("2");
    }

    [Theory, InEachTheme]
    public async Task AdminMenu_OpensFromItsButton_OverThePage_WhichStaysStill_AndClosesOnAClickOutside(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path);
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true });
        var menu = page.Locator("#admin-menu");
        var main = await page.Locator("main").BoundingBoxAsync();

        await toggle.ClickAsync();

        await Assertions.Expect(menu).ToBeVisibleAsync();
        var (button, panel) = (await toggle.BoundingBoxAsync(), await menu.BoundingBoxAsync());
        Assert.True(panel!.Y >= button!.Y + button.Height, "The menu is not under its button.");
        Assert.Equal(button.X + button.Width, panel.X + panel.Width, 1);
        // Over the content, which it never pushes aside.
        Assert.Equal(main!.Y, (await page.Locator("main").BoundingBoxAsync())!.Y);
        Assert.Equal("hidden", await page.EvaluateAsync<string>("() => getComputedStyle(document.documentElement).overflow"));

        await page.Locator("main h1").ClickAsync();

        await Assertions.Expect(menu).ToBeHiddenAsync();
        Assert.NotEqual("hidden", await page.EvaluateAsync<string>("() => getComputedStyle(document.documentElement).overflow"));
    }

    [Theory, InEachTheme]
    public async Task AdminMenu_ClosesByItsCross_AndByItsButton_AndLeadsToItsEntries(string theme)
    {
        // Signed in first: an entry of the menu leads to a page of the administration, which otherwise sends the page to the
        // login, the address of the entry being only passed through on the way.
        var page = await NewPageAsync(theme, new ViewportSize { Width = 1440, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);
        await PageReadiness.GotoAsync(page, AdminFramePage.Path);
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true });
        var menu = page.Locator("#admin-menu");

        await toggle.ClickAsync();
        // On its first entry, never on its cross (visuel/charte-graphique/convivialite-et-efficacite.md, #860).
        await Assertions.Expect(menu.GetByRole(AriaRole.Link).First).ToBeFocusedAsync();
        await menu.GetByRole(AriaRole.Button, new() { Name = "Fermer le menu" }).ClickAsync();
        await Assertions.Expect(menu).ToBeHiddenAsync();

        await toggle.ClickAsync();
        await toggle.ClickAsync();
        await Assertions.Expect(menu).ToBeHiddenAsync();

        await toggle.ClickAsync();
        await menu.GetByRole(AriaRole.Link, new() { Name = "Albums" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.OfPath(AppPaths.AdminAlbums));
    }

    [Theory, InEachTheme]
    public async Task Header_StaysAtTheTopOfTheScreen_WhenThePageScrolls(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path, new ViewportSize { Width = 1440, Height = 300 });

        await page.EvaluateAsync("() => window.scrollTo(0, document.documentElement.scrollHeight)");

        Assert.True(await page.EvaluateAsync<double>("() => window.scrollY") > 0, "The page does not scroll.");
        Assert.Equal(0, (await page.Locator("header.app-header").BoundingBoxAsync())!.Y);
    }

    [Theory, InEachTheme]
    public async Task AdminHeader_OnASmartphone_TakesTwoLines_TheSearchUnderTheMenuButton(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path, Smartphone);

        var toggle = await page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true }).BoundingBoxAsync();
        var search = await page.GetByRole(AriaRole.Searchbox, new() { Name = "Retrouver une fiche" }).BoundingBoxAsync();
        var logo = await page.Locator("a.app-logo").BoundingBoxAsync();

        Assert.True(search!.Y >= toggle!.Y + toggle.Height, "The search is not under the line of the menu button.");
        Assert.True(toggle.Y < logo!.Y + logo.Height, "The menu button is not on the line of the logo.");
        Assert.Equal(toggle.Height, toggle.Width, 1);
    }

    [Theory, InEachTheme]
    public async Task ConsultationMenu_OnADesktopScreen_ShowsEveryEntry_WithoutScrolling(string theme)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = 1440, Height = 900 });
        await PageReadiness.GotoAsync(page, ConsultationPage);
        await page.EvaluateAsync("() => document.fonts.ready");

        var overflow = await page.Locator("app-scroll-row.consultation-menu .scroll-row-items")
            .EvaluateAsync<int>("items => items.scrollWidth - items.clientWidth");

        Assert.True(overflow <= 0, $"The menu of the consultation overflows its room by {overflow} px.");
    }

    // The ring of the focus is drawn outside the entry (themes/base.css), which a box that scrolls clips: the row leaves it its
    // room on every side, whatever the height of its entries and wherever the row is scrolled.
    [Theory, InEachTheme]
    public async Task ConsultationMenu_ShowsTheWholeFocusRingOfEachEntry(string theme)
    {
        await PostSavedSearchAsync($"Genres {Guid.NewGuid():N}"[..15]);
        var page = await OpenAsync(theme, ConsultationPage, Smartphone);
        // Its arrow included, which opens the saved searches; not the links of their menu, closed, which are not entries of the row.
        var items = page.Locator("app-scroll-row.consultation-menu .scroll-row-items");
        var entries = items.Locator("nav > ul > li > :is(a, button)");
        await entries.First.FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Tab");

        foreach (var entry in await entries.AllAsync())
        {
            await Assertions.Expect(entry).ToBeFocusedAsync();
            // Measured once the browser has scrolled the entry into view, a frame after its focus.
            var clipped = await entry.EvaluateAsync<double>("""
                async entry => {
                    const style = getComputedStyle(entry);
                    if (style.outlineStyle === 'none') throw new Error('The entry has no focus ring.');
                    const ring = parseFloat(style.outlineWidth) + parseFloat(style.outlineOffset);
                    const items = entry.closest('.scroll-row-items');
                    for (let still = 0, last = items.scrollLeft; still < 3; last = items.scrollLeft) {
                        await new Promise(requestAnimationFrame);
                        still = items.scrollLeft === last ? still + 1 : 0;
                    }
                    const box = entry.getBoundingClientRect();
                    const room = items.getBoundingClientRect();
                    return Math.max(room.top - box.top, box.bottom - room.bottom, room.left - box.left, box.right - room.right) + ring;
                }
                """);
            Assert.True(clipped <= 0.5, $"{theme}: the ring of « {await entry.TextContentAsync()} » is clipped by {clipped} px.");
            await page.Keyboard.PressAsync("Tab");
        }
    }

    [Theory, InEachTheme]
    public async Task ConsultationHeader_OnASmartphone_PutsTheSearchUnderTheMenu(string theme)
    {
        var page = await OpenAsync(theme, ConsultationPage, Smartphone);

        var menu = await page.Locator("app-scroll-row.consultation-menu").BoundingBoxAsync();
        var search = await page.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher" }).BoundingBoxAsync();

        Assert.True(search!.Y >= menu!.Y + menu.Height, "The search is not under the menu.");
    }

    // No list behind the field of the header: its cross (visuel/liste-albums/controles.md), shown only while a text is
    // typed, in the color of the magnifier, a target for a finger within the field, follows it in the keyboard path and
    // empties it, the focus going back to the field.
    [Theory, InEachTheme]
    public async Task HeaderSearch_ItsCross_ShownWhileATextIsTyped_EmptiesTheField_AndGivesItBackTheFocus(string theme)
    {
        var page = await OpenAsync(theme, AdminFramePage.Path, Smartphone);
        var field = page.GetByRole(AriaRole.Searchbox, new() { Name = "Retrouver une fiche" });
        var cross = page.Locator("header").GetByRole(AriaRole.Button, new() { Name = "Effacer la recherche" });
        await Assertions.Expect(cross).ToBeHiddenAsync();

        await field.FillAsync("Blueberry");

        await Assertions.Expect(cross).ToBeVisibleAsync();
        Assert.True(await cross.EvaluateAsync<bool>(SameColorAs("--color-header-icon")), "The cross is not in the color of the magnifier.");
        var (box, within) = (await cross.BoundingBoxAsync(), await field.BoundingBoxAsync());
        Assert.True(box!.Width >= 24 && box.Height >= 24, $"The cross is a target of {box.Width}×{box.Height} px.");
        Assert.True(box.X >= within!.X && box.X + box.Width <= within.X + within.Width, "The cross is not within the field.");

        await field.PressAsync("Tab");
        await Assertions.Expect(cross).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(field).ToHaveValueAsync("");
        await Assertions.Expect(field).ToBeFocusedAsync();
        await Assertions.Expect(cross).ToBeHiddenAsync();
    }

    // Whether the color of the element is the one of a custom property of the theme, as the browser computes it.
    internal static string SameColorAs(string property) =>
        $"element => {{ const probe = document.createElement('span'); probe.style.color = 'var({property})'; document.body.append(probe); " +
        "const expected = getComputedStyle(probe).color; probe.remove(); return getComputedStyle(element).color === expected; }";

    [GeneratedRegex(@"\?entry=%23$")]
    private static partial Regex EntryNumberUrl();

    [GeneratedRegex(@"\?page=2$")]
    private static partial Regex SecondPageUrl();

    // A saved search, which the arrow of the entry « Recherche avancée » needs to be shown.
    private async Task PostSavedSearchAsync(string name)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/saved-searches", new SavedSearchContent(
            name, null, EntityKind.Genre, new SearchGroup(SearchOperator.And, [new SearchCriterion("label", SearchComparison.Contains, ["x"])]), []));
        response.EnsureSuccessStatusCode();
    }

    private async Task<IPage> OpenAsync(string theme, string path, ViewportSize? viewport = null)
    {
        var page = await NewPageAsync(theme, viewport ?? new ViewportSize { Width = 1440, Height = 900 });
        await PageReadiness.GotoAsync(page, path);
        return page;
    }
}
