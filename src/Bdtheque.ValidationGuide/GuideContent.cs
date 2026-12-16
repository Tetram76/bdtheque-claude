using System.Text.Json;
using System.Text.RegularExpressions;
using Bdtheque.Frontend.Theming;

namespace Bdtheque.ValidationGuide;

/// <summary>A step of the guide of a theme: a step of the path, or one the theme adds.</summary>
/// <param name="Number">Its number, from 1.</param>
/// <param name="State">The state it opens.</param>
/// <param name="AlsoCovers">The screens it covers besides its own, which the user does not have to open.</param>
/// <param name="Notes">The notes of the theme on it.</param>
/// <param name="Files">The source files whose change designates it for review.</param>
/// <param name="Interactions">The interactions it asks the user to bring about (<see cref="PathStep.Interactions"/>).</param>
public sealed record GuideStep(
    int Number, ValidationState State, IReadOnlyList<string> AlsoCovers, IReadOnlyList<string> Notes, IReadOnlyList<string> Files,
    IReadOnlyList<string> Interactions);

/// <summary>The guide of a theme: its name, and its steps in their order.</summary>
public sealed record ThemeGuide(Theme Theme, string Name, IReadOnlyList<GuideStep> Steps);

/// <summary>
/// The content of the guide, read once at start: the states, the path computed from them, and what each offered theme adds
/// to it. Every offered theme has its guide (<see cref="ThemeCatalog.Offered"/>), with or without an extension of its own.
/// </summary>
public sealed partial class GuideContent
{
    public const string StatesFile = "Path/states.json";
    public const string PathFile = "Path/theme-path.json";
    public const string ThemesFolder = "Themes";

    private readonly Dictionary<string, ThemeGuide> _guides;

    private GuideContent(StateCatalog catalog, ThemePath path, IReadOnlyDictionary<string, ThemeExtension> extensions)
    {
        Catalog = catalog;
        Path = path;
        var states = catalog.States.ToDictionary(state => state.Id, StringComparer.Ordinal);
        _guides = ThemeCatalog.Offered.ToDictionary(
            theme => theme.Key, theme => GuideOf(theme, path, states, extensions.GetValueOrDefault(theme.Key)), StringComparer.Ordinal);
    }

    public StateCatalog Catalog { get; }

    public ThemePath Path { get; }

    /// <summary>The guides, in the order of the catalogue of the themes.</summary>
    public IEnumerable<ThemeGuide> Guides => ThemeCatalog.Offered.Select(theme => _guides[theme.Key]);

    public ThemeGuide? GuideOf(string themeKey) => _guides.GetValueOrDefault(themeKey);

    public ValidationState? State(string id) => Catalog.States.SingleOrDefault(state => state.Id == id);

    /// <summary>Reads the content from the folder of the application.</summary>
    /// <exception cref="InvalidDataException">A file that does not hold what the guide expects, named with what is wrong.</exception>
    public static GuideContent Load(string folder)
    {
        var catalog = Read<StateCatalog>(System.IO.Path.Combine(folder, StatesFile));
        var path = Read<ThemePath>(System.IO.Path.Combine(folder, PathFile));
        var themes = System.IO.Path.Combine(folder, ThemesFolder);
        var extensions = Directory.Exists(themes)
            ? Directory.EnumerateFiles(themes, "*.json").ToDictionary(
                file => System.IO.Path.GetFileNameWithoutExtension(file), Read<ThemeExtension>, StringComparer.Ordinal)
            : [];
        return new GuideContent(catalog, path, extensions);
    }

    /// <summary>
    /// The address of a state in the frontend, its landmarks replaced by the identifiers of the records of the validation data;
    /// null with the landmarks it misses when the data were not loaded with them.
    /// </summary>
    public static (string? Address, IReadOnlyList<string> Missing) Resolve(ValidationState state, IReadOnlyDictionary<string, Guid> landmarks)
    {
        var missing = new List<string>();
        var address = LandmarkPattern().Replace(state.Address, match =>
        {
            if (landmarks.TryGetValue(match.Groups["key"].Value, out var id))
                return id.ToString();
            missing.Add(match.Groups["key"].Value);
            return match.Value;
        });
        return missing.Count == 0 ? (address, missing) : (null, missing);
    }

    /// <summary>The landmarks a state needs.</summary>
    public static IEnumerable<string> LandmarksOf(ValidationState state) =>
        LandmarkPattern().Matches(state.Address).Select(match => match.Groups["key"].Value);

    /// <summary>The address of a state in a theme, chosen by the address of the page in the validation environment.</summary>
    public static string InTheme(string address, string themeKey) =>
        $"{address}{(address.Contains('?', StringComparison.Ordinal) ? '&' : '?')}theme={Uri.EscapeDataString(themeKey)}";

    private static ThemeGuide GuideOf(
        Theme theme, ThemePath path, IReadOnlyDictionary<string, ValidationState> states, ThemeExtension? extension)
    {
        var notes = (extension?.Notes ?? []).ToLookup(note => note.Step, note => note.Text, StringComparer.Ordinal);
        // The steps of every theme, then those the theme adds by its own sheet and by its extension; the screens of an empty
        // collection last, which ask to start the environment again without its data.
        var computed = path.Steps.Concat(path.StepsOf(theme.Key)).Select(step => (
            State: states.GetValueOrDefault(step.State)
                ?? throw new InvalidDataException($"The step '{step.State}' of {PathFile} is no state of {StatesFile}."),
            Step: step)).ToList();
        var ordered = computed.Where(entry => entry.State.Environment != StateEnvironment.Empty)
            .Concat((extension?.Steps ?? []).Select(own => (State: own, Step: new PathStep(own.Id, 0, [], []))))
            .Concat(computed.Where(entry => entry.State.Environment == StateEnvironment.Empty));
        var steps = new List<GuideStep>();
        foreach (var (state, step) in ordered)
        {
            var alsoCovers = step.AlsoCovers.Select(id => states.TryGetValue(id, out var covered) ? covered.Screen : id).Distinct().ToList();
            steps.Add(new GuideStep(steps.Count + 1, state, alsoCovers, [.. notes[state.Id]], step.Files, step.InteractionsOrNone));
        }

        var unknown = notes.Select(group => group.Key).Where(key => steps.All(step => step.State.Id != key)).ToList();
        if (unknown.Count > 0)
            throw new InvalidDataException($"The notes of the theme '{theme.Key}' name steps of no guide: {string.Join(", ", unknown)}.");
        return new ThemeGuide(theme, extension?.Name ?? theme.Key, steps);
    }

    private static T Read<T>(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file), GuideJson.Options)
                ?? throw new InvalidDataException($"{file} is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{file} is not what the guide reads: {exception.Message}", exception);
        }
    }

    [GeneratedRegex(@"\{(?<key>[A-Za-z]+\.[A-Za-z]+)\}")]
    private static partial Regex LandmarkPattern();
}
