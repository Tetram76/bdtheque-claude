using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bdtheque.ValidationGuide;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>
/// The pages of the guide, as the validation environment serves them: with or without its data, after a correction, and the
/// screens they open in the theme.
/// </summary>
public sealed partial class GuidePagesTests : IClassFixture<WebApplicationFactory<GuideContent>>, IDisposable
{
    private const string Theme = "magazine";
    private const string StartCommand = "pwsh ./scripts/Start-Validation.ps1 -Ref abc -Theme";

    private static readonly GuideContent Content = GuideContent.Load(AppContext.BaseDirectory);
    private static readonly ThemeGuide Guide = Content.GuideOf(Theme)!;

    private readonly WebApplicationFactory<GuideContent> _factory;
    private readonly string _landmarks = Path.Combine(Path.GetTempPath(), $"landmarks-{Guid.NewGuid():N}.json");

    public GuidePagesTests(WebApplicationFactory<GuideContent> factory) => _factory = factory;

    public void Dispose() => File.Delete(_landmarks);

    [Fact]
    public async Task Step_OpensTheRealScreenInTheTheme_AtBothWidths_WithTheDataLoaded()
    {
        var landmarks = WriteLandmarks();
        var client = Client();
        var step = Number(state => state.Environment == StateEnvironment.Data && state.Address.Contains('{', StringComparison.Ordinal));

        var page = await client.GetStringAsync(new Uri($"/{Theme}/{step}", UriKind.Relative));
        using var opened = await client.GetAsync(new Uri($"/{Theme}/{step}/open/wide", UriKind.Relative));

        Assert.Contains($"""<span class="window"><a class="button primary" href="/{Theme}/{step}/open/wide" data-window="wide" data-width="1440" data-height="900""", page, StringComparison.Ordinal);
        Assert.Contains($"""href="/{Theme}/{step}/open/phone" data-window="phone" data-width="414" data-height="896""", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        var location = opened.Headers.Location!.ToString();
        Assert.StartsWith("http://frontend.test/", location, StringComparison.Ordinal);
        Assert.EndsWith($"theme={Theme}", location, StringComparison.Ordinal);
        Assert.DoesNotContain("{", location, StringComparison.Ordinal);
        Assert.Contains(landmarks.Values.Select(id => id.ToString()), location.Contains);
    }

    [Fact]
    public async Task Step_GivesTheCommandThatLoadsTheData_WhenTheEnvironmentRunsWithoutThem()
    {
        var client = Client();
        var step = Number(state => state.Environment == StateEnvironment.Data);

        var page = await client.GetStringAsync(new Uri($"/{Theme}/{step}", UriKind.Relative));
        using var opened = await client.GetAsync(new Uri($"/{Theme}/{step}/open/phone", UriKind.Relative));

        Assert.Contains("Cette étape demande les données de validation", page, StringComparison.Ordinal);
        Assert.Contains(CommandToCopy(StartCommand), page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-window", page, StringComparison.Ordinal);
        Assert.Equal($"/{Theme}/{step}", opened.Headers.Location?.ToString());
    }

    [Fact]
    public async Task StepOfAnEmptyCollection_GivesTheCommandThatStartsWithoutTheData_WhenTheyAreLoaded()
    {
        WriteLandmarks();
        var step = Number(state => state.Environment == StateEnvironment.Empty);

        var page = await Client().GetStringAsync(new Uri($"/{Theme}/{step}", UriKind.Relative));

        Assert.Contains(CommandToCopy($"{StartCommand} -Empty"), page, StringComparison.Ordinal);
        Assert.Contains($"""href="/{Theme}/recap" data-seen>Récapitulatif""", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Step_AsksToReloadTheData_WhenTheyMissALandmarkOfItsScreen()
    {
        var step = Guide.Steps.First(step => step.State.Environment == StateEnvironment.Data && LandmarksOf(step.State.Address).Any());
        WriteLandmarks(except: LandmarksOf(step.State.Address).First());

        var page = await Client().GetStringAsync(new Uri($"/{Theme}/{step.Number}", UriKind.Relative));

        Assert.Contains("chargées par une version qui ne connaît pas", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Theme_LeadsStraightToItsFirstStep()
    {
        using var response = await Client().GetAsync(new Uri($"/{Theme}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/{Theme}/1", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Home_LeadsToTheFirstStepOfEachTheme_AndGivesTheAccountOfTheAdministration()
    {
        var page = await Client().GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains($"""<a href="/{Theme}/1">""", page, StringComparison.Ordinal);
        Assert.Contains("identifiant <code>admin</code>, mot de passe <code>validation</code>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Steps_AreAllToReview_WhenTheSheetOfTheThemeChanged()
    {
        var client = Client(changed: $"src/Bdtheque.Frontend/wwwroot/{Guide.Theme.Stylesheet}");

        foreach (var step in Guide.Steps)
            Assert.Single(ReviewPattern().Matches(await client.GetStringAsync(new Uri($"/{Theme}/{step.Number}", UriKind.Relative))));
    }

    [Fact]
    public async Task Steps_AreToReview_OnlyWhenTheirFilesChanged()
    {
        var changed = Guide.Steps.First(step => step.Files.Count > 0).Files[0];
        var client = Client(changed: changed);

        foreach (var step in Guide.Steps)
        {
            var page = await client.GetStringAsync(new Uri($"/{Theme}/{step.Number}", UriKind.Relative));
            Assert.Equal(step.Files.Contains(changed) ? 1 : 0, ReviewPattern().Count(page));
        }
    }
    [Fact]
    public async Task ScriptData_GiveTheVersionBefore_AndTheStepsToReview_SoThatOnlyTheirOpeningsOnItStaySeen()
    {
        var step = Guide.Steps.First(step => step.Files.Count > 0);

        var page = await Client(changed: step.Files[0], baseCommit: "abc1234").GetStringAsync(new Uri($"/{Theme}/recap", UriKind.Relative));

        using var data = JsonDocument.Parse(GuideDataPattern().Match(page).Groups["data"].Value);
        Assert.Equal("abc1234", data.RootElement.GetProperty("baseCommit").GetString());
        var toReview = data.RootElement.GetProperty("steps").EnumerateArray()
            .Where(item => item.GetProperty("review").GetBoolean()).Select(item => item.GetProperty("state").GetString());
        Assert.Equal(Guide.Steps.Where(other => other.Files.Contains(step.Files[0])).Select(other => other.State.Id), toReview);
    }

    [Fact]
    public async Task ScriptData_GiveNoVersionBefore_ForAFirstStart()
    {
        var page = await Client().GetStringAsync(new Uri($"/{Theme}/recap", UriKind.Relative));

        using var data = JsonDocument.Parse(GuideDataPattern().Match(page).Groups["data"].Value);
        Assert.Equal(JsonValueKind.Null, data.RootElement.GetProperty("baseCommit").ValueKind);
    }

    [Fact]
    public async Task Recap_GivesItsTextToCopy()
    {
        var page = await Client().GetStringAsync(new Uri($"/{Theme}/recap", UriKind.Relative));

        Assert.Contains("""<textarea id="recap" rows="14" readonly></textarea>""", page, StringComparison.Ordinal);
        Assert.Contains("""data-copy="recap">Copier""", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Step_GivesTheProgressOfTheWholePath_EachStepALinkToIt_ItselfMarkedCurrent()
    {
        var step = Guide.Steps[1];

        var page = await Client().GetStringAsync(new Uri($"/{Theme}/{step.Number}", UriKind.Relative));

        Assert.Contains("""<nav class="progress" aria-label="Avancement du parcours">""", page, StringComparison.Ordinal);
        foreach (var other in Guide.Steps.Where(other => other != step))
            Assert.Contains($"""<li data-state="{other.State.Id}"><a href="/{Theme}/{other.Number}" title="Étape {other.Number} — {System.Text.Encodings.Web.HtmlEncoder.Default.Encode(other.State.Screen)}">{other.Number}</a></li>""", page, StringComparison.Ordinal);
        Assert.Contains($"""<a href="/{Theme}/{step.Number}" title="Étape {step.Number} — """, page, StringComparison.Ordinal);
        Assert.Contains("""aria-current="step">""", page, StringComparison.Ordinal);
        Assert.Contains($"""<a href="/{Theme}/recap">Récapitulatif</a>""", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Recap_GivesTheProgressOfTheWholePath()
    {
        var page = await Client().GetStringAsync(new Uri($"/{Theme}/recap", UriKind.Relative));

        Assert.Contains("""<nav class="progress" aria-label="Avancement du parcours">""", page, StringComparison.Ordinal);
        Assert.Contains($"""<li data-state="{Guide.Steps[^1].State.Id}"><a href="/{Theme}/{Guide.Steps[^1].Number}" """, page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Step_HasAButtonThatErasesItsRemark_ToWriteItAgain()
    {
        var page = await Client().GetStringAsync(new Uri($"/{Theme}/1", UriKind.Relative));

        Assert.Contains("""<button type="button" class="button" data-erase-remark hidden>Effacer la remarque</button>""", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/unknown")]
    [InlineData("/unknown/recap")]
    [InlineData("/magazine/0")]
    [InlineData("/magazine/999")]
    [InlineData("/magazine/1/open/tablet")]
    public async Task Get_AnswersNotFound_ForWhatNoGuideHas(string path)
    {
        using var response = await Client().GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<h1>Introuvable</h1>", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Landmarks_AreThoseOfTheDataLoaded()
    {
        var landmarks = WriteLandmarks();

        var served = await Client().GetStringAsync(new Uri("/landmarks", UriKind.Relative));

        Assert.Equal(landmarks, JsonSerializer.Deserialize<Dictionary<string, Guid>>(served));
    }

    [Fact]
    public void InteractionInstruction_RefusesAnInteractionWithoutOne() =>
        Assert.Throws<InvalidDataException>(() => GuidePages.InteractionInstruction("drag"));

    private HttpClient Client(string? changed = null, string? baseCommit = null) =>
        _factory.WithWebHostBuilder(builder => builder
            .UseSetting("Guide:LandmarksFile", _landmarks)
            .UseSetting("Guide:FrontendAddress", "http://frontend.test")
            .UseSetting("Guide:StartCommand", StartCommand)
            .UseSetting("Guide:AdminLogin", "admin")
            .UseSetting("Guide:AdminPassword", "validation")
            .UseSetting("Guide:ChangedFiles", changed ?? "")
            .UseSetting("Guide:BaseCommit", baseCommit ?? ""))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // The landmarks every state names, as the load of the validation data writes them.
    private Dictionary<string, Guid> WriteLandmarks(string? except = null)
    {
        var landmarks = Content.Catalog.States.SelectMany(state => LandmarksOf(state.Address)).Distinct()
            .Where(name => name != except).ToDictionary(name => name, _ => Guid.NewGuid());
        File.WriteAllText(_landmarks, JsonSerializer.Serialize(landmarks));
        return landmarks;
    }

    private static IEnumerable<string> LandmarksOf(string address) =>
        LandmarkPattern().Matches(address).Select(match => match.Groups["name"].Value);

    // A command of the guide, with its button that copies it.
    private static string CommandToCopy(string command) =>
        $"""<div class="command"><pre id="command-1">{command}</pre><button type="button" class="button" data-copy="command-1">Copier</button>""";

    private static int Number(Func<ValidationState, bool> condition) => Guide.Steps.First(step => condition(step.State)).Number;

    [GeneratedRegex(@"\{(?<name>[\w.]+)\}")]
    private static partial Regex LandmarkPattern();

    [GeneratedRegex("""<script type="application/json" id="guide-data">(?<data>.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex GuideDataPattern();

    [GeneratedRegex("""<strong class="review">""")]
    private static partial Regex ReviewPattern();
}
