using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Pages;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Tests.Search;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The replay of a saved search in the consultation (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md): its name and its
/// description, never its criteria; the values of its variable conditions, asked before any launch; its results; « Utiliser comme
/// modèle »; rendered from its address.
/// </summary>
public sealed class SavedSearchReplayTests : BunitContext, IDisposable
{
    private static readonly Guid Saved = Guid.Parse("01a247da-1ce4-79f5-ac77-6854bb3dd1e0");

    private static readonly SearchCondition Criteria = new SearchGroup(SearchOperator.And,
    [
        new SearchCriterion("title", Contains, ["Gaule"]),
        new SearchCriterion("volumeNumber", Between, []),
    ]);

    private static readonly Dictionary<string, IReadOnlyList<string>> Values = new() { ["/conditions/1"] = ["1", "3"] };

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly FakeAudienceApi _audience = new();
    private readonly FakeAdminApi _api;
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: false);

    public SavedSearchReplayTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api = new FakeAdminApi(_audience);
        _api.AddServices(Services, _request);
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        _api.Answers["/catalog/settings"] = new ApplicationSettings(AlbumLabelFormat.TitleSeriesVolume, DisplayCulture.FrenchFrance);
        Search(["/conditions/1"]);
        _api.Write = (_, path, _) => path.StartsWith($"/catalog/saved-searches/{Saved}/results", StringComparison.Ordinal)
            ? FakeAdminApi.Json(new Page<AlbumCatalogListItem>([], 1, AdvancedSearchAddress.PageSize, 0))
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void TheSearch_IsPresentedByItsNameAndDescription_NeverByItsCriteria()
    {
        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.Equal("Albums de Gaule par tome", Text(page.Find("h1")));
        Assert.Equal("Les albums de Gaule, entre deux tomes.", Text(page.Find(".saved-search-replay-description")));
        Assert.Equal(["Recherche avancée", "Albums de Gaule par tome"], page.FindAll(".breadcrumb li").Select(Text));
        Assert.Equal(AppPaths.AdvancedSearch, page.Find(".breadcrumb a").GetAttribute("href"));
        Assert.DoesNotContain("Gaule", page.Find("form.criteria").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".criteria-field"));
    }

    // After its description, what the search retains (fonctionnel/recherche-avancee/explication-en-clair.md): a variable condition
    // asked until the search is launched with its values, then with them.
    [Theory]
    [InlineData(false, "et Tome est compris entre valeurs demandées au rejeu.")]
    [InlineData(true, "et Tome est compris entre 1 et 3.")]
    public void TheSearch_IsSaidInPlainWords_ItsVariableConditionsAskedUntilItIsLaunched(bool launched, string last)
    {
        var page = Open(new SavedSearchReplayAddress(Saved, launched ? Values : null));

        var explanation = page.Find(".advanced-search-explanation");
        Assert.Equal("En clair", Text(explanation.QuerySelector("h2")!));
        Assert.Equal(["Titre contient « Gaule » ;", last], explanation.QuerySelectorAll(".criteria-clear-lines > li").Select(Text));
        Assert.Equal(!launched, explanation.QuerySelector(".criteria-clear-asked") is not null);
    }

    [Fact]
    public void WithoutVariableConditions_TheSearchIsSaidInPlainWords()
    {
        Search([]);

        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.Equal(
            ["Titre contient « Gaule » ;", "et Tome est compris entre … et …."],
            page.Find(".advanced-search-explanation").QuerySelectorAll(".criteria-clear-lines > li").Select(Text));
    }

    [Fact]
    public void WithVariableConditions_TheirValuesAreAsked_EachItsSentenceAndItsFieldsEmpty_BeforeAnyLaunch()
    {
        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.Equal("Valeurs de la recherche", Text(page.Find(".advanced-search-criteria h2")));
        var line = Assert.Single(page.FindAll(".criteria-replay-line"));
        Assert.Equal("Tome est compris entre", Text(line.QuerySelector(".criteria-replay-sentence")!));
        var fields = line.QuerySelectorAll("input[type=number]");
        Assert.Equal(2, fields.Length);
        Assert.All(fields, field => Assert.True(field.GetAttribute("aria-required") == "true" && string.IsNullOrEmpty(field.GetAttribute("value"))));
        Assert.Empty(page.FindAll(".advanced-search-results"));
        Assert.Empty(_api.Written);
    }

    [Fact]
    public void TheValuesGiven_LaunchTheReplay_TheirFieldsKeepingThem_ItsPageAndTheTimeZoneInTheQuery()
    {
        var page = Open(new SavedSearchReplayAddress(Saved, Values, 2));

        var (method, path, body) = Assert.Single(_api.Written);
        Assert.Equal((HttpMethod.Post, $"/catalog/saved-searches/{Saved}/results"), (method, path));
        Assert.Equal($"/catalog/saved-searches/{Saved}/results?page=2&pageSize=50&timeZone=Europe%2FParis", Assert.Single(_api.WrittenAddresses));
        Assert.Equal(["1", "3"], body.GetProperty("values").GetProperty("/conditions/1").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(["1", "3"], page.FindAll(".criteria-replay-line input[type=number]").Select(f => f.GetAttribute("value")));
        Assert.NotNull(page.Find(".advanced-search-results"));
    }

    [Fact]
    public void WithoutVariableConditions_TheSearchIsLaunchedAtOnce_WithoutBlockOfValues()
    {
        Search([]);

        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.Empty(page.FindAll("form.criteria"));
        Assert.Equal((HttpMethod.Post, $"/catalog/saved-searches/{Saved}/results"), (Assert.Single(_api.Written).Method, _api.Written[0].Path));
        Assert.NotNull(page.Find(".advanced-search-results"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UtiliserCommeModele_IsPresentedTheSameWay_LeadingToTheReplayAsATemplate(bool variables)
    {
        Search(variables ? ["/conditions/1"] : []);

        var page = Open(new SavedSearchReplayAddress(Saved, variables ? Values : null));

        var template = page.Find(".saved-search-replay-heading a");
        Assert.Equal("Utiliser comme modèle", Text(template));
        Assert.Equal(new SavedSearchReplayAddress(Saved, variables ? Values : null, Template: true).Href(), template.GetAttribute("href"));
    }

    [Fact]
    public void AsATemplate_TheScreenOfTheAdvancedSearch_ItsCriteriaFilledWithTheValues_NotSearched()
    {
        Open(new SavedSearchReplayAddress(Saved, Values, Template: true), recorded: true);

        var address = AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        Assert.Equal((EntityKind.Album, false), (address.Entity, address.IsSearched));
        Assert.Equal(CriteriaVariables.Fill(Criteria, Values), address.Criteria, ConditionComparer.Instance);
        Assert.Equal(["saved-search.template"], _audience.Functions);
        Assert.Empty(_api.Written);
    }

    [Fact]
    public void Audience_TheReplayWithTheSearchAndTheValuesOfItsVariables_ThenTheScreenWithTheSearch()
    {
        Open(new SavedSearchReplayAddress(Saved, Values), recorded: true);

        Assert.Equal(["saved-search.replay", "saved-search"], _audience.Functions);
        Assert.Contains(_audience.Sent, sent => sent.Content.TryGetProperty("firstUse", out var use)
            && use.GetProperty("parameters").GetString()!.StartsWith($"saved={Saved}&values=", StringComparison.Ordinal));
    }

    // Until the criteria have read the search, which the page has read before them, nothing of its values is presented: a render
    // that comes in between, once the schema read, has no entity to present them on (an exception ended the circuit, #787).
    [Fact]
    public void UntilTheCriteriaHaveReadTheSearch_TheirBlockIsPresentedEmpty()
    {
        var read = 0;
        var never = new TaskCompletionSource();
        _api.Hold = (path, _) => path == $"/catalog/saved-searches/{Saved}" && ++read == 2 ? never.Task : Task.CompletedTask;

        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.Equal("Valeurs de la recherche", Text(page.Find(".advanced-search-criteria h2")));
        Assert.Empty(page.FindAll("form.criteria"));
    }

    // The criteria, kept by the navigation from a launch to the next, read the search again when its digest changes only.
    [Fact]
    public void TheCriteria_AreGivenTheSameDigest_UntilTheSearchIsModified()
    {
        string? Digest() => Open(new SavedSearchReplayAddress(Saved)).FindComponent<AdvancedSearchCriteria>().Instance.ReplayDigest;
        var read = Digest();

        Assert.NotNull(read);
        Assert.Equal(read, Digest());
        Search(["/conditions/0", "/conditions/1"]);
        Assert.NotEqual(read, Digest());
    }

    [Fact]
    public void Audience_BeforeTheValuesAreGiven_TheScreenOnly()
    {
        Open(new SavedSearchReplayAddress(Saved), recorded: true);

        Assert.Equal(["saved-search"], _audience.Functions);
    }

    [Fact]
    public void ASearchThatNoLongerExists_IsPresentedAsSuch()
    {
        _api.Failures[$"/catalog/saved-searches/{Saved}"] = HttpStatusCode.NotFound;

        var page = Open(new SavedSearchReplayAddress(Saved));

        Assert.NotNull(page.Find("[data-error-category]"));
        Assert.Empty(page.FindAll("form.criteria"));
    }

    // The saved search, its criteria stored without the values of its variable conditions.
    private void Search(IReadOnlyList<string> variables) =>
        _api.Answers[$"/catalog/saved-searches/{Saved}"] = new SavedSearchDetail(
            Saved, "Albums de Gaule par tome", "Les albums de Gaule, entre deux tomes.", EntityKind.Album, Criteria, variables);

    private IRenderedComponent<SavedSearchReplay> Open(SavedSearchReplayAddress address, bool recorded = false)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(address.Href());
        return Render<SavedSearchReplay>(parameters =>
        {
            parameters.Add(p => p.Id, Saved);
            if (recorded)
                parameters.AddCascadingValue(_request.Context);
        });
    }

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
