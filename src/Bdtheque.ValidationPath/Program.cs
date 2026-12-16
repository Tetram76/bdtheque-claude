using System.Net.Http.Json;
using System.Text.Json;
using Bdtheque.Frontend.Theming;
using Bdtheque.ValidationGuide;
using Bdtheque.ValidationPath;

// The computation of the path of validation of a theme (scripts/Update-ThemeValidationPath.ps1, which runs it):
//   check                                whether the path kept in the guide is current (exit code 0), or must be computed again (1);
//   install                              the browser of the measurement;
//   measure <environment> <file> [id…]   measures the states of the environment running (data or empty) into the file,
//                                        or those named alone, whose measurement then replaces the former one at selection;
//   select <file>...                     chooses the path from the measurements, writes it to the guide, and reports.
// The frontend, the guide and the account of the administration are those of the validation environment, given by
// Measure__Frontend, Measure__Guide, Measure__Login and Measure__Password.
return args switch
{
    ["check"] => Selection.IsCurrent(Repository.Root, GuideContent.Load(Repository.GuideFolder)) ? 0 : 1,
    ["install"] => Microsoft.Playwright.Program.Main(["install", "--only-shell", "chromium"]),
    ["measure", var name, var file, .. var only] when Enum.TryParse<StateEnvironment>(name, ignoreCase: true, out var environment) =>
        await MeasureAsync(environment, file, only),
    ["select", .. var files] when files.Length > 0 => await SelectAsync(files),
    _ => await UsageAsync(),
};

static async Task<int> MeasureAsync(StateEnvironment environment, string file, string[] only)
{
    var catalog = GuideContent.Load(Repository.GuideFolder).Catalog;
    var landmarks = environment == StateEnvironment.Data ? await LandmarksAsync() : new Dictionary<string, Guid>();
    var named = only.ToHashSet(StringComparer.Ordinal);
    var states = catalog.States.Where(state => state.Environment == environment && (named.Count == 0 || named.Contains(state.Id))).ToList();
    if (named.Count > 0 && states.Count != named.Count)
        throw new InvalidOperationException($"States unknown in this environment: {string.Join(", ", named.Except(states.Select(state => state.Id)))}.");

    var measurement = new Measurement(new Uri(Setting("Frontend")), Setting("Login"), Setting("Password"), Console.Out);
    var measurements = await measurement.MeasureAsync(environment, states, landmarks);
    await File.WriteAllTextAsync(file, JsonSerializer.Serialize(measurements, GuideJson.Options));
    await Console.Out.WriteLineAsync($"Measured {states.Count} states: {file}.");
    if (measurements.Unmatched.Count == 0)
        return 0;
    await Console.Error.WriteLineAsync($"Rules received that no source names alike ({measurements.Unmatched.Count}): the inventory reads them otherwise.");
    foreach (var rule in measurements.Unmatched.Take(20))
        await Console.Error.WriteLineAsync($"  {rule}");
    return 1;
}

// The landmarks of the data the validation environment loaded, which its guide serves.
static async Task<Dictionary<string, Guid>> LandmarksAsync()
{
    using var client = new HttpClient { BaseAddress = new Uri(Setting("Guide")) };
    return await client.GetFromJsonAsync<Dictionary<string, Guid>>("/landmarks")
        ?? throw new InvalidOperationException("The validation environment runs without its data: start it with them.");
}

static async Task<int> SelectAsync(string[] files)
{
    var content = GuideContent.Load(Repository.GuideFolder);
    var measurements = files.Select(file => JsonSerializer.Deserialize<Measurements>(File.ReadAllText(file), GuideJson.Options)!).ToList();
    var path = Selection.Choose(Repository.Root, content.Catalog, measurements);
    var written = Path.Combine(Repository.GuideFolder, GuideContent.PathFile);
    await File.WriteAllTextAsync(written, JsonSerializer.Serialize(path, GuideJson.Options) + "\n");

    await Console.Out.WriteLineAsync($"Path: {path.Steps.Count} steps of every theme, of {content.Catalog.States.Count} states, for {path.ContractCount} contracts: {written}.");
    foreach (var step in path.Steps)
        await Console.Out.WriteLineAsync($"  {step.State}: {step.New} contracts shown first{(step.AlsoCovers.Count > 0 ? $", covers {string.Join(", ", step.AlsoCovers)}" : "")}");
    await ReportAsync("Contracts no state shows (give them a state, or leave them out with their reason)", path.Uncovered);
    foreach (var theme in ThemeCatalog.Offered.Select(theme => theme.Key))
    {
        var own = path.StepsOf(theme);
        await Console.Out.WriteLineAsync($"Theme '{theme}': {own.Count} steps of its own.");
        foreach (var step in own)
            await Console.Out.WriteLineAsync($"  {step.State}: {step.New} rules of its sheet shown first");
        await ReportAsync($"Rules of the sheet of the theme '{theme}' no state shows in it (give them a state, or leave them out with their reason)", path.UncoveredOf(theme));
    }
    return 0;
}

static async Task ReportAsync(string title, IReadOnlyList<string> rules)
{
    if (rules.Count == 0)
        return;
    await Console.Out.WriteLineAsync($"{title}: {rules.Count}");
    foreach (var rule in rules)
        await Console.Out.WriteLineAsync($"  {rule}");
}

static string Setting(string name) =>
    Environment.GetEnvironmentVariable($"Measure__{name}") is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Measure__{name} is not set: run scripts/Update-ThemeValidationPath.ps1.");

static async Task<int> UsageAsync()
{
    await Console.Error.WriteLineAsync("Usage: check | install | measure <data|empty> <file> [state…] | select <file>...");
    return 2;
}
