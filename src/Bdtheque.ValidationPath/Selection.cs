using Bdtheque.Frontend.Theming;
using Bdtheque.ValidationGuide;

namespace Bdtheque.ValidationPath;

/// <summary>
/// Chooses the path of validation of a theme (gestion-projet/revue-tickets/validation-fonctionnelle.md, thème ajouté): what a
/// theme changes, never every rule of every screen. A theme gives its values to the contracts of the base theme, which the
/// screens read, and draws what it has of its own in its sheet (choix-implementation/deploiement/guide-de-validation-d-un-theme.md). The path is therefore
/// the smallest set of states that shows every contract the screens read, the screens of the identity of a theme first; then,
/// for each theme, the fewest states that add what its own sheet draws and those do not show.
/// </summary>
public static class Selection
{
    /// <summary>The prefix of the key of a contract among what the path covers.</summary>
    public const string ContractPrefix = "contract ";

    /// <summary>The rules of a sheet the path covers: all, but those the catalogue or the validation leaves out.</summary>
    public static IReadOnlyList<CssRule> RulesToCover(IReadOnlyList<CssRule> rules, StateCatalog catalog)
    {
        var excluded = catalog.ExcludedSheetsOrNone.Select(sheet => sheet.File).ToHashSet(StringComparer.Ordinal);
        var excludedRules = catalog.ExcludedRulesOrNone.SelectMany(entry => entry.Keys).ToHashSet(StringComparer.Ordinal);
        return [.. rules.Where(rule => !excluded.Contains(rule.File) && !excludedRules.Contains(rule.Key) && !OutOfValidation(rule))];
    }

    /// <summary>
    /// The contracts the path covers, by their key: those of the base theme that a rule of the shared sheets reads, but those
    /// the catalogue leaves out.
    /// </summary>
    public static IReadOnlyList<string> ContractsToCover(IReadOnlyList<CssRule> shared, IReadOnlySet<string> contracts, StateCatalog catalog)
    {
        var excluded = catalog.ExcludedContractsOrNone.SelectMany(entry => entry.Contracts).ToHashSet(StringComparer.Ordinal);
        return [.. shared.SelectMany(rule => rule.Contracts).Where(contracts.Contains).Where(name => !excluded.Contains(name))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(name => ContractPrefix + name)];
    }

