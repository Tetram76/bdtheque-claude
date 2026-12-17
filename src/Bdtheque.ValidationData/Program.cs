using System.Text.Json;
using Bdtheque.ValidationData;

// Loads the validation data into the `api` of the validation environment, which runs this program once, on
// an empty database (choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md). Same
// configuration as `frontend`, the client of the API it stands for.
var paleCoverInTheSpotlight = ValidationDataLoader.PaleCoverInTheSpotlight(args);
var baseUrl = Required("Api__BaseUrl");
var internalApiKey = Required("InternalApiKey__Key");

using var client = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromMinutes(5) };
client.DefaultRequestHeaders.Add(ValidationDataLoader.InternalApiKeyHeader, internalApiKey);

var landmarks = await new ValidationDataLoader(client, TimeProvider.System).LoadAsync(paleCoverInTheSpotlight, CancellationToken.None);
Console.WriteLine("Validation data loaded.");

// The records that the guide of validation of a theme opens, for it to read in the volume both share: their identifiers are
// drawn by the API at each load (docker/validation/compose.yaml).
if (Environment.GetEnvironmentVariable("Landmarks__File") is { Length: > 0 } landmarksFile)
{
    await File.WriteAllTextAsync(landmarksFile, JsonSerializer.Serialize(landmarks));
    Console.WriteLine($"Landmarks of the guide written to {landmarksFile}.");
}

static string Required(string variable) =>
    Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"The environment variable {variable} is required.");
