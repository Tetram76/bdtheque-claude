extern alias frontend;

using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// Each screen implemented, captured in each offered theme, the theme being fixed rather than drawn: any difference with
/// the reference capture fails (choix-implementation/socle/themes.md, captures de référence). A screen
/// implemented adds itself to <see cref="Screens"/>; a theme added to the catalog gets its captures of every screen.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class ScreenCaptureTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    /// <summary>The widths of the mockups: a desktop screen and a smartphone (visuel/charte-graphique/maquettes.md).</summary>
    internal static readonly Dictionary<string, ViewportSize> Viewports = new()
    {
        ["desktop"] = new ViewportSize { Width = 1440, Height = 900 },
        ["smartphone"] = new ViewportSize { Width = 414, Height = 896 },
    };

    private static readonly Dictionary<string, string> Screens = new()
    {
        ["not-yet-implemented"] = AppPaths.NotYetImplemented,
        ["not-found"] = "/no-such-page",
        ["error"] = "/Error",
        ["audience"] = AppPaths.AudienceInformation,
        ["admin-login"] = AppPaths.AdminLogin,
        ["admin-logout"] = AppPaths.AdminLogout,
        // Not a screen: the page of the tests that presents the controls shared by the screens, until they use them.
        ["controls"] = Controls.ControlsPage.Path,
        // Nor this one: blocks side by side and one above the other, on which a theme draws its cases, until a screen does.
        ["cases"] = Theming.CasesPage.Path,
    };

    public static TheoryData<string, string, string> Captures
    {
        get
        {
            var captures = new TheoryData<string, string, string>();
            foreach (var theme in TestThemes.Covered)
            foreach (var screen in Screens.Keys)
            foreach (var viewport in Viewports.Keys)
                captures.Add(theme.Key, screen, viewport);
            return captures;
        }
    }

    [LinuxTheory, EachTheme]
    [MemberData(nameof(Captures))]
    public async Task Screen_LooksLikeItsReference(string theme, string screen, string viewport)
    {
        var page = await NewCapturePageAsync(theme, Viewports[viewport]);
        await PageReadiness.GotoAsync(page, Screens[screen]);

        CaptureStore.Verify(theme, $"{screen}.{viewport}", await CaptureAsync(page));
    }

    // The elements stuck to the bottom of the screen, such as the bar of an entry form (visuel/saisie-album/contenu.md).
    private const string BarsStuckToTheBottom = """
        [...document.querySelectorAll("*")].filter(element => {
            const style = getComputedStyle(element);
            return style.position === "sticky" && style.bottom !== "auto";
        })
        """;

    /// <summary>
    /// The capture of the page once loaded, the way every screen is captured. A page with a bar stuck to the bottom of the
    /// screen is captured in a window as high as itself (choix-implementation/socle/themes.md, captures de référence):
    /// the bar lies at the bottom of the page, under the form, as at the end of its scrolling, and the capture does not
    /// change the window. A capture of the whole page beyond the window would leave the bar at the bottom of the window,
    /// over the form; and, enlarging the window while it is taken, it would change how the browser composites the bar, at
    /// a fraction of a pixel after the content above it: two renderings, depending on when it was taken (#343).
    /// <para>
    /// The bar is then captured no longer sticky, with nothing left to stick to: the browser composes the page again, and draws
    /// the bar with it, as in a page opened in that window. Left sticky, the bar stayed on the layer it had while the page
    /// scrolled, until anything made the browser compose the page again: each rounds a fraction of a pixel its own way, and
    /// the text of the bar was a pixel lower in the captures where that had happened (#849).
    /// </para>
    /// </summary>
    internal static async Task<byte[]> CaptureAsync(IPage page)
    {
        // Off the page, above and left of it, where neither the page laid out again nor the window enlarged below brings
        // anything: a click leaves the pointer on the element clicked, which the page moves before it is captured, and
        // what it hovers then depended on when the browser updated it (#383).
        await page.Mouse.MoveAsync(-1, -1);

        await FitWindowToPageAsync(page);
        // Relative rather than static, for its order above the page; its inset set aside, which would move it.
        await page.EvaluateAsync($"() => {BarsStuckToTheBottom}.forEach(bar => {{ bar.style.position = 'relative'; bar.style.insetBlockEnd = 'auto'; }})");

        await page.EvaluateAsync("() => document.fonts.ready");
        // Every screen in each of its states is shown here, and nowhere else: the one place where no button escapes the check.
        if (page.ViewportSize?.Width == Viewports["smartphone"].Width)
            await Controls.SmallButtons.AssertNoneAsync(page);

        return await page.ScreenshotAsync(new PageScreenshotOptions
        {
            FullPage = true,
            Animations = ScreenshotAnimations.Disabled,
            Caret = ScreenshotCaret.Hide,
        });
    }

    /// <summary>
    /// Makes the window as high as the page when the page has a bar stuck to the bottom of the screen, the way it is
    /// captured (<see cref="CaptureAsync"/>). A test that opens a modal dialog over such a page calls it before opening the
    /// dialog: the window is never changed under an open modal dialog (choix-implementation/socle/themes.md, captures de
    /// référence), which is then laid out once, in the window it is captured in; the window is refused to change otherwise
    /// (#762).
    /// </summary>
    internal static async Task FitWindowToPageAsync(IPage page)
    {
        if (!await page.EvaluateAsync<bool>($"() => {BarsStuckToTheBottom}.length > 0"))
            return;

        var height = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
        if (height == page.ViewportSize!.Height)
            return;

        if (await page.EvaluateAsync<bool>("() => document.querySelector('dialog:modal') !== null"))
            throw new InvalidOperationException(
                $"The window of a page with a bar stuck to the bottom of the screen ({page.ViewportSize.Height} px high, the page {height} px) is changed under an open modal dialog: call {nameof(FitWindowToPageAsync)} before opening the dialog.");

        await page.SetViewportSizeAsync(page.ViewportSize.Width, height);
        await PageReadiness.WaitAsync(page);
    }
}
