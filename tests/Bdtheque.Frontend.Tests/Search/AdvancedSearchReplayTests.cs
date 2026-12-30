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

    // The fields left empty take the frame of an error, and the first of them the focus, without any text (decision of the user,
    // #859); the browser says nothing of them, whose bubble named only the first.
    [Fact]
    public async Task AValueMissing_KeepsTheSearchFromLeaving_ItsFieldAloneInError_AndFocused_WithoutText()
    {
        var reveal = JSInterop.SetupModule(module => module.Identifier == "import" && ((string)module.Arguments[0]!).EndsWith("entry-form.js"))
            .SetupVoid("revealProblem", _ => true);
        var criteria = Open();
        var navigation = Services.GetRequiredService<NavigationManager>();
        var before = navigation.Uri;
        Assert.Empty(criteria.FindAll("[aria-invalid]"));

        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "1", "the first tome");
        var text = Text(criteria.Find("form.criteria"));
        await criteria.SubmitAsync("form");

        Assert.Equal(before, navigation.Uri);
        var fields = criteria.FindAll(".criteria-replay-line input[type=number]");
        Assert.Equal([null, "true"], fields.Select(f => f.GetAttribute("aria-invalid")));
        Assert.All(fields, field => Assert.False(field.HasAttribute("required")));
        Assert.Equal(text, Text(criteria.Find("form.criteria")));
        Assert.Single(reveal.Invocations);
    }

    [Fact]
    public async Task AFieldInError_LeavesItOnceGivenItsValue()
    {
        var criteria = Open();
        await criteria.SubmitAsync("form");
        Assert.Equal(2, criteria.FindAll("[aria-invalid=true]").Count);

        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "1", "the first tome");

        Assert.Null(criteria.FindAll(".criteria-replay-line input[type=number]")[0].GetAttribute("aria-invalid"));
        Assert.Equal("true", criteria.FindAll(".criteria-replay-line input[type=number]")[1].GetAttribute("aria-invalid"));
    }

    // Whatever the type of its data, the control that enters the value missing, by its label. The rows are
    // the names alone, which xUnit serializes, so that each case is listed and run on its own.
    private static readonly Dictionary<string, (SearchCondition Condition, string Variable, string Label)> Missing = new()
    {
        ["a text"] = (new SearchCriterion("title", Contains, []), "/conditions/0", "Valeur de « Titre »"),
        ["a number"] = (new SearchCriterion("volumeNumber", EqualTo, []), "/conditions/0", "Valeur de « Tome »"),
        ["a year"] = (new SearchCriterion("firstPublicationDate", EqualTo, []), "/conditions/0", "Valeur de « Date de première publication », année"),
        ["a member of a list"] = (new SearchCriterion("rating", Is, []), "/conditions/0", "Valeur de « Appréciation »"),
        ["a member of a toggle"] = (new SearchCriterion("possession", Is, []), "/conditions/0", "Valeur de « Possession »"),
        ["a yes or no"] = (new SearchCriterion("specialIssue", Is, []), "/conditions/0", "Valeur de « Hors-série »"),
        ["members as tags"] = (new SearchCriterion("rating", IsOneOf, []), "/conditions/0", "Ajouter une valeur à « Appréciation »"),
        ["records"] = (new SearchCriterion("record", IsOneOf, []), "/conditions/0", "Ajouter un album"),
        ["linked records"] = (new SearchLink("series", new SearchCriterion("record", IsOneOf, [])), "/conditions/0/condition", "Ajouter une série"),
        ["a number of linked records"] =
            (new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, [])), "/conditions/0/quantifier", "Nombre de « Éditions »"),
    };

    public static TheoryData<string> MissingValues => [.. Missing.Keys];

    [Theory]
    [MemberData(nameof(MissingValues))]
    public async Task TheControlOfAValueMissing_IsInError_WhateverItsType(string type)
    {
        var (condition, variable, label) = Missing[type];
        Search(condition, variable);
        var criteria = Open();
        Assert.Empty(InError(criteria));

        await criteria.SubmitAsync("form");

        Assert.True(InError(criteria) is [var control] && control == label, $"{type}: {string.Join(", ", InError(criteria))}");
    }

    // The parts of a date, each its own field: only those missing.
    [Fact]
    public async Task ADateToTheMonth_WithoutItsYear_OnlyItsYearInError()
    {
        Search(new SearchCriterion("firstPublicationDate", EqualTo, []), "/conditions/0");
        var criteria = Open();
        await criteria.ChangeAsync(() => criteria.Find("input[type=radio][value=Month]"), "Month", "the precision");
        await criteria.ChangeAsync(() => criteria.Find(".criteria-month select"), "03", "the month");

        await criteria.SubmitAsync("form");

        Assert.Equal("true", criteria.Find(".criteria-year").GetAttribute("aria-invalid"));
        Assert.Null(criteria.Find(".criteria-month select").GetAttribute("aria-invalid"));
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

    // The search launched, the component receives the values of the new address: presented at once, without waiting for the API, whose
    // late answer would replace the values typed meanwhile.
    [Fact]
    public async Task TheValuesOfANewAddress_ArePresentedAtOnce_AndNeverReplaceThoseTypedSince()
    {
        var criteria = Open(new Dictionary<string, IReadOnlyList<string>> { ["/conditions/1"] = ["2", "5"] });
        var answer = new TaskCompletionSource();
        _api.Hold = (_, _) => answer.Task;

        criteria.Render(parameters => parameters
            .Add(c => c.ReplayValues, new Dictionary<string, IReadOnlyList<string>> { ["/conditions/1"] = ["3", "5"] }));

        Assert.Equal("3", criteria.FindAll(".criteria-replay-line input[type=number]")[0].GetAttribute("value"));
        await criteria.InputAsync(() => criteria.FindAll(".criteria-replay-line input[type=number]")[0], "4", "the first tome");
        answer.SetResult();
        await criteria.ClickAsync(() => criteria.Find(".saved-search-replay-heading button"));

        var address = SavedSearchReplayAddress.Parse(Saved, new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        Assert.Equal(["4", "5"], address.Values!["/conditions/1"]);
    }

    // The search modified since, in another tab: the page, which reads it again at each launch, gives its new digest, and the values
    // asked are then those of the search whose results it presents.
    [Fact]
    public void ASearchModifiedSince_HasItsNewVariableConditionsAsked()
    {
        var criteria = Open();
        Assert.Equal("Tome est compris entre", Text(criteria.Find(".criteria-replay-sentence")));
        Search(new SearchCriterion("title", Contains, []), "/conditions/0");

        criteria.Render(parameters => parameters.Add(c => c.ReplayDigest, "modified"));

        Assert.Equal("Titre contient", Text(Assert.Single(criteria.FindAll(".criteria-replay-sentence"))));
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

    // The saved search replayed, of a single condition, whose variable one is that of the pointer.
    private void Search(SearchCondition condition, string variable) =>
        _api.Answers[$"/catalog/saved-searches/{Saved}"] = new SavedSearchDetail(
            Saved, "Albums de Gaule par tome", null, EntityKind.Album, new SearchGroup(SearchOperator.And, [condition]), [variable]);

    // The controls in error, by the label that names them: a field, a group of radio buttons, or a button, which is not said invalid.
    private static List<string> InError(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        [.. criteria.FindAll("[aria-invalid=true], button[data-error-focus]").Select(control =>
            Words(control.GetAttribute("aria-label") ?? criteria.Find($"label[for='{control.Id}']").TextContent))];

    private IRenderedComponent<AdvancedSearchCriteria> Open(IReadOnlyDictionary<string, IReadOnlyList<string>>? values = null) =>
        Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Replay, Saved)
            .Add(c => c.ReplayDigest, "read")
            .Add(c => c.ReplayValues, values)
            .Add(c => c.ReplayName, "Albums de Gaule par tome"));

    private static string Text(IElement element) => Words(element.TextContent);

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
