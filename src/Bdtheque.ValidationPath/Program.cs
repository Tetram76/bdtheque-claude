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
if (args.Length == 0)
    return Usage();

switch (args[0])
{
    case "check":
        return Selection.IsCurrent(Repository.Root, GuideContent.Load(Repository.GuideFolder)) ? 0 : 1;

    case "install":
        return Microsoft.Playwright.Program.Main(["install", "--only-shell", "chromium"]);

    case "measure" when args.Length >= 3 && Enum.TryParse<StateEnvironment>(args[1], ignoreCase: true, out var environment):
    {
        var catalog = GuideContent.Load(Repository.GuideFolder).Catalog;
        var frontend = new Uri(Setting("Frontend"));
        IReadOnlyDictionary<string, Guid> landmarks = new Dictionary<string, Guid>();
        if (environment == StateEnvironment.Data)
        {
            using var client = new HttpClient { BaseAddress = new Uri(Setting("Guide")) };
            landmarks = await client.GetFromJsonAsync<Dictionary<string, Guid>>("/landmarks")
                ?? throw new InvalidOperationException("The validation environment runs without its data: start it with them.");
        }

        var only = args[3..].ToHashSet(StringComparer.Ordinal);
        var states = catalog.States.Where(state => state.Environment == environment && (only.Count == 0 || only.Contains(state.Id))).ToList();
        if (only.Count > 0 && states.Count != only.Count)
            throw new InvalidOperationException($"States unknown in this environment: {string.Join(", ", only.Except(states.Select(state => state.Id)))}.");
        var measurement = new Measurement(frontend, Setting("Login"), Setting("Password"), Console.Out);
        var measurements = await measurement.MeasureAsync(environment, states, landmarks);
        await File.WriteAllTextAsync(args[2], JsonSerializer.Serialize(measurements, GuideJson.Options));
        Console.WriteLine($"Measured {states.Count} states: {args[2]}.");
        if (measurements.Unmatched.Count > 0)
        {
            Console.Error.WriteLine($"Rules received that no source names alike ({measurements.Unmatched.Count}): the inventory reads them otherwise.");
            foreach (var rule in measurements.Unmatched.Take(20))
                Console.Error.WriteLine($"  {rule}");
            return 1;
        }
        return 0;
    }

    case "select" when args.Length >= 2:
    {
        var content = GuideContent.Load(Repository.GuideFolder);
        var measurements = args[1..].Select(file => JsonSerializer.Deserialize<Measurements>(File.ReadAllText(file), GuideJson.Options)!).ToList();
        var path = Selection.Choose(Repository.Root, content.Catalog, measurements);
        var file = Path.Combine(Repository.GuideFolder, GuideContent.PathFile);
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(path, GuideJson.Options) + "\n");

        Console.WriteLine($"Path: {path.Steps.Count} steps of every theme, of {content.Catalog.States.Count} states, for {path.ContractCount} contracts: {file}.");
        foreach (var step in path.Steps)
            Console.WriteLine($"  {step.State}: {step.New} contracts shown first{(step.AlsoCovers.Count > 0 ? $", covers {string.Join(", ", step.AlsoCovers)}" : "")}");
        Report("Contracts no state shows (give them a state, or leave them out with their reason)", path.Uncovered);
        foreach (var theme in ThemeCatalog.Offered)
        {
            var own = path.StepsOf(theme.Key);
            Console.WriteLine($"Theme '{theme.Key}': {own.Count} steps of its own.");
            foreach (var step in own)
                Console.WriteLine($"  {step.State}: {step.New} rules of its sheet shown first");
            Report($"Rules of the sheet of the theme '{theme.Key}' no state shows in it (give them a state, or leave them out with their reason)", path.UncoveredOf(theme.Key));
        }
        return 0;
    }

    default:
        return Usage();
}

static void Report(string title, IReadOnlyList<string> rules)
{
    if (rules.Count == 0)
        return;
    Console.WriteLine($"{title}: {rules.Count}");
    foreach (var rule in rules)
        Console.WriteLine($"  {rule}");
}

static string Setting(string name) =>
    Environment.GetEnvironmentVariable($"Measure__{name}") is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Measure__{name} is not set: run scripts/Update-ThemeValidationPath.ps1.");

static int Usage()
{
    Console.Error.WriteLine("Usage: check | install | measure <data|empty> <file> [state…] | select <file>...");
    return 2;
}
