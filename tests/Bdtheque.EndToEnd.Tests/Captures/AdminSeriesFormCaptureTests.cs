extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.EndToEnd.Tests.Controls;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// The entry form of a series, captured in each offered theme on the application of the administration
/// (<see cref="AdministrationApplication"/>), whose series and dates are fixed, without writing anything: a series with its
/// publisher, collection, authors and new editions, and a new series whose saving is to correct, its new editions pre-filled and its collection unavailable
/// until a publisher is chosen. In a window as high as the page, the bar of the form at its bottom
/// (<see cref="ScreenCaptureTests.CaptureAsync"/>).
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class AdminSeriesFormCaptureTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    private static readonly string[] States = ["edit", "new-error"];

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
        var path = state == "new-error" ? AppPaths.AdminNewSeries : AppPaths.AdminEditSeries(await SeriesIdAsync("Barracuda"));
        var page = await NewCapturePageAsync(theme, ScreenCaptureTests.Viewports[viewport]);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        // Captured as the user finds it, its first field with the focus of arrival (#716), or as the state below leaves it.
        await PageReadiness.WaitUntilEntryFormArrivedAsync(page);

        if (state == "new-error")
        {
            await ControlsPage.WaitUntilInteractiveAsync(page);
            // Without anything entered, there is nothing to create (visuel/saisie-album/contenu.md, #909).
            await page.Locator("#series-notes").FillAsync("À compléter.");
            await page.GetByRole(AriaRole.Button, new() { Name = "Créer la série" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
            // The title to correct gets the focus once the error is rendered (EntryForm.RevealProblemAsync): left only once it
            // has it, it would otherwise get it after the field is left, and be captured.
            var title = page.Locator("#series-title");
            await Assertions.Expect(title).ToBeFocusedAsync();
            await title.BlurAsync();
        }

        CaptureStore.Verify(theme, $"admin-series-{state}.{viewport}", await ScreenCaptureTests.CaptureAsync(page));
    }

    private async Task<Guid> SeriesIdAsync(string title)
    {
        using var api = Application.CreateApiClient();
        var list = await api.GetFromJsonAsync<SeriesAdminList>($"/admin/series?q={Uri.EscapeDataString(title)}");
        return Assert.Single(list!.Series.Items).Id;
    }
}
