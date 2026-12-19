extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Controls;

/// <summary>
/// The size of the buttons on a smartphone (visuel/charte-graphique/convivialite-et-efficacite.md, #825): none is smaller than
/// 40 px, which a finger touches without missing it, but the cross of a condition of the plan of the advanced search, which keeps
/// its 24 px in a compact line and only reaches 40 px by its touch area. On a wider screen, a pointer aims: each button keeps
/// its own size (ControlsTests, the cross of the choice of a record).
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class ButtonSizeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly ViewportSize Smartphone = new() { Width = 414, Height = 896 };

    // Every button shown in the page smaller than 40 px in one of its dimensions, by its class and its name. What is not a button
    // to touch is left out: a word of a sentence that acts as a link (an addition, a restoring), and the parts of a line of the
    // plan of the advanced search, compact by decision of the user (#768), its cross reaching 40 px by its touch area only.
    private const string SmallButtons = """
        () => [...document.querySelectorAll('button, [role=button], a.button, a.tag-remove, summary')]
            .filter(element => !element.closest('.visually-hidden') && !element.matches('.visually-hidden'))
            .filter(element => !element.matches('.criteria-add-link, .tag-restore, .rating-clear, .sort-key-reset, .redo-line-action, .criteria-menu-back'))
            .filter(element => !element.closest('.criteria-plan .criteria-line'))
            .map(element => [element, element.getBoundingClientRect()])
            .filter(([element, box]) => box.width > 0 && box.height > 0 && getComputedStyle(element).visibility !== 'hidden')
            .filter(([, box]) => box.width < 39.5 || box.height < 39.5)
            .map(([element, box]) => `${element.className} « ${element.getAttribute('aria-label') ?? element.textContent.trim()} » ${box.width}x${box.height}`)
        """;

    // The header of the consultation: the chevron of its menu, the arrow of the saved searches, the cross of its search.
    [Theory, InEachTheme]
    public async Task ConsultationHeader_OnASmartphone_HasNoButtonUnder40px(string theme)
    {
        await PostSavedSearchAsync($"Genres {Guid.NewGuid():N}"[..15]);
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, AppPaths.AudienceInformation);
        var header = page.Locator(".app-header");
        await header.GetByRole(AriaRole.Searchbox).FillAsync("Tintin");

        await Assertions.Expect(header.Locator(".scroll-row-chevron[data-direction='end']")).ToBeVisibleAsync();
        await Assertions.Expect(header.GetByRole(AriaRole.Button, new() { Name = "Recherches enregistrées", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(header.Locator(".search-clear")).ToBeVisibleAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>(SmallButtons));
    }

    // The controls shared by the screens: the cross of the choice of a record, that of a removable tag, the menu of the actions.
    [Theory, InEachTheme]
    public async Task Controls_OnASmartphone_HaveNoButtonUnder40px(string theme)
    {
        var token = $"Lagaffe{Guid.NewGuid():N}"[..13];
        await PostGenreAsync(token);
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, ControlsPage.Path);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        var input = page.GetByRole(AriaRole.Combobox, new() { Name = "Genre" });
        await input.PressSequentiallyAsync(token);
        await Assertions.Expect(page.GetByRole(AriaRole.Listbox, new() { Name = "Suggestions" }).GetByRole(AriaRole.Option).First).ToBeVisibleAsync();
        await input.PressAsync("ArrowDown");
        await input.PressAsync("Enter");

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « {token} »" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".tag-remove")).ToBeVisibleAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>(SmallButtons));
    }

    // The cross of a condition keeps its 24 px, and its line its height; its touch area covers the end of the line over its whole
    // height, 40 px wide, and never the next line.
    [Theory, InEachTheme]
    public async Task CrossOfACondition_OnASmartphone_Keeps24px_ItsTouchArea40pxWide_WithinItsLine(string theme)
    {
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        // The criteria rendered by their circuit, which draws them anew once it starts: the prerendered cross would be gone.
        await page.Locator("form.criteria[data-interactive]").WaitForAsync();
        var cross = page.Locator(".criteria-plan .criteria-line .criteria-remove").First;
        await Assertions.Expect(cross).ToBeVisibleAsync();

        var hits = await cross.EvaluateAsync<double[]>("""
            cross => {
                const line = cross.closest('.criteria-line').getBoundingClientRect();
                const box = cross.getBoundingClientRect();
                // A pixel and a half from each edge: the browser hits whole pixels, and a line starts at a fraction of one.
                const hit = (x, y) => document.elementFromPoint(x, y) === cross ? 1 : 0;
                return [box.width, box.height,
                    hit(line.right - 38.5, line.top + 1.5), hit(line.right - 1.5, line.bottom - 1.5),
                    hit(line.right - 41.5, (line.top + line.bottom) / 2),
                    hit(line.right - 20, line.top - 1.5), hit(line.right - 20, line.bottom + 1.5)];
            }
            """);

        Assert.Equal([24, 24, 1, 1, 0, 0, 0], hits);
    }

    private async Task PostGenreAsync(string label)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/genres", new CreateGenreRequest(label));
        response.EnsureSuccessStatusCode();
    }

    // A saved search, which the arrow of the entry « Recherche avancée » needs to be shown.
    private async Task PostSavedSearchAsync(string name)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/saved-searches", new SavedSearchContent(
            name, null, EntityKind.Genre, new SearchGroup(SearchOperator.And, [new SearchCriterion("label", SearchComparison.Contains, ["x"])]), []));
        response.EnsureSuccessStatusCode();
    }
}
