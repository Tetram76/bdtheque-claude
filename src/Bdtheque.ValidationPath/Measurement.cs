using System.Text.Json;
using Bdtheque.Frontend.Theming;
using Bdtheque.ValidationGuide;
using Microsoft.Playwright;

namespace Bdtheque.ValidationPath;

/// <summary>The rules a state uses in a theme and at a width.</summary>
/// <param name="Used">The rules its page uses as it opens, its simple actions done.</param>
/// <param name="Forced">The rules it uses once the interactions they wait for are brought about (<see cref="Interactions"/>).</param>
public sealed record StateUsage(string Theme, int Width, string State, IReadOnlyList<string> Used, IReadOnlyList<string> Forced);

/// <summary>What a measurement in one environment found.</summary>
/// <param name="Unmatched">
/// The rules received by the browser that no source names alike: a compilation of the styles the inventory does not read
/// the same, to correct before choosing a path.
/// </param>
public sealed record Measurements(StateEnvironment Environment, IReadOnlyList<StateUsage> Usages, IReadOnlyList<string> Unmatched);

/// <summary>
/// Measures, in the validation environment, the style rules each state uses, in each offered theme, at the widths of the
/// reference captures, by the coverage of the rules of Chromium (<c>CSS.startRuleUsageTracking</c>).
/// </summary>
public sealed class Measurement(Uri frontend, string login, string password, TextWriter log)
{
    /// <summary>The widths of the windows of a step, those of the reference captures (choix-implementation/socle/themes.md).</summary>
    public static readonly IReadOnlyList<(int Width, int Height)> Windows = [(1440, 900), (414, 896)];

    // The page loaded, past the welcome screen of the first request of a browser, and drawn by « La planche encrée »; then
    // its stylesheets applied, its fonts laid out and two frames drawn. The same judgement as the tests of bout en bout
    // (tests/Bdtheque.EndToEnd.Tests/PageReadiness.cs), each by a single call that the driver polls.
    private const string LoadedAndDrawn = """
        () => document.readyState === "complete" && !document.documentElement.hasAttribute("data-welcome")
            && (document.documentElement.dataset.theme !== "planche"
                || [...document.querySelectorAll(".block")].every(block => block.offsetWidth <= 1 || block.dataset.drawn !== undefined))
            && !document.querySelector(".entry-form:not([data-interactive]), .side-panel-form:not([data-interactive])")
        """;

    private const string Settled = """
        async () => {
            await document.fonts.ready;
            await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
        }
        """;

