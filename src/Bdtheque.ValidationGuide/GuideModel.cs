using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bdtheque.ValidationGuide;

/// <summary>
/// A state of a screen of the application that a step of the path can open: a real screen, in a state its screens
/// produce, with the validation data (gestion-projet/revue-tickets/validation-fonctionnelle.md, thème ajouté).
/// </summary>
/// <param name="Id">Its key, under which the path and the extensions of the themes name it.</param>
/// <param name="Screen">The screen, as the guide names it to the user.</param>
/// <param name="Discovers">What the step lets the user discover, as the guide says it.</param>
/// <param name="Address">
/// The address of the screen in that state, relative to the frontend, whose <c>{key}</c> are the landmarks of the validation
/// data (<c>ValidationDataLoader</c>).
/// </param>
/// <param name="Identity">A screen of the identity of a theme, which the path opens first whatever it covers.</param>
/// <param name="Environment">The environment the state exists in: with the validation data, or with an empty collection.</param>
/// <param name="Anonymous">A page of the administration opened without being signed in to it (its sign-in page).</param>
/// <param name="Administrator">A page of the consultation opened signed in to the administration, which shows it more.</param>
/// <param name="Actions">The simple actions that bring the state about, only when it needs some: a hover, an opening.</param>
public sealed record ValidationState(
    string Id,
    string Screen,
    string Discovers,
    string Address,
    bool Identity = false,
    StateEnvironment Environment = StateEnvironment.Data,
    bool Anonymous = false,
    bool Administrator = false,
    IReadOnlyList<StateAction>? Actions = null)
{
    /// <summary>Whether the state is a page of the administration, opened once signed in.</summary>
    public bool Administration => !Anonymous && (Address == "/admin" || Address.StartsWith("/admin/", StringComparison.Ordinal)
        || Address.StartsWith("/admin?", StringComparison.Ordinal));

    /// <summary>Whether the state is opened signed in to the administration.</summary>
    public bool SignedIn => Administrator || Administration;

    /// <summary>The actions, none when the state needs none.</summary>
    public IReadOnlyList<StateAction> ActionsOrNone => Actions ?? [];
}

/// <summary>The environment a state exists in.</summary>
public enum StateEnvironment
{
    /// <summary>Started with the validation data.</summary>
    Data,

    /// <summary>Started without them (<c>-Empty</c>): the screens of an empty collection.</summary>
    Empty,
}

/// <summary>
/// A simple action that brings a state about: what the user does, and the element the computation of the path does it on.
/// </summary>
/// <param name="Kind">Hover or click.</param>
/// <param name="Target">The element, by a CSS selector of the page.</param>
/// <param name="Instruction">What the guide tells the user to do.</param>
/// <param name="Await">The element whose appearance says the action is done, when its result comes from the server.</param>
public sealed record StateAction(ActionKind Kind, string Target, string Instruction, string? Await = null);

/// <summary>The kind of a simple action.</summary>
public enum ActionKind
{
    Hover,
    Click,
}

/// <summary>A route of a page that no state opens, and why (e.g. a page that only redirects).</summary>
public sealed record ExcludedRoute(string Route, string Reason);

/// <summary>A stylesheet of a component that no state shows, and why (e.g. what only a lost connection shows).</summary>
/// <param name="File">Its source file, from the root of the repository.</param>
public sealed record ExcludedSheet(string File, string Reason);

/// <summary>
/// Rules of a stylesheet that no state shows, and why: what no simple state of the screens produces (e.g. a file being sent,
/// a container narrower than any width of the validation).
/// </summary>
/// <param name="File">Their source file, from the root of the repository.</param>
/// <param name="Rules">
/// Each rule by its selector, as the inventory of the stylesheets writes it; preceded by its at-rule context when it has one
/// (<c>@media (…) :: selector</c>).
/// </param>
public sealed record ExcludedRules(string File, IReadOnlyList<string> Rules, string Reason)
{
    /// <summary>The keys of the rules, as the inventory of the stylesheets names them.</summary>
    public IEnumerable<string> Keys => Rules.Select(rule => rule.Contains(" :: ", StringComparison.Ordinal) ? $"{File} :: {rule}" : $"{File} ::  :: {rule}");
}

/// <summary>
/// Contracts of the base theme that no state shows, and why: what only a case no simple state produces reads (e.g. a save in
/// conflict, a lost connection).
/// </summary>
/// <param name="Contracts">Their names (<c>--color-redo</c>).</param>
public sealed record ExcludedContracts(IReadOnlyList<string> Contracts, string Reason);

