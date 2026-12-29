extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The rows of the lists of the consultation as cards, on a smartphone (visuel/charte-graphique/convivialite-et-efficacite.md,
/// nombre nul): neither a zero nor a data absent shown, which only a column has a dash for. On the application of the
/// administration (<see cref="AdministrationApplication"/>), whose records leave some of their data absent.
/// </summary>
[Collection(AdministrationApplication.Name)]
public sealed class CatalogListCardsTests(AdministrationApplication application) : BrowserTest<AdministrationApplication>(application)
{
    [Theory]
    [InEachTheme(AppPaths.Albums)]
    [InEachTheme(AppPaths.Series)]
    [InEachTheme(AppPaths.Authors)]
    public async Task Rows_ADataAbsent_ADashInItsColumn_NothingOnACard(string theme, string path)
    {
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = 1280, Height = 900 });
        await PageReadiness.GotoAsync(page, path);
        var dashes = page.Locator("[role=table] .not-set").Filter(new() { Visible = true });

        await Assertions.Expect(dashes).Not.ToHaveCountAsync(0);
        await page.SetViewportSizeAsync(414, 900);

        await Assertions.Expect(dashes).ToHaveCountAsync(0);
    }
}