    /// <summary>Measures the states of an environment, in every offered theme and at both widths.</summary>
    /// <param name="states">The states that exist in the environment.</param>
    /// <param name="landmarks">The landmarks of its data, none without them.</param>
    public async Task<Measurements> MeasureAsync(
        StateEnvironment environment, IReadOnlyList<ValidationState> states, IReadOnlyDictionary<string, Guid> landmarks)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var usages = new List<StateUsage>();
        var unmatched = new SortedSet<string>(StringComparer.Ordinal);
        var known = CssInventory.SharedRules(Repository.Root).Select(rule => rule.Key)
            .Concat(ThemeCatalog.Offered.SelectMany(theme => CssInventory.ThemeRules(Repository.Root, theme.Stylesheet)).Select(rule => rule.Key))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var theme in ThemeCatalog.Offered.Select(theme => theme.Key))
        {
            foreach (var (width, height) in Windows)
            {
                await log.WriteLineAsync($"{environment} · {theme} · {width} px");
                await using var context = await browser.NewContextAsync(new()
                {
                    BaseURL = frontend.ToString(),
                    ViewportSize = new() { Width = width, Height = height },
                    Locale = "fr-FR",
                    TimezoneId = "Europe/Paris",
                    ReducedMotion = ReducedMotion.NoPreference,
                });
                var page = await context.NewPageAsync();
                await using var session = new TrackedPage(page, await context.NewCDPSessionAsync(page));
                await GotoAsync(page, GuideContent.InTheme("/", theme));
                await session.EnableAsync();
                var signedIn = false;
                // The pages a visitor sees before signing in, the sign-in page among them; then those of the administrator.
                foreach (var state in states.OrderBy(state => state.SignedIn))
                {
                    if (state.SignedIn && !signedIn)
                    {
                        await SignInAsync(page);
                        signedIn = true;
                    }

                    var (address, missing) = GuideContent.Resolve(state, landmarks);
                    if (address is null)
                        throw new InvalidOperationException($"The state '{state.Id}' needs landmarks the data did not load: {string.Join(", ", missing)}.");
                    var usage = await MeasureAsync(page, session, GuideContent.InTheme(address, theme), state, width == Windows[0].Width);
                    usages.Add(new StateUsage(theme, width, state.Id, usage.Used, usage.Forced));
                    unmatched.UnionWith(usage.Used.Concat(usage.Forced).Where(key => !known.Contains(key)));
                    await log.WriteLineAsync($"  {state.Id}: {usage.Used.Count} rules, {usage.Forced.Count} by interaction");
                }
            }
        }

        return new Measurements(environment, usages, [.. unmatched]);
    }

    private static async Task<(IReadOnlyList<string> Used, IReadOnlyList<string> Forced)> MeasureAsync(
        IPage page, TrackedPage session, string address, ValidationState state, bool pointer)
    {
        await session.StartAsync();
        await GotoAsync(page, address);
        foreach (var action in state.ActionsOrNone)
        {
            var target = page.Locator(action.Target).First;
            if (action.Kind == ActionKind.Click)
                await target.ClickAsync();
            else
                await target.HoverAsync();
            if (action.Await is { } awaited)
                await page.Locator(awaited).First.WaitForAsync();
            await page.EvaluateAsync(Settled);
        }

        var used = await session.TakeAsync();
        // The interactions, on the elements of the rules that wait for them; the pointer only where there is one, on a large
        // screen, the keyboard at both widths.
        await session.ForceInteractionsAsync(pointer);
        await page.EvaluateAsync(Settled);
        var forced = (await session.StopAsync()).Except(used, StringComparer.Ordinal).ToList();
        return (used, forced);
    }

    private async Task SignInAsync(IPage page)
    {
        await GotoAsync(page, "/admin/login");
        await page.Locator("input[name='Login']").FillAsync(login);
        await page.Locator("input[name='Password']").FillAsync(password);
        await page.Locator("form button[type='submit']").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/admin/login", StringComparison.Ordinal));
        await WaitReadyAsync(page);
    }

    private static async Task GotoAsync(IPage page, string address)
    {
        await page.GotoAsync(address);
        await WaitReadyAsync(page);
    }

    private static async Task WaitReadyAsync(IPage page)
    {
        // The handle of the value the wait returns, of no use.
        await (await page.WaitForFunctionAsync(LoadedAndDrawn)).DisposeAsync();
        await page.EvaluateAsync(Settled);
    }

    /// <summary>A page whose rules used are tracked through the protocol of Chromium.</summary>
    private sealed class TrackedPage(IPage page, ICDPSession session) : IAsyncDisposable
    {
        private readonly Dictionary<string, string> _urls = new(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<CssRule>> _rules = new(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<CssRule>> _rulesByUrl = new(StringComparer.Ordinal);

        public async Task EnableAsync()
        {
            session.Event("CSS.styleSheetAdded").OnEvent += (_, payload) =>
            {
                if (payload is not { } added)
                    return;
                var header = added.GetProperty("header");
                var url = header.GetProperty("sourceURL").GetString();
                if (!string.IsNullOrEmpty(url))
                    lock (_urls)
                        _urls[header.GetProperty("styleSheetId").GetString()!] = url;
            };
            await session.SendAsync("DOM.enable");
            await session.SendAsync("CSS.enable");
        }

        public async Task StartAsync() => await session.SendAsync("CSS.startRuleUsageTracking");

        /// <summary>The rules used since the tracking started or was last taken.</summary>
        public async Task<IReadOnlyList<string>> TakeAsync() =>
            await KeysAsync((await session.SendAsync("CSS.takeCoverageDelta"))!.Value.GetProperty("coverage"));

        public async Task<IReadOnlyList<string>> StopAsync() =>
            await KeysAsync((await session.SendAsync("CSS.stopRuleUsageTracking"))!.Value.GetProperty("ruleUsage"));

        /// <summary>Brings about, on a few elements of each rule that waits for one, the interactions it waits for.</summary>
        /// <remarks>
        /// On the page as it is: one drawn again between the finding of its elements and their forcing (a render that ends late)
        /// no longer has some of them, which the browser refuses to force; their elements are then found again, on the page
        /// drawn anew, a few times at most.
        /// </remarks>
        public async Task ForceInteractionsAsync(bool pointer)
        {
            const int attempts = 3;
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await ForceInteractionsOnceAsync(pointer);
                    return;
                }
                catch (PlaywrightException exception) when (attempt < attempts && exception.Message.Contains("Could not find node", StringComparison.Ordinal))
                {
                    // The page was drawn again: its elements are found anew at the next attempt.
                }
            }
        }

        private async Task ForceInteractionsOnceAsync(bool pointer)
        {
            var document = (await session.SendAsync("DOM.getDocument", new() { ["depth"] = 0 }))!.Value.GetProperty("root").GetProperty("nodeId").GetInt32();
            var forced = new Dictionary<int, HashSet<string>>();
            foreach (var selector in (await LoadedRulesAsync()).Select(rule => rule.Selector))
            {
                var classes = Interactions.Forced(selector).Where(name => pointer || name is not ("hover" or "active")).ToList();
                if (classes.Count == 0)
                    continue;
                JsonElement? found;
                try
                {
                    found = await session.SendAsync("DOM.querySelectorAll", new() { ["nodeId"] = document, ["selector"] = Interactions.ElementsOf(selector) });
                }
                catch (PlaywrightException)
                {
                    // A selector no query takes (a pseudo-class of the browser alone): its rule is left to the other states.
                    continue;
                }
                foreach (var node in found!.Value.GetProperty("nodeIds").EnumerateArray().Take(3))
                {
                    if (!forced.TryGetValue(node.GetInt32(), out var set))
                        forced[node.GetInt32()] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.UnionWith(classes);
                }
            }

            foreach (var (node, classes) in forced)
                await session.SendAsync("CSS.forcePseudoState", new() { ["nodeId"] = node, ["forcedPseudoClasses"] = classes.ToArray() });
        }

        public async ValueTask DisposeAsync() => await session.DetachAsync();

        private async Task<IReadOnlyList<CssRule>> LoadedRulesAsync()
        {
            string[] sheets;
            lock (_urls)
                sheets = [.. _urls.Keys];
            var rules = new List<CssRule>();
            foreach (var sheet in sheets)
                rules.AddRange(await RulesOfAsync(sheet));
            return rules.DistinctBy(rule => rule.Key).ToList();
        }

        private async Task<IReadOnlyList<string>> KeysAsync(JsonElement usages)
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var usage in usages.EnumerateArray())
            {
                if (!usage.GetProperty("used").GetBoolean())
                    continue;
                var rules = await RulesOfAsync(usage.GetProperty("styleSheetId").GetString()!);
                var start = (int)usage.GetProperty("startOffset").GetDouble();
                var rule = rules.Where(rule => rule.Start <= start && start < rule.End).MaxBy(rule => rule.Start);
                if (rule is not null)
                    keys.Add(rule.Key);
            }
            return [.. keys];
        }

        private async Task<IReadOnlyList<CssRule>> RulesOfAsync(string sheet)
        {
            if (_rules.TryGetValue(sheet, out var known))
                return known;
            string? url;
            lock (_urls)
                _urls.TryGetValue(sheet, out url);
            if (url is null || new Uri(url).Host != new Uri(page.Url).Host)
                return _rules[sheet] = [];
            if (!_rulesByUrl.TryGetValue(url, out var rules))
            {
                var text = (await session.SendAsync("CSS.getStyleSheetText", new() { ["styleSheetId"] = sheet }))!.Value.GetProperty("text").GetString()!;
                _rulesByUrl[url] = rules = CssInventory.Received(url, text);
            }
            return _rules[sheet] = rules;
        }
    }
}
