extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;
using frontend::Bdtheque.Frontend.Theming;

namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The touches of « Le festival en métro » (visuel/dashboard/le-festival-en-metro.md ;
/// visuel/administration/declinaison-par-theme.md), in a browser: a station, a white disk ringed in navy, before the title
/// of each block, under the name of its station; on the home page, the coral line of the festival, its stations and its
/// terminuses; the logo preceded by its coral disk marked « B »; round blocks, without a frame.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class FestivalThemeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    internal static readonly ViewportSize Desktop = new() { Width = 1440, Height = 900 };

    private const string Navy = "rgb(27, 35, 80)";
    internal const string Coral = "rgb(232, 99, 80)";
    private const string White = "rgb(255, 255, 255)";

    [Fact]
    public async Task BlockTitles_ArePrecededByAStation()
    {
        var page = await OpenAsync(CasesPage.Path);

        var station = await page.Locator(".block-title").First.EvaluateAsync<string[]>("""
            title => {
                const style = getComputedStyle(title, '::before');
                return [style.borderTopWidth, style.borderTopColor, style.backgroundColor, style.borderTopLeftRadius];
            }
            """);

        Assert.Equal(["6px", Navy, White, "50%"], station);
    }

    [Fact]
    public async Task BlockMentions_NameTheStationOfTheirBlock()
    {
        var page = await OpenAsync(CasesPage.Path);

        var mention = await page.Locator(".block-kicker").First.EvaluateAsync<string[]>(
            "kicker => [getComputedStyle(kicker).display, getComputedStyle(kicker, '::before').content]");

        Assert.Equal(["block", "\"Station \" / \"\""], mention);
    }

    [Fact]
    public async Task Blocks_AreRoundWithoutAFrame()
    {
        var page = await OpenAsync(CasesPage.Path);

        var block = await page.Locator(".block").Nth(1).EvaluateAsync<string[]>(
            "block => [getComputedStyle(block).borderTopWidth, getComputedStyle(block).borderTopLeftRadius]");

        Assert.Equal(["0px", "24px"], block);
    }

    [Fact]
    public async Task Logo_IsPrecededByItsCoralDisk()
    {
        var page = await OpenAsync(AppPaths.Home);

        var disk = await page.Locator(".app-logo").First.EvaluateAsync<string[]>("""
            logo => {
                const style = getComputedStyle(logo, '::before');
                return [style.content, style.backgroundColor, style.color, style.borderTopLeftRadius];
            }
            """);

        Assert.Equal(["\"B\" / \"\"", Coral, Navy, "50%"], disk);
    }

    [Fact]
    public async Task Page_UsesTheFontOfTheTheme_ServedByTheApplication()
    {
        var page = await OpenAsync(CasesPage.Path);

        Assert.True(await page.EvaluateAsync<bool>(
            "family => [...document.fonts].some(font => font.family.replaceAll('\"', '') === family && font.status === 'loaded')", "Bricolage Grotesque"),
            "No face of Bricolage Grotesque was loaded from the Application.");
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Festival.Key, Desktop);
        await PageReadiness.GotoAsync(page, path);
        await page.EvaluateAsync("() => document.fonts.ready");
        return page;
    }
}

/// <summary>The welcome screen of an empty collection: a line of three stations, under construction.</summary>
[Collection(EmptyCollectionApplication.Name)]
public sealed class EmptyCollectionFestivalThemeTests(EmptyCollectionApplication application) : BrowserTest<EmptyCollectionApplication>(application)
{
    // The plan of a line under construction is in the station of the entrance (visuel/dashboard/le-festival-en-metro.md, Collection vide).
    [Fact]
    public async Task EmptyCollection_IsALineOfThreeStations_BetweenTwoTerminuses()
    {
        var page = await NewPageInThemeAsync(ThemeCatalog.Festival.Key, FestivalThemeTests.Desktop);
        await PageReadiness.GotoAsync(page, AppPaths.Home);

        var stations = await page.Locator(".home-board-empty .block[data-area]").EvaluateAllAsync<string[]>("""
            blocks => blocks.map(block => {
                const station = getComputedStyle(block, '::after');
                return station.content === '"N" / ""' ? 'terminus' : station.borderTopColor === 'rgb(27, 35, 80)' ? 'station' : 'none';
            })
            """);
        var track = await page.Locator(".home-board-empty [data-area='browse']").EvaluateAsync<string>(
            "block => getComputedStyle(block, '::before').backgroundColor");

        Assert.Equal(["terminus", "station", "terminus"], stations);
        Assert.Equal(FestivalThemeTests.Coral, track);
        await Assertions.Expect(page.Locator(".empty-collection-construction")).ToBeVisibleAsync();
    }
}