    /// <summary>
    /// Whether the validation leaves a rule out: the reduced motion, which it does not judge, and the print, which is no screen.
    /// </summary>
    public static bool OutOfValidation(CssRule rule)
    {
        var context = rule.Key.Split(" :: ")[1];
        return context.Contains("prefers-reduced-motion", StringComparison.Ordinal)
            || context.Split([' ', '(', ')', ',', '|'], StringSplitOptions.RemoveEmptyEntries).Contains("print", StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether the path kept in the guide is computed from the stylesheets and the states as they are in the repository: only
    /// otherwise does it need computing again, and the validation environment starting for it.
    /// </summary>
    public static bool IsCurrent(string root, GuideContent content) => Fingerprint(root, content.Catalog) == content.Path.Fingerprint;

    /// <summary>
    /// The fingerprint of what a path is computed from: the rules of the shared sheets with the contracts they read, the rules
    /// of the sheet of each theme, what the catalogue leaves out, and the states.
    /// </summary>
    public static string Fingerprint(string root, StateCatalog catalog) =>
        Fingerprint(CssInventory.SharedRules(root), CssInventory.Contracts(root), ThemeSheets(root), catalog);

    /// <inheritdoc cref="Fingerprint(string, StateCatalog)"/>
    public static string Fingerprint(
        IReadOnlyList<CssRule> sharedRules, IReadOnlySet<string> baseContracts,
        IReadOnlyDictionary<string, IReadOnlyList<CssRule>> themeRules, StateCatalog catalog)
    {
        var shared = RulesToCover(sharedRules, catalog);
        var contracts = ContractsToCover(shared, baseContracts, catalog);
        var themes = themeRules.OrderBy(sheet => sheet.Key, StringComparer.Ordinal).SelectMany(sheet => RulesToCover(sheet.Value, catalog)).Select(rule => rule.Key);
        return CssInventory.Fingerprint(
            shared.Select(rule => $"{rule.Key} => {string.Join(' ', rule.Contracts)}").Concat(contracts).Concat(themes),
            catalog.States.Select(state =>
                $"{state.Id}|{state.Address}|{state.Environment}|{state.Anonymous}|{state.Administrator}|" +
                string.Join(";", state.ActionsOrNone.Select(action => $"{action.Kind}:{action.Target}:{action.Await}"))));
    }

    /// <summary>The rules of the sheet of each offered theme.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<CssRule>> ThemeSheets(string root) =>
        ThemeCatalog.Offered.ToDictionary(theme => theme.Key, theme => CssInventory.ThemeRules(root, theme.Stylesheet), StringComparer.Ordinal);

    /// <summary>Chooses the path from the stylesheets of the repository and the measurements of the states.</summary>
    public static ThemePath Choose(string root, StateCatalog catalog, IReadOnlyList<Measurements> measurements) =>
        Choose(CssInventory.SharedRules(root), CssInventory.Contracts(root), ThemeSheets(root), catalog, measurements);

    /// <summary>Chooses the path from the rules of the shared sheets, the contracts of the base theme and the sheets of the themes.</summary>
    public static ThemePath Choose(
        IReadOnlyList<CssRule> sharedRules, IReadOnlySet<string> baseContracts, IReadOnlyDictionary<string, IReadOnlyList<CssRule>> themeRules,
        StateCatalog catalog, IReadOnlyList<Measurements> measurements)
    {
        var shared = RulesToCover(sharedRules, catalog);
        var contracts = ContractsToCover(shared, baseContracts, catalog);
        var contractSet = contracts.ToHashSet(StringComparer.Ordinal);
        var sharedByKey = shared.ToDictionary(rule => rule.Key, StringComparer.Ordinal);
        var themeSheets = themeRules.ToDictionary(
            sheet => sheet.Key,
            sheet => RulesToCover(sheet.Value, catalog).ToDictionary(rule => rule.Key, StringComparer.Ordinal),
            StringComparer.Ordinal);

        // A state measured again, alone, replaces its former measurement; a state no longer in the catalogue is left out.
        var known = catalog.States.Select(state => state.Id).ToHashSet(StringComparer.Ordinal);
        var usages = measurements.SelectMany(measurement => measurement.Usages)
            .Where(usage => known.Contains(usage.State))
            .GroupBy(usage => (usage.Theme, usage.Width, usage.State))
            .Select(group => group.Last())
            .ToList();
        var notMeasured = known.Except(usages.Select(usage => usage.State)).ToList();
        if (notMeasured.Count > 0)
            throw new InvalidOperationException($"States not measured: {string.Join(", ", notMeasured)}.");

        // What each state shows: the contracts its rules read, in any theme and at any width; and the rules of the sheet of each
        // theme, in that theme. Each with the rules that show it, and whether an interaction alone does.
        var shows = new Coverage();
        var themeShows = themeSheets.Keys.ToDictionary(theme => theme, _ => new Coverage(), StringComparer.Ordinal);
        foreach (var usage in usages)
        {
            foreach (var (keys, forced) in new[] { (usage.Used, false), (usage.Forced, true) })
            {
                foreach (var key in keys)
                {
                    if (sharedByKey.TryGetValue(key, out var rule))
                    {
                        foreach (var contract in rule.Contracts.Select(name => ContractPrefix + name).Where(contractSet.Contains))
                            shows.Add(usage.State, contract, rule, forced);
                    }
                    else if (themeSheets.TryGetValue(usage.Theme, out var sheet) && sheet.TryGetValue(key, out var own))
                    {
                        themeShows[usage.Theme].Add(usage.State, key, own, forced);
                    }
                }
            }
        }

        // The contracts: the screens of the identity first, whatever they show; then, as long as a state shows something not
        // shown yet, the one that shows the most of it, the first in the catalogue among equals.
        var covered = new HashSet<string>(StringComparer.Ordinal);
        var chosen = new List<ValidationState>();
        foreach (var state in catalog.States.Where(state => state.Identity))
        {
            chosen.Add(state);
            covered.UnionWith(shows.Of(state.Id));
        }
        Greedy(catalog, shows, chosen, covered);
        var steps = Steps(catalog, chosen, shows, alsoCovers: true, seen: []);
        var uncovered = contracts.Where(contract => !covered.Contains(contract)).ToList();

        // Then, for each theme, what it draws of its own that those steps do not show in it.
        var themeSteps = new Dictionary<string, IReadOnlyList<PathStep>>(StringComparer.Ordinal);
        var themeUncovered = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (theme, own) in themeShows)
        {
            var ownCovered = chosen.SelectMany(state => own.Of(state.Id)).ToHashSet(StringComparer.Ordinal);
            var ownChosen = new List<ValidationState>(chosen);
            Greedy(catalog, own, ownChosen, ownCovered);
            themeSteps[theme] = Steps(catalog, [.. ownChosen.Except(chosen)], own, alsoCovers: false,
                seen: [.. chosen.SelectMany(state => own.Of(state.Id))]);
            themeUncovered[theme] = [.. themeSheets[theme].Keys.Where(key => !ownCovered.Contains(key))];
        }

        return new ThemePath(Fingerprint(sharedRules, baseContracts, themeRules, catalog), contracts.Count, steps, uncovered, themeSteps, themeUncovered);
    }

    private static void Greedy(StateCatalog catalog, Coverage shows, List<ValidationState> chosen, HashSet<string> covered)
    {
        while (true)
        {
            var best = catalog.States.Where(state => !chosen.Contains(state))
                .Select(state => (State: state, New: shows.Of(state.Id).Count(item => !covered.Contains(item))))
                .Where(candidate => candidate.New > 0)
                .OrderByDescending(candidate => candidate.New)
                .FirstOrDefault();
            if (best.State is null)
                return;
            chosen.Add(best.State);
            covered.UnionWith(shows.Of(best.State.Id));
        }
    }

    // The steps of the states chosen, in the order of the catalogue, the identity first, and the screens of an empty collection
    // last: they ask to start the environment again without its data. Each with what it shows first, after what was seen
    // before it; and, for the steps of the contracts, the states left out of which it shows the most.
    private static List<PathStep> Steps(
        StateCatalog catalog, IReadOnlyList<ValidationState> chosen, Coverage shows, bool alsoCovers, HashSet<string> seen)
    {
        var order = catalog.States.Select((state, index) => (state, index)).ToDictionary(entry => entry.state.Id, entry => entry.index, StringComparer.Ordinal);
        var ordered = chosen
            .OrderBy(state => state.Environment == StateEnvironment.Empty)
            .ThenBy(state => !state.Identity)
            .ThenBy(state => order[state.Id])
            .ToList();
        var hosts = ordered.ToDictionary(state => state.Id, _ => new List<string>(), StringComparer.Ordinal);
        if (alsoCovers && ordered.Count > 0)
        {
            foreach (var left in catalog.States.Where(state => !chosen.Contains(state)).Select(state => state.Id).Where(id => shows.Of(id).Count > 0))
            {
                var host = ordered.MaxBy(step => shows.Of(step.Id).Count(shows.Of(left).Contains))!;
                hosts[host.Id].Add(left);
            }
        }

        var steps = new List<PathStep>();
        foreach (var id in ordered.Select(state => state.Id))
        {
            var first = shows.Of(id).Where(item => !seen.Contains(item)).ToList();
            seen.UnionWith(shows.Of(id));
            var interactions = first.Where(item => shows.ByInteractionOnly(id, item))
                .SelectMany(item => shows.Rules(id, item)).SelectMany(rule => Interactions.Of(rule.Selector))
                .Distinct().Order(StringComparer.Ordinal).ToList();
            var files = first.SelectMany(item => shows.Rules(id, item)).Select(rule => rule.File)
                .SelectMany(Companions).Distinct().Order(StringComparer.Ordinal).ToList();
            steps.Add(new PathStep(id, first.Count, hosts[id], files, interactions));
        }
        return steps;
    }

    // A sheet of a component, and its markup, whose change changes what the step shows as much.
    private static IEnumerable<string> Companions(string file) =>
        file.EndsWith(".razor.css", StringComparison.Ordinal) ? [file, file[..^".css".Length]] : [file];

    /// <summary>What each state shows, by the rules that show it, and whether by an interaction alone.</summary>
    private sealed class Coverage
    {
        private static readonly HashSet<string> None = [];
        private static readonly HashSet<CssRule> NoRule = [];
        private readonly Dictionary<string, HashSet<string>> _items = new(StringComparer.Ordinal);
        private readonly Dictionary<(string State, string Item), HashSet<CssRule>> _rules = [];
        private readonly HashSet<(string State, string Item)> _plain = [];

        public void Add(string state, string item, CssRule rule, bool forced)
        {
            if (!_items.TryGetValue(state, out var items))
                _items[state] = items = new HashSet<string>(StringComparer.Ordinal);
            items.Add(item);
            if (!_rules.TryGetValue((state, item), out var rules))
                _rules[(state, item)] = rules = [];
            rules.Add(rule);
            if (!forced)
                _plain.Add((state, item));
        }

        public HashSet<string> Of(string state) => _items.TryGetValue(state, out var items) ? items : None;

        public HashSet<CssRule> Rules(string state, string item) => _rules.TryGetValue((state, item), out var rules) ? rules : NoRule;

        public bool ByInteractionOnly(string state, string item) => !_plain.Contains((state, item));
    }
}
