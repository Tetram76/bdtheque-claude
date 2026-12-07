extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Search;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// The saved searches in the consultation (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md), captured in each offered
/// theme on the application of the administration (<see cref="AdministrationApplication"/>), whose searches are fixed: the menu of
/// the arrow of « Recherche avancée », open; the replay of « Albums par titre » before its value is given, then with its value and
/// its results; and the replay of « Séries terminées », without variable condition, its results at once.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class SavedSearchReplayCaptureTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    private static readonly string[] States = ["menu", "values", "results", "without"];

    public static TheoryData<string, string, string> Captures
    {
        get
        {
            var captures = new TheoryData<string, string, string>();
            foreach (var theme in TestThemes.Covered)
            foreach (var state in States)
            foreach (var viewport in ScreenCaptureTests.Viewports.Keys)
                captures.Add(theme.Key, state, viewport);
            return captures;
        }
    }

    [LinuxTheory, EachTheme]
    [MemberData(nameof(Captures))]
    public async Task Screen_LooksLikeItsReference(string theme, string state, string viewport)
    {
        var page = await NewCapturePageAsync(theme, ScreenCaptureTests.Viewports[viewport]);
        switch (state)
        {
            case "menu":
                // The menu opened by its arrow, over the screen of the advanced search.
                await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
                await page.Locator("form.criteria[data-interactive]").WaitForAsync();
                await page.GetByRole(AriaRole.Button, new() { Name = "Recherches enregistrées", Exact = true }).ClickAsync();
                await page.Locator("#saved-searches-menu:popover-open").WaitForAsync();
                break;
            case "without":
                await PageReadiness.GotoAsync(page, AppPaths.SavedSearchReplay(await SavedSearchIdAsync("Séries terminées")));
                break;
            default:
                var saved = await SavedSearchIdAsync("Albums par titre");
                var address = state == "results"
                    ? new SavedSearchReplayAddress(saved, new Dictionary<string, IReadOnlyList<string>> { ["/conditions/0"] = ["Marsupilami"] })
                    : new SavedSearchReplayAddress(saved);
                await PageReadiness.GotoAsync(page, address.Href());
                // The values, an interactive island, once its circuit has rendered them.
                await page.Locator("form.criteria[data-interactive]").WaitForAsync();
                break;
        }

        CaptureStore.Verify(theme, $"saved-search-replay-{state}.{viewport}", await ScreenCaptureTests.CaptureAsync(page));
    }

    private async Task<Guid> SavedSearchIdAsync(string name)
    {
        using var api = Application.CreateApiClient();
        var list = await api.GetFromJsonAsync<Page<SavedSearchListItem>>("/catalog/saved-searches?pageSize=100");
        return Assert.Single(list!.Items, search => search.Name == name).Id;
    }
}
