using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Common;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Tests;

/// <summary>
/// The saved searches (fonctionnel/recherche-avancee/recherches-enregistrees.md): their administration
/// (<c>/admin/saved-searches</c>), and their list, criteria and replay in the consultation
/// (<c>/catalog/saved-searches</c>).
/// </summary>
public sealed class SavedSearchEndpointsTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    // The albums whose title contains the marker of the test, and a given text, the condition the variable designates.
    private SearchGroup AlbumsTitled(string? text) =>
        new(SearchOperator.And, [new SearchCriterion("title", Contains, [_marker]), new SearchCriterion("title", Contains, text is null ? null : [text])]);

    private const string TitleLocation = "/conditions/1";

    [Fact]
    public async Task Create_ReturnsTheSearchAsStored_TheVariableConditionsWithoutValues()
    {
        var content = new SavedSearchContent($"  {Name()}  ", "  Les albums de Tintin  ", EntityKind.Album, AlbumsTitled("Tintin"), [TitleLocation]);

        var response = await _client.PostAsJsonAsync("/admin/saved-searches", content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<SavedSearchForm>())!;
        Assert.Equal($"/admin/saved-searches/{created.Id}", response.Headers.Location?.OriginalString);
        AssertSameJson(
            content with { Name = content.Name.Trim(), Description = "Les albums de Tintin", Criteria = AlbumsTitled(null) },
            created.Content);
        // The dates of the record, which its panel presents (#780).
        Assert.NotEqual(default, created.CreatedAt);
        Assert.Equal(created.CreatedAt, created.ModifiedAt);
        AssertSameJson(created, await _client.GetFromJsonAsync<SavedSearchForm>($"/admin/saved-searches/{created.Id}"));
    }

    [Fact]
    public async Task Create_WithBlankName_IsABusinessError()
    {
        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(" ", AlbumsTitled("Tintin")));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.SavedSearchNameRequired, ["/name"]);
    }

    [Fact]
    public async Task Create_WithANameLongerThanTheColumn_IsABusinessError()
    {
        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(new string('R', 201), AlbumsTitled("Tintin")));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.TextTooLong, ["/name"]);
    }

    [Fact]
    public async Task Create_WithNameDifferingOnlyByCaseAndAccents_IsABusinessError()
    {
        await CreateAsync($"Éditions {_marker}", AlbumsTitled("Tintin"));

        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content($"EDITIONS {_marker}", AlbumsTitled("Tintin")));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.SavedSearchNameAlreadyUsed, ["/name"]);
    }

    [Fact]
    public async Task Create_WithAGroupLeftWithoutCondition_IsABusinessError()
    {
        var criteria = new SearchGroup(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, ["Tintin"]), new SearchGroup(SearchOperator.Or, [])]);

        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(Name(), criteria));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchGroupEmpty);
    }

    [Fact]
    public async Task Create_WithAConstantValueLeftEmpty_IsABusinessError()
    {
        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(Name(), AlbumsTitled("")));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchValueMissing);
    }

    [Fact]
    public async Task Create_WithAVariableConditionWithoutValue_IsAccepted()
    {
        // Its value is asked at each replay.
        var created = await CreateAsync(Name(), AlbumsTitled(""), [TitleLocation]);

        AssertSameJson(AlbumsTitled(null), created.Content.Criteria);
        Assert.Equal([TitleLocation], created.Content.Variables);
    }

    [Fact]
    public async Task Create_WithAVariableNumberOfLinkedRecords_KeepsItWithoutValues()
    {
        var criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, [_marker]),
            new SearchLink("editions", Quantifier: new SearchQuantifier(SearchQuantifierKind.Count, Between, ["2", "3"])),
        ]);

        var created = await CreateAsync(Name(), criteria, ["/conditions/1/quantifier"]);

        AssertSameJson(
            criteria with { Conditions = [criteria.Conditions[0], new SearchLink("editions", Quantifier: new SearchQuantifier(SearchQuantifierKind.Count, Between))] },
            created.Content.Criteria);
    }

    [Fact]
    public async Task Create_WithCriteriaTheSchemaDoesNotDescribe_IsATechnicalError()
    {
        // Valid for the albums, but the series have no volume number.
        var response = await _client.PostAsJsonAsync(
            "/admin/saved-searches", Content(Name(), new SearchCriterion("volumeNumber", EqualTo, ["1"]), entity: EntityKind.Series));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    [Theory]
    // Nothing there, a group, a data, a condition without value, a link counting no number, a comparison of two data.
    [InlineData("/conditions/9")]
    [InlineData("")]
    [InlineData("/conditions/1/field")]
    [InlineData("/conditions/2")]
    [InlineData("/conditions/3/quantifier")]
    [InlineData("/conditions/4")]
    public async Task Create_WithAVariableOnAConditionTakingNoValue_IsATechnicalError(string location)
    {
        var criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, [_marker]),
            new SearchCriterion("title", Contains, ["Tintin"]),
            new SearchCriterion("summary", IsSet),
            new SearchLink("editions", Quantifier: new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchDataComparison("title", EqualTo, new SearchOperand("sortKey")),
        ]);

        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(Name(), criteria, [location]));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    [Fact]
    public async Task Create_WithTwoVariablesOnTheSameCondition_IsATechnicalError()
    {
        var response = await _client.PostAsJsonAsync("/admin/saved-searches", Content(Name(), AlbumsTitled("Tintin"), [TitleLocation, TitleLocation]));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    [Fact]
    public async Task Update_AtTheCurrentVersion_RenamesDescribesAndReplacesItsSearch()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"), [TitleLocation]);
        var content = new SavedSearchContent(Name(), "Les séries en A", EntityKind.Series, new SearchCriterion("title", StartsWith, ["A"]), []);

        var response = await _client.PutAsJsonAsync($"/admin/saved-searches/{search.Id}", new UpdateSavedSearchRequest(content, search.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<SavedSearchForm>())!;
        AssertSameJson(content, updated.Content);
        Assert.NotEqual(search.Version, updated.Version);
        AssertSameJson(updated, await _client.GetFromJsonAsync<SavedSearchForm>($"/admin/saved-searches/{search.Id}"));
    }

    [Fact]
    public async Task Update_WithBlankName_DesignatesTheNameOfItsContent()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"));

        var response = await _client.PutAsJsonAsync(
            $"/admin/saved-searches/{search.Id}", new UpdateSavedSearchRequest(search.Content with { Name = " " }, search.Version));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.SavedSearchNameRequired, ["/content/name"]);
    }

    [Fact]
    public async Task Update_WithANameLongerThanTheColumn_DesignatesTheNameOfItsContent()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"));

        var response = await _client.PutAsJsonAsync(
            $"/admin/saved-searches/{search.Id}",
            new UpdateSavedSearchRequest(search.Content with { Name = new string('R', 201) }, search.Version));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.TextTooLong, ["/content/name"]);
    }

    [Fact]
    public async Task Update_ToTheNameOfAnotherSearch_DesignatesTheNameOfItsContent()
    {
        var other = await CreateAsync(Name(), AlbumsTitled("Tintin"));
        var search = await CreateAsync(Name(), AlbumsTitled("Astérix"));

        var response = await _client.PutAsJsonAsync(
            $"/admin/saved-searches/{search.Id}",
            new UpdateSavedSearchRequest(search.Content with { Name = other.Content.Name.ToUpperInvariant() }, search.Version));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.SavedSearchNameAlreadyUsed, ["/content/name"]);
    }

    [Fact]
    public async Task Update_FromAStaleVersion_IsAFunctionalError()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"));
        await _client.PutAsJsonAsync($"/admin/saved-searches/{search.Id}", new UpdateSavedSearchRequest(search.Content with { Name = Name() }, search.Version));

        var response = await _client.PutAsJsonAsync(
            $"/admin/saved-searches/{search.Id}", new UpdateSavedSearchRequest(search.Content with { Name = Name() }, search.Version));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.Conflict, ProblemTypes.Functional);
    }

    [Fact]
    public async Task Get_UnknownSearch_IsAFunctionalError()
    {
        await ProblemAssert.IsProblemAsync(
            await _client.GetAsync($"/admin/saved-searches/{Guid.CreateVersion7()}"), HttpStatusCode.NotFound, ProblemTypes.Functional);
        await ProblemAssert.IsProblemAsync(
            await _client.GetAsync($"/catalog/saved-searches/{Guid.CreateVersion7()}"), HttpStatusCode.NotFound, ProblemTypes.Functional);
        await ProblemAssert.IsProblemAsync(
            await _client.PostAsJsonAsync($"/catalog/saved-searches/{Guid.CreateVersion7()}/results", new ReplaySavedSearchRequest(null)),
            HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    [Fact]
    public async Task Delete_AsConfirmed_HasNoOtherEffect()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"));
        var impact = (await _client.GetFromJsonAsync<DeletionImpact>($"/admin/saved-searches/{search.Id}/deletion-impact"))!;

        var response = await _client.DeleteAsync(
            $"/admin/saved-searches/{search.Id}?version={search.Version}&fingerprint={Uri.EscapeDataString(impact.Fingerprint)}");

        Assert.Empty(impact.BlockedBy);
        Assert.Empty(impact.AssociationsRemoved);
        Assert.Empty(impact.DeletedWith);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await ProblemAssert.IsProblemAsync(
            await _client.GetAsync($"/admin/saved-searches/{search.Id}"), HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    [Fact]
    public async Task List_PresentsTheSearchesByName()
    {
        var b = await CreateAsync($"B {_marker}", AlbumsTitled("Tintin"), description: "Les albums de Tintin");
        var a = await CreateAsync($"a {_marker}", new SearchCriterion("title", StartsWith, ["A"]), entity: EntityKind.Series);

        var page = (await _client.GetFromJsonAsync<Page<SavedSearchListItem>>($"/catalog/saved-searches?q={_marker}"))!;

        Assert.Equal(
            [
                new SavedSearchListItem(a.Id, a.Content.Name, null, EntityKind.Series),
                new SavedSearchListItem(b.Id, b.Content.Name, "Les albums de Tintin", EntityKind.Album),
            ],
            page.Items);
    }

    [Fact]
    public async Task ListOfTheAdministration_FindsByName_UnderTheEntryOfTheNavigation_ByName()
    {
        var b = await CreateAsync($"Bulles {_marker}", AlbumsTitled("Tintin"), description: "Les albums de Tintin");
        var a = await CreateAsync($"bandes {_marker}", new SearchCriterion("title", StartsWith, ["A"]), entity: EntityKind.Series);
        await CreateAsync($"Cases {_marker}", AlbumsTitled("Astérix"));

        var page = (await _client.GetFromJsonAsync<Page<SavedSearchAdminListItem>>($"/admin/saved-searches?q={_marker}&entry=B"))!;

        Assert.Equal(
            [
                (a.Id, a.Content.Name, null, EntityKind.Series, a.Version),
                (b.Id, b.Content.Name, "Les albums de Tintin", EntityKind.Album, b.Version),
            ],
            page.Items.Select(s => (s.Id, s.Name, s.Description, s.Entity, s.Version)));
    }

    [Fact]
    public async Task ListOfTheAdministration_FiltersOnTheEntitySearched_AndOnTheVariableConditions()
    {
        var variable = await CreateAsync($"Albums par titre {_marker}", AlbumsTitled("Tintin"), [TitleLocation]);
        var constant = await CreateAsync($"Albums de Tintin {_marker}", AlbumsTitled("Tintin"));
        var series = await CreateAsync($"Séries en A {_marker}", new SearchCriterion("title", StartsWith, ["A"]), entity: EntityKind.Series);

        async Task<IEnumerable<Guid>> ListedAsync(string filters) =>
            (await _client.GetFromJsonAsync<Page<SavedSearchAdminListItem>>($"/admin/saved-searches?q={_marker}&{filters}"))!.Items.Select(s => s.Id);

        Assert.Equal([constant.Id, variable.Id], await ListedAsync("entity=Album"));
        Assert.Equal([variable.Id], await ListedAsync("parameterized=true"));
        Assert.Equal([constant.Id, series.Id], await ListedAsync("parameterized=false"));
        Assert.Equal([constant.Id], await ListedAsync("entity=Album&parameterized=false"));
    }

    [Fact]
    public async Task Detail_GivesTheCriteriaAndTheVariableConditions()
    {
        // Its criteria preload the form of a new search, with no link kept to the saved one.
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"), [TitleLocation], description: "Un titre");

        var detail = (await _client.GetFromJsonAsync<SavedSearchDetail>($"/catalog/saved-searches/{search.Id}"))!;

        Assert.Equal((search.Id, search.Content.Name, "Un titre", EntityKind.Album), (detail.Id, detail.Name, detail.Description, detail.Entity));
        AssertSameJson(AlbumsTitled(null), detail.Criteria);
        Assert.Equal([TitleLocation], detail.Variables);
    }

    [Fact]
    public async Task Replay_GivesEachVariableConditionItsValues()
    {
        var tintin = await CreateAlbumAsync($"Tintin {_marker}");
        var asterix = await CreateAlbumAsync($"Astérix {_marker}");
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"), [TitleLocation]);

        var first = await ReplayAsync<AlbumCatalogListItem>(search.Id, Values(TitleLocation, "tintin"));
        var second = await ReplayAsync<AlbumCatalogListItem>(search.Id, Values(TitleLocation, "asterix"));

        Assert.Equal([tintin.Id], first.Select(a => a.Album.Id));
        Assert.Equal([asterix.Id], second.Select(a => a.Album.Id));
    }

    [Fact]
    public async Task Replay_ComparesTwoDataAsTheAdvancedSearch_NextToItsVariables()
    {
        var withoutArticle = await CreateAlbumAsync($"Tintin {_marker}");
        await CreateAlbumAsync($"Le Lotus {_marker}");
        var criteria = new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, ["?"]),
            // The sort key moves the article of a title to its end
            // (fonctionnel/presentation/tri-et-navigation-par-initiale.md#titres-séries-et-albums).
            new SearchDataComparison("title", EqualTo, new SearchOperand("sortKey")),
        ]);
        var search = await CreateAsync(Name(), criteria, ["/conditions/0"]);

        Assert.Equal([withoutArticle.Id], (await ReplayAsync<AlbumCatalogListItem>(search.Id, Values("/conditions/0", _marker))).Select(a => a.Album.Id));
    }

    [Fact]
    public async Task Replay_ReturnsTheEntitiesOfTheSearch()
    {
        var search = await CreateAsync(Name(), new SearchCriterion("title", StartsWith, [$"Série {_marker}"]), entity: EntityKind.Series);
        var series = await PostAsync<SeriesForm>("/admin/series", new SeriesContent(
            $"Série {_marker}", null, null, null, false, false, false, null, null,
            new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null), [], [], []));

        var results = await ReplayAsync<SeriesCatalogListItem>(search.Id, null);

        Assert.Equal([(series.Id, $"Série {_marker}")], results.Select(s => (s.Id, s.Title)));
    }

    [Fact]
    public async Task Replay_ComparesADateAndTimeByItsDayInTheTimeZoneOfTheBrowser()
    {
        // The criteria hold no time zone: the same search is replayed by visitors of any of them.
        _factory.Clock.UtcNow = new DateTimeOffset(2025, 12, 31, 23, 30, 0, TimeSpan.Zero);
        AlbumForm album;
        try
        {
            album = await CreateAlbumAsync($"Album {_marker}");
        }
        finally
        {
            _factory.Clock.UtcNow = null;
        }
        var search = await CreateAsync(Name(), new SearchGroup(SearchOperator.And,
            [new SearchCriterion("title", Contains, [_marker]), new SearchCriterion("createdAt", EqualTo, ["2026-01-01"])]));

        Assert.Equal([album.Id], (await ReplayAsync<AlbumCatalogListItem>(search.Id, null, "Europe/Paris")).Select(a => a.Album.Id));
        Assert.Empty(await ReplayAsync<AlbumCatalogListItem>(search.Id, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Replay_WithAVariableConditionLeftWithoutValue_IsABusinessError(string? value)
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"), [TitleLocation]);

        var response = await _client.PostAsJsonAsync(
            $"/catalog/saved-searches/{search.Id}/results", new ReplaySavedSearchRequest(value is null ? null : Values(TitleLocation, value)));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchValueMissing);
    }

    [Fact]
    public async Task Replay_WithValuesForAConditionThatIsNotVariable_IsATechnicalError()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"), [TitleLocation]);

        var response = await _client.PostAsJsonAsync(
            $"/catalog/saved-searches/{search.Id}/results", new ReplaySavedSearchRequest(Values("/conditions/0", "Hergé")));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    [Fact]
    public async Task ChangeLog_RecordsTheDescriptionTheCriteriaAndTheVariablesOfAModification()
    {
        var search = await CreateAsync(Name(), AlbumsTitled("Tintin"));
        var content = search.Content with { Description = "Un titre", Criteria = AlbumsTitled("Astérix"), Variables = [TitleLocation] };
        (await _client.PutAsJsonAsync($"/admin/saved-searches/{search.Id}", new UpdateSavedSearchRequest(content, search.Version)))
            .EnsureSuccessStatusCode();

        var log = (await _client.GetFromJsonAsync<ChangeLogList>("/admin/change-log?pageSize=100"))!;

        var entry = log.Entries.Items.First(e => e.RecordId == search.Id);
        Assert.Equal((RecordType.SavedSearch, ChangeLogOperation.Modification, new NameLabel(search.Content.Name)),
            (entry.RecordType, entry.Operation, entry.Label));
        Assert.Equal(
            [ChangeLogAttribute.Description, ChangeLogAttribute.SearchCriteria, ChangeLogAttribute.SearchVariables],
            entry.Changes.Select(c => c.Attribute));
        Assert.Equal(new TextValue("Un titre"), entry.Changes[0].After);
        AssertSameJson(new SearchCriteriaValue(AlbumsTitled(null)), entry.Changes[1].After);
        Assert.Equal([TitleLocation], Assert.IsType<SearchVariablesValue>(entry.Changes[2].After).Variables);
    }

    private string Name() => $"Recherche {_marker} {Guid.NewGuid():N}";

    private static Dictionary<string, IReadOnlyList<string>> Values(string location, params string[] values) => new() { [location] = values };

    private static void AssertSameJson<T>(T expected, T actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected, JsonSerializerOptions.Web), JsonSerializer.Serialize(actual, JsonSerializerOptions.Web));

    private static SavedSearchContent Content(
        string name, SearchCondition criteria, IReadOnlyList<string>? variables = null, EntityKind entity = EntityKind.Album, string? description = null) =>
        new(name, description, entity, criteria, variables ?? []);

    private Task<SavedSearchForm> CreateAsync(
        string name, SearchCondition criteria, IReadOnlyList<string>? variables = null, EntityKind entity = EntityKind.Album, string? description = null) =>
        PostAsync<SavedSearchForm>("/admin/saved-searches", Content(name, criteria, variables, entity, description));

    private Task<AlbumForm> CreateAlbumAsync(string title) =>
        PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            title, null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));

    private async Task<IReadOnlyList<T>> ReplayAsync<T>(Guid id, IReadOnlyDictionary<string, IReadOnlyList<string>>? values, string? timeZone = null)
    {
        var zone = timeZone is null ? "" : $"&{AdvancedSearchQuery.TimeZoneParameter}={Uri.EscapeDataString(timeZone)}";
        var response = await _client.PostAsJsonAsync($"/catalog/saved-searches/{id}/results?pageSize=100{zone}", new ReplaySavedSearchRequest(values));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Page<T>>())!.Items;
    }

    private async Task<T> PostAsync<T>(string uri, object content)
    {
        var response = await _client.PostAsJsonAsync(uri, content);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
