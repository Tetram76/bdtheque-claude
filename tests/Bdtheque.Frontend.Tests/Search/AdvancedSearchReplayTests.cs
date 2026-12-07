using System.Globalization;
using AngleSharp.Dom;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Search;
using Bdtheque.Frontend.Tests.Controls;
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
        Assert.DoesNotContain("Gaule", criteria.Markup, StringComparison.Ordinal);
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

    private IRenderedComponent<AdvancedSearchCriteria> Open() =>
        Render<AdvancedSearchCriteria>(parameters => parameters.Add(c => c.Replay, Saved));

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
