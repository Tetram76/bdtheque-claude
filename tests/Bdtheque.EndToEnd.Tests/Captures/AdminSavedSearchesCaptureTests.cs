extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Search;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// The saved searches of the administration, captured in each offered theme on the application of the administration
/// (<see cref="AdministrationApplication"/>), whose searches and dates are fixed: their list, a search described under its name;
/// the advanced search opened on a saved search, its variable condition marked; and the panel of its saving over it.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class AdminSavedSearchesCaptureTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    private static readonly string[] States = ["list", "search", "saving"];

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
        // The advanced search is a page of the consultation, which asks for no login: the administrator signs in on the list.
        await ApplicationHost.SignInAsync(page, AppPaths.AdminSavedSearches);
        if (state != "list")
        {
            var saved = await SavedSearchIdAsync("Albums par titre");
            await PageReadiness.GotoAsync(page, new AdvancedSearchAddress(Saved: saved, Saving: state == "saving").Href());
            // The criteria, an interactive island, once its circuit has rendered them; the panel, as its circuit renders it.
            await page.Locator("form.criteria[data-interactive]").WaitForAsync();
            if (state == "saving")
                await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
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
