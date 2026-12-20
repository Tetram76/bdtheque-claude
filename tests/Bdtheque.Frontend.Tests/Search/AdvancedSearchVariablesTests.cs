using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bunit.TestDoubles;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Search;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The variable conditions of the advanced search, which the administrator sets in the panel of each condition, its line saying it,
/// and the API designates by their JSON pointers into the criteria as the screen writes them
/// (fonctionnel/recherche-avancee/recherches-enregistrees.md); « Optimiser », and the panel of the saving that
/// « Enregistrer la recherche… » opens (visuel/recherche-avancee/recherche-avancee.md).
/// </summary>
public sealed class AdvancedSearchVariablesTests : BunitContext, IDisposable
{
    private static readonly Guid SeriesOne = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000011");
    private static readonly Guid SavedId = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000091");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly Pages.FakeAdminApi _api = new(new Audience.FakeAudienceApi());
    private readonly BunitAuthorizationContext _authorization;
    private OptimizedSearch? _optimized;

    public AdvancedSearchVariablesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api.AddServices(Services, new TestRequest());
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        // A visitor, unless the test signs the administrator in.
        _authorization = AddAuthorization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    // Every condition that takes a value, at every depth: a criterion, under « aucune », the NOT of its OR; the records of a link
    // to a single record; the numbers of a link to several, each its own link joined by OR, which carries its conditions.
    private static readonly SearchCondition Everything = new SearchGroup(SearchOperator.And,
    [
        new SearchCriterion("title", Contains, ["pirate"]),
        new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("volumeNumber", Between, ["1", "2"])])),
        new SearchLink("series", new SearchCriterion("record", Is, [SeriesOne.ToString()])),
        new SearchGroup(SearchOperator.Or,
        [
            new SearchLink("editions", new SearchCriterion("publicationYear", EqualTo, ["2000"]), new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, ["2"])),
            new SearchLink("editions", new SearchCriterion("publicationYear", EqualTo, ["2000"]), new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, ["4"])),
        ]),
        new SearchCriterion("title", IsSet),
    ]);

    private static readonly string[] EveryPointer =
    [
        "/conditions/0",
        "/conditions/1/condition/conditions/0",
        "/conditions/2/condition",
        "/conditions/3/conditions/0/quantifier",
        "/conditions/3/conditions/0/condition/conditions/0",
        "/conditions/3/conditions/1/quantifier",
        "/conditions/3/conditions/1/condition/conditions/0",
    ];

    [Fact]
    public void ThePointers_DesignateInTheCriteriaWrittenTheConditionsThatTakeAValue()
    {
        // The pointers into the criteria as the screen writes them.
        var screen = CriteriaGroup.From(Everything, SearchSchemas.Schema, EntityKind.Album).ToCondition();
        var root = CriteriaGroup.From(screen, SearchSchemas.Schema, EntityKind.Album, EveryPointer);

        var pointers = CriteriaVariables.Pointers(root);

        Assert.Equal(EveryPointer, pointers);
        var written = JsonSerializer.SerializeToNode(root.ToCondition(), Json)!;
        foreach (var pointer in pointers)
        {
            var designated = Resolve(written, pointer);
            Assert.True(designated?["field"] is not null || pointer.EndsWith("/quantifier", StringComparison.Ordinal), pointer);
        }
    }

    // A root « au moins une » of two blocks of a same link, each with a number and no condition, is written as the OR of two links
    // « un nombre », which the screen reads back as that root, not as one block of two numbers: the pointers of the numbers hold.
    [Fact]
    public void ARootOfTwoBlocksOfASameLink_IsReadBackAsWritten_ItsPointersHolding()
    {
        var root = new CriteriaGroup { Mode = GroupMode.Any };
        var editions = SearchSchemas.Schema.Entities.Single(e => e.Entity == EntityKind.Album).Links.Single(l => l.Key == "editions");
        foreach (var _ in new[] { 1, 2 })
        {
            var link = CriteriaLink.On(editions, SearchSchemas.Schema);
            link.AddCount();
            link.Counts[0].IsVariable = true;
            root.Children.Add(link);
        }
        var written = root.ToCondition();
        var pointers = CriteriaVariables.Pointers(root);

        var read = CriteriaGroup.From(written, SearchSchemas.Schema, EntityKind.Album, pointers);

        Assert.Equal(["/conditions/0/quantifier", "/conditions/1/quantifier"], pointers);
        Assert.Equal(JsonSerializer.Serialize(written, Json), JsonSerializer.Serialize(read.ToCondition(), Json));
        Assert.Equal(pointers, CriteriaVariables.Pointers(read));
    }

    // Two blocks of a same link, each with its number and a variable condition on the year, saved without their values: a variable
    // condition is the same as no other, its value unknown (decision of the user), so the blocks stay two, each asking its own year,
    // never one block of two numbers whose single year both would take.
    [Fact]
    public void TwoBlocksOfASameLinkWithVariableConditions_StayTwoBlocks_EachItsOwnValues()
    {
        static SearchLink Block(string count) =>
            new("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", EqualTo)]), new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, [count]));
        var saved = new SearchGroup(SearchOperator.And, [new SearchGroup(SearchOperator.Or, [Block("2"), Block("3")])]);
        string[] variables = ["/conditions/0/conditions/0/condition/conditions/0", "/conditions/0/conditions/1/condition/conditions/0"];

        var read = CriteriaGroup.From(saved, SearchSchemas.Schema, EntityKind.Album, variables);

        var either = Assert.IsType<CriteriaGroup>(Assert.Single(read.Children));
        Assert.Equal(GroupMode.Any, either.Mode);
        Assert.All(either.Children, block => Assert.Single(Assert.IsType<CriteriaLink>(block).Counts));
        Assert.Equal(variables, CriteriaVariables.Pointers(read));
        // Without variable conditions, the same links are one block of two numbers, as the screen builds it.
        Assert.Equal(2, Assert.IsType<CriteriaLink>(Assert.Single(CriteriaGroup.From(saved, SearchSchemas.Schema, EntityKind.Album).Children)).Counts.Count);
    }

    // A designation of a single record reads « est » or « n'est pas »; variable, the records it was built with are not saved, and its
    // replay may designate several: it stays « est l'un de » or « n'est aucun de », which takes any number of them.
    [Fact]
    public void AVariableDesignation_IsWrittenOpenToAnyNumberOfRecords()
    {
        var designations = new SearchGroup(SearchOperator.And,
        [
            new SearchLink("series", new SearchCriterion("record", Is, [SeriesOne.ToString()])),
            new SearchCriterion("record", IsNot, [SeriesOne.ToString()]),
            new SearchLink("series", new SearchCriterion("record", IsNot, [SeriesOne.ToString()])),
        ]);
        var root = CriteriaGroup.From(designations, SearchSchemas.Schema, EntityKind.Album, ["/conditions/0/condition", "/conditions/1"]);

        var written = (SearchGroup)root.ToCondition();
        Assert.Equal(IsOneOf, ((SearchCriterion)((SearchLink)written.Conditions[0]).Condition!).Comparison);
        Assert.Equal(IsNoneOf, ((SearchCriterion)written.Conditions[1]).Comparison);
        // A constant designation of a single record still reads « n'est pas ».
        Assert.Equal(IsNot, ((SearchCriterion)((SearchLink)written.Conditions[2]).Condition!).Comparison);
    }

    // A pointer that designates no condition, or one that takes no value, designates no variable condition.
    [Fact]
    public void APointerThatDesignatesNoConditionTakingAValue_DesignatesNone()
    {
        var root = CriteriaGroup.From(Everything, SearchSchemas.Schema, EntityKind.Album, ["/conditions/0/nothing", "/conditions/4", "/conditions/3"]);

        Assert.Empty(CriteriaVariables.Pointers(root));
    }

    // A condition by its path, within the links of its path: its pointer goes through each of them.
    [Fact]
    public void ThePointerOfAConditionByItsPath_GoesThroughTheLinksOfItsPath()
    {
        var criteria = new SearchGroup(SearchOperator.And, [new SearchLink("series", new SearchCriterion("title", Contains, ["brume"]))]);
        var root = CriteriaGroup.From(criteria, SearchSchemas.Schema, EntityKind.Album, ["/conditions/0/condition"]);

        Assert.True(Assert.IsType<CriteriaRule>(Assert.Single(root.Children)).IsVariable);
        Assert.Equal(["/conditions/0/condition"], CriteriaVariables.Pointers(root));
    }

    // A saved search may hold a group within a link to a single record, which the screen writes as conditions each by its path
    // (#768): its variable condition stays variable, and its replay sends its values by the pointer the saved search keeps, even
    // though the screen writes the condition elsewhere.
    [Fact]
    public void AVariableConditionWithinALinkToASingleRecord_StaysVariable_ItsValuesByThePointerSaved()
    {
        var saved = new SearchGroup(SearchOperator.And,
            [new SearchLink("series", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["brume"])]))]);
        const string pointer = "/conditions/0/condition/conditions/0";

        var (root, variables) = CriteriaVariables.Read(saved, SearchSchemas.Schema, EntityKind.Album, [pointer]);

        Assert.True(Assert.IsType<CriteriaRule>(Assert.Single(root.Children)).IsVariable);
        Assert.Equal(["/conditions/0/condition"], CriteriaVariables.Pointers(root));
        var values = CriteriaVariables.ValuesOf(root, variables);
        Assert.Equal([pointer], values.Keys);
        Assert.Equal(["brume"], values[pointer]);
    }

    // For the administrator, a variable condition says so on its line, in text only, and is set in its panel by the tab « Une
    // variable », the last; each number of a linked list by its toggle « constante » or « variable » (decisions of the user, #768).
    [Fact]
    public async Task ForTheAdministrator_AVariableConditionSaysItOnItsLine_AndIsSetInItsPanel()
    {
        _authorization.SetAuthorized("admin");

        var criteria = Open(Everything, EveryPointer[..1]);

        Assert.Equal("Titre contient « pirate », variable", Lines(criteria)[1]);
        Assert.Empty(criteria.FindAll(".criteria-plan button.criteria-variable, .criteria-plan select[id$='-variable']"));
        await OpenAsync(criteria, "Titre contient « pirate », variable");
        Assert.Equal(["Une valeur", "Une autre donnée", "Une variable"], criteria.FindAll("dialog [role=tab]").Select(o => o.TextContent.Trim()));
        Assert.Equal("true", criteria.Find("#criteria-panel-against-variable").GetAttribute("aria-selected"));
        Assert.Equal("pirate", criteria.Find("dialog input.criteria-text").GetAttribute("value"));
        await criteria.ClickAsync(() => criteria.FindAll("dialog .button").Single(b => b.TextContent.Trim() == "Annuler"));

        // The numbers of a linked list, each its own setting.
        await criteria.ClickAsync("button[aria-label='Nombre de «\u00A0Éditions\u00A0»']");
        Assert.Equal(2, criteria.FindAll("dialog .criteria-toggle[id$='-variable']").Count);
    }

    [Fact]
    public async Task ForAVisitor_NoConditionIsVariable_NorIsTheSearchSaved()
    {
        var criteria = Open(Everything, EveryPointer);

        Assert.Equal("Titre contient « pirate »", Lines(criteria)[1]);
        Assert.Equal(["Rechercher", "Optimiser"], criteria.FindAll(".criteria-actions .button").Select(b => b.TextContent.Trim()));
        await OpenAsync(criteria, "Titre contient « pirate »");
        Assert.Empty(criteria.FindAll("#criteria-panel-against-variable"));
    }

    [Fact]
    public async Task TheSearch_KeepsTheVariableConditionsAndTheSavedSearch_InItsAddress()
    {
        _authorization.SetAuthorized("admin");
        var criteria = Open(Everything, saved: SavedId);

        await OpenAsync(criteria, "Tome est compris entre 1 et 2");
        await criteria.ClickAsync("#criteria-panel-against-variable");
        await criteria.SubmitAsync("form.criteria-panel");
        await criteria.SubmitAsync("form.criteria");

        var address = Address();
        Assert.Equal(["/conditions/1/condition/conditions/0"], address.Variables);
        // The saved search by the path of the screen of the administration.
        Assert.Equal(AppPaths.AdminEditSavedSearch(SavedId), new Uri(Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath);
        Assert.False(address.Saving);
    }

    [Fact]
    public async Task EnregistrerLaRecherche_OpensThePanelOverTheCriteriaAsTheyAre()
    {
        _authorization.SetAuthorized("admin");
        var criteria = Open(Everything, EveryPointer[..1]);

        await criteria.ClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(b => b.TextContent.Trim() == "Enregistrer la recherche…"));

        var address = Address();
        Assert.True(address.Saving);
        Assert.Equal(["/conditions/0"], address.Variables);
        Assert.Equal(
            JsonSerializer.Serialize(CriteriaGroup.From(Everything, SearchSchemas.Schema, EntityKind.Album).ToCondition(), Json),
            JsonSerializer.Serialize(address.Criteria, Json));
    }

    // The criteria rewritten by the API take the place of those presented, each variable condition where it now stands.
    [Fact]
    public async Task Optimiser_PresentsTheCriteriaTheApiRewrote_WithTheirVariableConditions()
    {
        _authorization.SetAuthorized("admin");
        _optimized = new OptimizedSearch(new SearchGroup(SearchOperator.And, [new SearchCriterion("volumeNumber", Between, ["1", "4"])]), ["/conditions/0"]);
        var criteria = Open(Everything, EveryPointer[..1]);

        await criteria.ClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(b => b.TextContent.Trim() == "Optimiser"));

        var (_, _, body) = Assert.Single(_api.Written, write => write.Path == "/catalog/search/optimize");
        var request = body.Deserialize<OptimizeSearchRequest>(Json)!;
        Assert.Equal(EntityKind.Album, request.Entity);
        Assert.Equal(["/conditions/0"], request.Variables!);
        Assert.Equal(["Tome est compris entre 1 et 4, variable"], Lines(criteria).Skip(1));
    }

    // The criteria stay open to changes while the API answers: its answer, about the criteria sent, never takes the place of those
    // changed meanwhile.
    [Fact]
    public async Task Optimiser_LeavesTheCriteriaChangedWhileTheApiAnswers()
    {
        _authorization.SetAuthorized("admin");
        _optimized = new OptimizedSearch(new SearchGroup(SearchOperator.And, [new SearchCriterion("volumeNumber", Between, ["1", "4"])]), []);
        var answered = new TaskCompletionSource();
        _api.Hold = (path, _) => path == "/catalog/search/optimize" ? answered.Task : Task.CompletedTask;
        var criteria = Open(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["pirate"])]));

        var optimizing = await criteria.StartClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(b => b.TextContent.Trim() == "Optimiser"));
        await OpenAsync(criteria, "Titre contient « pirate »");
        await criteria.InputAsync("dialog input.criteria-text", "corsaire");
        await criteria.SubmitAsync("form.criteria-panel");
        answered.SetResult();
        await optimizing.EndAsync("« Optimiser »");

        Assert.Single(_api.Written, write => write.Path == "/catalog/search/optimize");
        Assert.Equal(["Titre contient « corsaire »"], Lines(criteria).Skip(1));
    }

    // Nor of criteria being changed: the panel of a condition opened while the API answers, validated after its answer, changes the
    // criteria presented.
    [Fact]
    public async Task Optimiser_LeavesTheCriteriaWhoseConditionIsBeingChanged()
    {
        _authorization.SetAuthorized("admin");
        _optimized = new OptimizedSearch(new SearchGroup(SearchOperator.And, [new SearchCriterion("volumeNumber", Between, ["1", "4"])]), []);
        var answered = new TaskCompletionSource();
        _api.Hold = (path, _) => path == "/catalog/search/optimize" ? answered.Task : Task.CompletedTask;
        var criteria = Open(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["pirate"])]));

        var optimizing = await criteria.StartClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(b => b.TextContent.Trim() == "Optimiser"));
        await OpenAsync(criteria, "Titre contient « pirate »");
        await criteria.InputAsync("dialog input.criteria-text", "corsaire");
        answered.SetResult();
        await optimizing.EndAsync("« Optimiser »");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal(["Titre contient « corsaire »"], Lines(criteria).Skip(1));
    }

    // The panel of the condition whose line reads so.
    private static Task OpenAsync(IRenderedComponent<AdvancedSearchCriteria> criteria, string line) =>
        criteria.ClickAsync(() => criteria.FindAll(".criteria-sentence").Single(sentence => Normalized(sentence.TextContent) == line));

    private static List<string> Lines(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        [.. criteria.FindAll(".criteria-plan .criteria-line").Select(line => Normalized(line.TextContent))];

    // A text as it reads, its spaces as they show, the options of a list aside.
    private static string Normalized(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Replace(" ,", ",", StringComparison.Ordinal);

    private AdvancedSearchAddress Address() =>
        AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);

    private IRenderedComponent<AdvancedSearchCriteria> Open(SearchCondition criteria, IReadOnlyList<string>? variables = null, Guid? saved = null)
    {
        // The API names the series the criteria designate, and answers « Optimiser » with what the test sets.
        _api.Write = (method, path, _) => (method, path) switch
        {
            ({ Method: "POST" }, "/catalog/search/designations") =>
                Pages.FakeAdminApi.Json(new List<SearchDesignation> { new(EntityKind.Series, SeriesOne, new NameLabel("Capitaine Brume")) }),
            ({ Method: "POST" }, "/catalog/search/optimize") when _optimized is not null => Pages.FakeAdminApi.Json(_optimized),
            _ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound),
        };
        return Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Entity, EntityKind.Album)
            .Add(c => c.Criteria, criteria)
            .Add(c => c.Variables, variables)
            .Add(c => c.Saved, saved)
            .Add(c => c.Administration, saved is not null));
    }

    // RFC 6901, without escaped tokens, which the keys of the contract never need.
    private static JsonNode? Resolve(JsonNode node, string pointer) =>
        pointer.Split('/').Skip(1).Aggregate<string, JsonNode?>(node, (current, token) =>
            current is JsonArray array ? array[int.Parse(token, CultureInfo.InvariantCulture)] : current?[token]);
}
