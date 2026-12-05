extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// The saved searches of the administration, captured in each offered theme on the application of the administration
/// (<see cref="AdministrationApplication"/>), whose searches and dates are fixed: their list, a search described under its name,
/// and the same filtered, the panel of its filters open;
/// the screen of the administration opened on a saved search, its variable condition marked; and the panel of its saving over it.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class AdminSavedSearchesCaptureTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    private static readonly string[] States = ["list", "filters", "search", "saving"];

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
        // The list, or filtered on its searches with variable conditions, the panel of its filters open.
        await ApplicationHost.SignInAsync(page, state == "filters" ? $"{AppPaths.AdminSavedSearches}?parameterized=true&filters=open" : AppPaths.AdminSavedSearches);
        if (state is not ("list" or "filters"))
        {
            var saved = await SavedSearchIdAsync("Albums par titre");
            // The screen of the administration as its list opens it; the criteria, an interactive island, once its circuit has
            // rendered them.
            await PageReadiness.GotoAsync(page, AppPaths.AdminEditSavedSearch(saved));
            await page.Locator("form.criteria[data-interactive]").WaitForAsync();
            if (state == "saving")
            {
                // The panel of the saving over it, opened by its button of the bar, the window already as high as the page: the
                // bar stuck to the bottom of the screen sets its height, never changed under the dialog (#762).
                await ScreenCaptureTests.FitWindowToPageAsync(page);
                await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la recherche…", Exact = true }).ClickAsync();
                await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
            }
        }
        else
            await PageReadiness.WaitAsync(page);

        CaptureStore.Verify(theme, $"admin-saved-searches-{state}.{viewport}", await ScreenCaptureTests.CaptureAsync(page));
    }

    private async Task<Guid> SavedSearchIdAsync(string name)
    {
        using var api = Application.CreateApiClient();
        var list = await api.GetFromJsonAsync<Page<SavedSearchAdminListItem>>($"/admin/saved-searches?q={Uri.EscapeDataString(name)}");
        return Assert.Single(list!.Items).Id;
    }
}
