using System.Globalization;
using AngleSharp.Dom;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Search;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The values of a replay, asked by the criteria of the saved search (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md):
/// a line per variable condition, its sentence and its fields, never the other criteria; « Rechercher » leads to the address of
/// the replay with every value, a missing value keeping the search from leaving.
/// </summary>
public sealed class AdvancedSearchReplayTests : BunitContext, IDisposable
{
    private static readonly Guid Saved = Guid.Parse("01a247da-1ce4-79f5-ac77-6854bb3dd1e0");

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly Pages.FakeAdminApi _api = new(new Audience.FakeAudienceApi());

    public AdvancedSearchReplayTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api.AddServices(Services, new TestRequest());
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        _api.Answers[$"/catalog/saved-searches/{Saved}"] = new SavedSearchDetail(Saved, "Albums de Gaule par tome", null, EntityKind.Album,
            new SearchGroup(SearchOperator.And,
            [
                new SearchCriterion("title", Contains, ["Gaule"], MatchCaseAndAccents: true),
                new SearchCriterion("volumeNumber", Between, []),
            ]),
            ["/conditions/1"]);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void OnlyTheVariableConditions_AreAsked_WithoutTheirDataNorTheirComparisonToChange()
    {
        var criteria = Open();

        Assert.Equal("Tome est compris entre", Text(Assert.Single(criteria.FindAll(".criteria-replay-line .criteria-replay-sentence"))));
        Assert.Empty(criteria.FindAll(".criteria-field, .criteria-comparison, #criteria-entity, .criteria-match-case, input[type=checkbox]"));
        // The constant criterion « Titre contient Gaule », which only the name of the search heading the screen recalls.
        Assert.DoesNotContain("Gaule", criteria.Find("form.criteria").OuterHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AValueMissing_KeepsTheSearchFromLeaving_AndSaysSo()
    {
        var criteria = Open();
        var navigation = Services.GetRequiredService<NavigationManager>();
        var before = navigation.Uri;

        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "1", "the first tome");
        await criteria.SubmitAsync("form");

        Assert.Equal(before, navigation.Uri);
        Assert.EndsWith("Donnez une valeur à chaque condition de la recherche.", Text(criteria.Find(".criteria-replay [data-error-category]")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryValueGiven_Rechercher_LeadsToTheReplayWithThem()
    {
        var criteria = Open();

        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "1", "the first tome");
        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[1], "3", "the last tome");
        await criteria.SubmitAsync("form");

        var uri = new Uri(Services.GetRequiredService<NavigationManager>().Uri);
        var address = SavedSearchReplayAddress.Parse(Saved, uri.Query);
        Assert.Equal(new SavedSearchReplayAddress(Saved).Href(), uri.AbsolutePath);
        Assert.Equal(["1", "3"], address.Values!["/conditions/1"]);
        Assert.Equal((1, false), (address.Page, address.Template));
    }

    // « Utiliser comme modèle » takes the values entered, the search launched or not, a value missing included: the model of a new
    // search (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md).
    [Fact]
    public async Task UtiliserCommeModele_LeadsToTheTemplate_WithTheValuesEntered()
    {
        var criteria = Open(new Dictionary<string, IReadOnlyList<string>> { ["/conditions/1"] = ["2", "5"] });

        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "4", "the first tome");
        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[1], "", "the last tome");
        await criteria.ClickAsync(() => criteria.Find(".saved-search-replay-heading button"));

        var address = SavedSearchReplayAddress.Parse(Saved, new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        Assert.True(address.Template);
        Assert.Equal(["4", ""], address.Values!["/conditions/1"]);
    }

    // Until the circuit has read the search, a link to the template with the values of the address, as the page renders it.
    [Fact]
    public void BeforeTheCircuit_UtiliserCommeModele_IsALinkToTheTemplateWithTheValuesOfTheAddress()
    {
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var values = new Dictionary<string, IReadOnlyList<string>> { ["/conditions/1"] = ["2", "5"] };

        var criteria = Open(values);

        Assert.Equal("Albums de Gaule par tome", Text(criteria.Find(".saved-search-replay-heading h1")));
        Assert.Equal(new SavedSearchReplayAddress(Saved, values, Template: true).Href(), criteria.Find(".saved-search-replay-heading a").GetAttribute("href"));
    }

    private IRenderedComponent<AdvancedSearchCriteria> Open(IReadOnlyDictionary<string, IReadOnlyList<string>>? values = null) =>
        Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Replay, Saved)
            .Add(c => c.ReplayValues, values)
            .Add(c => c.ReplayName, "Albums de Gaule par tome"));

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