/// <summary>
/// The states the path is chosen from, and the routes, sheets, rules and contracts left out of it (<c>Path/states.json</c>).
/// </summary>
public sealed record StateCatalog(
    IReadOnlyList<ValidationState> States, IReadOnlyList<ExcludedRoute> ExcludedRoutes, IReadOnlyList<ExcludedSheet>? ExcludedSheets = null,
    IReadOnlyList<ExcludedRules>? ExcludedRules = null, IReadOnlyList<ExcludedContracts>? ExcludedContracts = null)
{
    public IReadOnlyList<ExcludedSheet> ExcludedSheetsOrNone => ExcludedSheets ?? [];

    public IReadOnlyList<ExcludedRules> ExcludedRulesOrNone => ExcludedRules ?? [];

    public IReadOnlyList<ExcludedContracts> ExcludedContractsOrNone => ExcludedContracts ?? [];
}

/// <summary>
/// The path of validation of a theme, computed from the screens (<c>Path/theme-path.json</c>, scripts/Update-ThemeValidationPath.ps1):
/// what a theme changes, never every rule of every screen. Steps shared by every theme show each contract of the base theme
/// that the screens read; the steps of a theme add what its own sheet draws and those do not show.
/// </summary>
/// <param name="Fingerprint">
/// The fingerprint of what the path was computed from (the rules of the stylesheets, the contracts they read, the states), which
/// the tests compare to that of the sources: a path that no longer matches them is computed again.
/// </param>
/// <param name="ContractCount">The contracts to show.</param>
/// <param name="Steps">The steps of every theme, in their order.</param>
/// <param name="Uncovered">The contracts that no state shows, to give a state to or to leave out with their reason.</param>
/// <param name="ThemeSteps">For each theme, its own steps, after those of every theme.</param>
/// <param name="ThemeUncovered">For each theme, the rules of its sheet that no state shows in it.</param>
public sealed record ThemePath(
    string Fingerprint, int ContractCount, IReadOnlyList<PathStep> Steps, IReadOnlyList<string> Uncovered,
    IReadOnlyDictionary<string, IReadOnlyList<PathStep>>? ThemeSteps = null, IReadOnlyDictionary<string, IReadOnlyList<string>>? ThemeUncovered = null)
{
    /// <summary>The own steps of a theme, none for a theme added since the path was computed.</summary>
    public IReadOnlyList<PathStep> StepsOf(string theme) => ThemeSteps?.GetValueOrDefault(theme) ?? [];

    /// <summary>The rules of the sheet of a theme that no state shows in it.</summary>
    public IReadOnlyList<string> UncoveredOf(string theme) => ThemeUncovered?.GetValueOrDefault(theme) ?? [];
}

/// <summary>A step of the path.</summary>
/// <param name="State">The state it opens.</param>
/// <param name="New">What this step shows first: contracts of the base theme, or rules of the sheet of its theme.</param>
/// <param name="AlsoCovers">The states left out of the path because the steps show all they show, this one most of it.</param>
/// <param name="Files">The source files of the rules that show first what it shows: a change to one of them designates it for review.</param>
/// <param name="Interactions">
/// The interactions some of what it shows first waits for (<c>hover</c>: the pointer over an element; <c>keyboard</c>: the
/// focus of the keyboard), which the guide asks the user to bring about.
/// </param>
public sealed record PathStep(
    string State, int New, IReadOnlyList<string> AlsoCovers, IReadOnlyList<string> Files, IReadOnlyList<string>? Interactions = null)
{
    public IReadOnlyList<string> InteractionsOrNone => Interactions ?? [];
}

/// <summary>
/// What a theme adds to its guide (<c>Themes/&lt;key&gt;.json</c>), all of it optional: its name, notes on steps of the path
/// for what it has of its own there (an animation, a touch of its script), and steps of its own for what the path does not show.
/// </summary>
public sealed record ThemeExtension(string? Name, IReadOnlyList<ThemeNote>? Notes, IReadOnlyList<ValidationState>? Steps);

/// <summary>A note of a theme on a step of the path, which the guide shows with it.</summary>
/// <param name="Step">The state of the step.</param>
/// <param name="Text">What the user observes there in this theme, and how to bring it about if it takes an action.</param>
public sealed record ThemeNote(string Step, string Text);

/// <summary>The options of the JSON files of the guide.</summary>
public static class GuideJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        // French text, readable in the files and in their diffs.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
