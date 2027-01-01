extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Controls;

/// <summary>
/// The blocks of an entry form take the whole width of the page, as its title and its save bar do: no form has a side column
/// any more, and none keeps an empty margin for one (visuel/saisie-album/contenu.md, #932).
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class EntryFormWidthTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    [Theory, InEachTheme]
    public async Task Blocks_TakeTheWholeWidthOfThePage(string theme)
    {
        var page = await NewPageAsync(theme, new ViewportSize { Width = 1440, Height = 1000 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminNewAlbum);

        foreach (var path in new[] { AppPaths.AdminNewAlbum, AppPaths.AdminNewSeries, AppPaths.AdminNewPublisher, AppPaths.AdminSettings })
        {
            await PageReadiness.GotoAsync(page, path);
            // The circuit replaces the prerendered form: an element measured meanwhile may have left the page.
            await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

            Assert.Equal((path, await WidthAsync(page, ".entry-form")), (path, await WidthAsync(page, ".entry-form-blocks")));
        }
    }

    private static Task<double> WidthAsync(IPage page, string selector) =>
        page.Locator(selector).EvaluateAsync<double>("element => element.getBoundingClientRect().width");
}
