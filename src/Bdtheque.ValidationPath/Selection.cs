using Bdtheque.ValidationGuide;

namespace Bdtheque.ValidationPath;

/// <summary>The path chosen, and what of the sheets of the themes it leaves to their guides.</summary>
/// <param name="ThemeRulesLeft">
/// For each theme, the rules of its own sheet that no step shows in it: what its extension gives a note or a step to, when
/// they draw something the shared rules do not (choix-implementation/socle/themes.md).
/// </param>
public sealed record Selected(ThemePath Path, IReadOnlyDictionary<string, IReadOnlyList<string>> ThemeRulesLeft);

/// <summary>
/// Chooses the path of validation of a theme: the smallest set of states that, together, show every rule of the shared
/// sheets that a state shows, the screens of the identity of a theme first (gestion-projet/revue-tickets/validation-fonctionnelle.md).
/// </summary>
public static class Selection
{
    /// <summary>The rules the path is to cover: those of the shared sheets, but those the validation leaves out.</summary>
    public static IReadOnlyList<CssRule> RulesToCover(IReadOnlyList<CssRule> shared, StateCatalog catalog)
    {
        var excluded = catalog.ExcludedSheetsOrNone.Select(sheet => sheet.File).ToHashSet(StringComparer.Ordinal);
        return [.. shared.Where(rule => !excluded.Contains(rule.File) && !OutOfValidation(rule))];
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

    /// <summary>The fingerprint of what a path is computed from: the rules to cover and the states.</summary>
    public static string Fingerprint(IReadOnlyList<CssRule> toCover, StateCatalog catalog) =>
        CssInventory.Fingerprint(toCover.Select(rule => rule.Key), catalog.States.Select(state =>
            $"{state.Id}|{state.Address}|{state.Environment}|{state.Anonymous}|" +
            string.Join(";", state.ActionsOrNone.Select(action => $"{action.Kind}:{action.Target}:{action.Await}"))));

    public static Selected Choose(
        StateCatalog catalog, IReadOnlyList<CssRule> shared, IReadOnlyDictionary<string, IReadOnlyList<CssRule>> themeRules,
        IReadOnlyList<Measurements> measurements)
    {
        var toCover = RulesToCover(shared, catalog);
        var files = toCover.ToDictionary(rule => rule.Key, rule => rule.File, StringComparer.Ordinal);
        var usages = measurements.SelectMany(measurement => measurement.Usages).ToList();
        var measured = usages.Select(usage => usage.State).ToHashSet(StringComparer.Ordinal);
        var notMeasured = catalog.States.Where(state => !measured.Contains(state.Id)).Select(state => state.Id).ToList();
        if (notMeasured.Count > 0)
            throw new InvalidOperationException($"States not measured: {string.Join(", ", notMeasured)}.");

        // What each state shows, in any theme and at any width, of the rules to cover; and which by an interaction alone.
        var shows = catalog.States.ToDictionary(state => state.Id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var byInteraction = catalog.States.ToDictionary(state => state.Id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var usage in usages)
        {
            shows[usage.State].UnionWith(usage.Used.Concat(usage.Forced).Where(files.ContainsKey));
            byInteraction[usage.State].UnionWith(usage.Forced.Where(files.ContainsKey));
        }
        foreach (var usage in usages)
            byInteraction[usage.State].ExceptWith(usage.Used);

        // The screens of the identity first, whatever they cover; then, as long as a state shows something not shown yet,
        // the one that shows the most of it, the first in the catalogue among equals.
        var covered = new HashSet<string>(StringComparer.Ordinal);
        var chosen = new List<ValidationState>();
        foreach (var state in catalog.States.Where(state => state.Identity))
        {
            chosen.Add(state);
            covered.UnionWith(shows[state.Id]);
        }
        while (true)
        {
            var best = catalog.States.Where(state => !chosen.Contains(state))
                .Select(state => (State: state, New: shows[state.Id].Count(rule => !covered.Contains(rule))))
                .Where(candidate => candidate.New > 0)
                .OrderByDescending(candidate => candidate.New)
                .FirstOrDefault();
            if (best.State is null)
                break;
            chosen.Add(best.State);
            covered.UnionWith(shows[best.State.Id]);
        }

        // In the order of the catalogue, the identity first, and the screens of an empty collection last: they ask to start
        // the environment again without its data.
        var order = catalog.States.Select((state, index) => (state, index)).ToDictionary(entry => entry.state.Id, entry => entry.index, StringComparer.Ordinal);
        var ordered = chosen
            .OrderBy(state => state.Environment == StateEnvironment.Empty)
            .ThenBy(state => !state.Identity)
            .ThenBy(state => order[state.Id])
            .ToList();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var firstShown = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var state in ordered)
        {
            firstShown[state.Id] = [.. shows[state.Id].Where(rule => !seen.Contains(rule)).Order(StringComparer.Ordinal)];
            seen.UnionWith(shows[state.Id]);
        }

        // Each state left out, with the step that shows the most of what it shows.
        var alsoCovers = ordered.ToDictionary(state => state.Id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var state in catalog.States.Where(state => !chosen.Contains(state) && shows[state.Id].Count > 0))
        {
            var host = ordered.MaxBy(step => shows[step.Id].Count(shows[state.Id].Contains))!;
            alsoCovers[host.Id].Add(state.Id);
        }

        var steps = ordered.Select(state => new PathStep(
            state.Id,
            firstShown[state.Id].Count,
            alsoCovers[state.Id],
            [.. firstShown[state.Id].Select(rule => files[rule]).SelectMany(Companions).Distinct().Order(StringComparer.Ordinal)],
            [.. firstShown[state.Id].Where(byInteraction[state.Id].Contains)
                .SelectMany(rule => Interactions.Of(toCover.First(candidate => candidate.Key == rule).Selector))
                .Distinct().Order(StringComparer.Ordinal)]))
            .ToList();
        var uncovered = toCover.Select(rule => rule.Key).Where(rule => !covered.Contains(rule)).ToList();
        var path = new ThemePath(Fingerprint(toCover, catalog), toCover.Count, steps, uncovered);

        var chosenIds = ordered.Select(state => state.Id).ToHashSet(StringComparer.Ordinal);
        var left = themeRules.ToDictionary(
            theme => theme.Key,
            theme =>
            {
                var shown = usages.Where(usage => usage.Theme == theme.Key && chosenIds.Contains(usage.State))
                    .SelectMany(usage => usage.Used.Concat(usage.Forced)).ToHashSet(StringComparer.Ordinal);
                return (IReadOnlyList<string>)[.. theme.Value.Where(rule => !OutOfValidation(rule) && !shown.Contains(rule.Key)).Select(rule => rule.Key)];
            },
            StringComparer.Ordinal);
        return new Selected(path, left);
    }

    // A sheet of a component, and its markup, whose change changes what the step shows as much.
    private static IEnumerable<string> Companions(string file) =>
        file.EndsWith(".razor.css", StringComparison.Ordinal) ? [file, file[..^".css".Length]] : [file];
}
