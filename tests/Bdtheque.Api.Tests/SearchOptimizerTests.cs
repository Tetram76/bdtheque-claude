using System.Data.Common;
using System.Net.Http.Json;
using System.Text.Json;
using Bdtheque.Api.Search;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Entities;
using Bdtheque.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Tests;

/// <summary>
/// The optimization of criteria (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md): each rewrite
/// gives the expected form, applied until nothing changes; the variable conditions move without being compared nor removed; and
/// each form keeps the results of the criteria it rewrites while costing the database less, as its plan of execution shows.
/// </summary>
public sealed class SearchOptimizerTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ApiWebApplicationFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    // Each rewrite: the criteria of an album or of an edition, and their optimized form.
    private static readonly Dictionary<string, (EntityKind Entity, SearchCondition Criteria, SearchCondition Optimized)> Rewrites = new()
    {
        // The example of fonctionnel/recherche-avancee/recherches-enregistrees.md.
        ["OR of links « at least one » of a same link"] = (EntityKind.Album,
            Or(Editions(Text("publicationYear", LessThan, "1990")), Editions(Text("possession", Is, "InCollection"))),
            Or(Editions(Or(Text("publicationYear", LessThan, "1990"), Text("possession", Is, "InCollection"))))),
        ["AND of links « at least one » left"] = (EntityKind.Album,
            And(Editions(Text("publicationYear", LessThan, "1990")), Editions(Text("possession", Is, "InCollection"))),
            And(Editions(Text("publicationYear", LessThan, "1990")), Editions(Text("possession", Is, "InCollection")))),
        ["AND of « none » of a same link"] = (EntityKind.Album,
            And(new SearchNot(Editions(Text("publicationYear", LessThan, "1990"))), new SearchNot(Or(Editions(Text("possession", Is, "InCollection"))))),
            And(new SearchNot(Editions(Or(Text("publicationYear", LessThan, "1990"), Text("possession", Is, "InCollection")))))),
        ["AND of « none » of a link and of « none » that satisfies"] = (EntityKind.Album,
            And(new SearchNot(Editions(null)), new SearchNot(Editions(Text("publicationYear", LessThan, "1990")))),
            And(new SearchNot(Editions(null)))),
        ["conditions on a link to one record"] = (EntityKind.Album,
            And(Series(Text("title", Contains, "Tintin")), Series(Text("status", Is, "Completed"))),
            And(Series(And(Text("title", Contains, "Tintin"), Text("status", Is, "Completed"))))),
        ["link to one record designating it left"] = (EntityKind.Album,
            Or(Series(Text("record", Is, "0199c0de-0000-7000-8000-000000000001")), Series(Text("title", Contains, "Tintin"))),
            Or(Series(Text("record", Is, "0199c0de-0000-7000-8000-000000000001")), Series(Text("title", Contains, "Tintin")))),
        ["link without condition absorbed in AND"] = (EntityKind.Album,
            And(Editions(null), EditionCount(GreaterThanOrEqualTo, null, "2")),
            And(EditionCount(GreaterThanOrEqualTo, null, "2"))),
        ["link without condition absorbing in OR"] = (EntityKind.Album,
            Or(Editions(Text("publicationYear", LessThan, "1990")), Editions(null)),
            Or(Editions(null))),
        ["link without condition bounding a number admitting zero"] = (EntityKind.Album,
            And(Editions(null), EditionCount(LessThanOrEqualTo, null, "2")),
            And(EditionCount(Between, null, "1", "2"))),
        ["is and is one of joined in OR"] = (EntityKind.Album,
            Or(Text("rating", Is, "Good"), Text("rating", IsOneOf, "Poor", "Average")),
            Or(Text("rating", IsOneOf, "Good", "Poor", "Average"))),
        ["is not and is none of joined in AND"] = (EntityKind.Album,
            And(Text("rating", IsNot, "Good"), Text("rating", IsNoneOf, "Poor")),
            And(Text("rating", IsNoneOf, "Good", "Poor"))),
        // A boolean has neither « is one of » nor « is none of » (fonctionnel/recherche-avancee/comparaisons.md): no single
        // comparison joins its two values.
        ["two values of a boolean left in OR"] = (EntityKind.Album,
            Or(Text("specialIssue", Is, "true"), Text("specialIssue", Is, "false")),
            Or(Text("specialIssue", Is, "true"), Text("specialIssue", Is, "false"))),
        ["two values of a boolean left in AND"] = (EntityKind.Album,
            And(Text("specialIssue", IsNot, "true"), Text("specialIssue", IsNot, "false")),
            And(Text("specialIssue", IsNot, "true"), Text("specialIssue", IsNot, "false"))),
        ["is implying is not in AND"] = (EntityKind.Album,
            And(Text("rating", IsNot, "Poor"), Text("rating", Is, "Good")),
            And(Text("rating", Is, "Good"))),
        ["is set beside a comparison in AND"] = (EntityKind.Album,
            And(Text("volumeNumber", IsSet), Text("volumeNumber", GreaterThan, "3")),
            And(Text("volumeNumber", GreaterThan, "3"))),
        ["is set beside a comparison in OR"] = (EntityKind.Album,
            Or(Text("volumeNumber", GreaterThan, "3"), Text("volumeNumber", IsSet)),
            Or(Text("volumeNumber", IsSet))),
        ["texts containing one another in AND"] = (EntityKind.Album,
            And(Text("title", Contains, "pirate"), Text("title", Contains, "Pirates")),
            And(Text("title", Contains, "Pirates"))),
        ["texts containing one another in OR"] = (EntityKind.Album,
            Or(Text("title", Contains, "pirate"), Text("title", StartsWith, "Pirates")),
            Or(Text("title", Contains, "pirate"))),
        ["texts compared respecting case left"] = (EntityKind.Album,
            And(Text("title", Contains, "pirate"), new SearchCriterion("title", Contains, ["Pirates"], MatchCaseAndAccents: true)),
            And(Text("title", Contains, "pirate"), new SearchCriterion("title", Contains, ["Pirates"], MatchCaseAndAccents: true))),
        ["text splitting a ligature left"] = (EntityKind.Album,
            And(Text("title", Contains, "coeur"), Text("title", Contains, "co")),
            And(Text("title", Contains, "coeur"), Text("title", Contains, "co"))),
        ["lower and upper bounds in AND"] = (EntityKind.Album,
            And(Text("volumeNumber", GreaterThanOrEqualTo, "3"), Text("volumeNumber", LessThan, "8")),
            And(Text("volumeNumber", Between, "3", "7"))),
        ["intervals touching in OR"] = (EntityKind.Album,
            Or(Text("volumeNumber", Between, "1", "5"), Text("volumeNumber", Between, "6", "9")),
            Or(Text("volumeNumber", Between, "1", "9"))),
        ["intervals apart in OR left"] = (EntityKind.Album,
            Or(Text("volumeNumber", Between, "1", "5"), Text("volumeNumber", Between, "8", "9")),
            Or(Text("volumeNumber", Between, "1", "5"), Text("volumeNumber", Between, "8", "9"))),
        ["comparison implied in AND"] = (EntityKind.Album,
            And(Text("volumeNumber", GreaterThan, "1990"), Text("volumeNumber", GreaterThan, "1995")),
            And(Text("volumeNumber", GreaterThan, "1995"))),
        ["days bounded in AND"] = (EntityKind.Edition,
            And(Text("acquisitionDate", GreaterThan, "1990"), Text("acquisitionDate", LessThan, "2000-03")),
            // Both bounds at one precision, as the screen writes them.
            And(Text("acquisitionDate", Between, "1991-01", "2000-02"))),
        ["days touching in OR"] = (EntityKind.Edition,
            Or(Text("acquisitionDate", Between, "1990", "1995-06"), Text("acquisitionDate", Between, "1995-07", "2000")),
            Or(Text("acquisitionDate", Between, "1990", "2000"))),
        ["years touching in OR"] = (EntityKind.Edition,
            Or(Text("publicationYear", EqualTo, "1990"), Text("publicationYear", EqualTo, "1991")),
            Or(Text("publicationYear", Between, "1990", "1991"))),
        // Known to the year or to the month, a date of 1995 is in neither, but in their union.
        ["dates of a month or of a year overlapping in OR left"] = (EntityKind.Album,
            Or(Text("firstPublicationDate", Between, "1990", "1995-06"), Text("firstPublicationDate", Between, "1995-03", "2000")),
            Or(Text("firstPublicationDate", Between, "1990", "1995-06"), Text("firstPublicationDate", Between, "1995-03", "2000"))),
        // « Not between » bounds the wrong way round: a date of 1995 known to the year is neither before October 1995 nor after
        // March 1995, so not retained, though every day is.
        ["dates of a month or of a year not between bounds the wrong way round left"] = (EntityKind.Album,
            And(Text("firstPublicationDate", NotBetween, "1995-10", "1995-03"), Text("firstPublicationDate", EqualTo, "1995")),
            And(Text("firstPublicationDate", NotBetween, "1995-10", "1995-03"), Text("firstPublicationDate", EqualTo, "1995"))),
        // A year is neither before October 1995 nor after March 1995 for 1995 alone, which « is 1995 » therefore never implies.
        ["years not between bounds of months the wrong way round left"] = (EntityKind.Edition,
            And(Text("publicationYear", NotBetween, "1995-10", "1995-03"), Text("publicationYear", EqualTo, "1995")),
            And(Text("publicationYear", NotBetween, "1995-10", "1995-03"), Text("publicationYear", EqualTo, "1995"))),
        ["dates of a month or of a year bounded in AND"] = (EntityKind.Album,
            And(Text("firstPublicationDate", GreaterThanOrEqualTo, "1990-04"), Text("firstPublicationDate", LessThanOrEqualTo, "1995")),
            And(Text("firstPublicationDate", Between, "1990-04", "1995-12"))),
        ["numbers of related records bounded in AND"] = (EntityKind.Album,
            And(EditionCount(GreaterThanOrEqualTo, Old, "2"), EditionCount(LessThanOrEqualTo, Old, "5")),
            And(EditionCount(Between, Old, "2", "5"))),
        ["numbers of related records saying « at least one » in OR"] = (EntityKind.Album,
            Or(EditionCount(GreaterThanOrEqualTo, Old, "2"), EditionCount(EqualTo, Old, "1")),
            Or(Editions(Old))),
        ["number of related records implying « at least one » in AND"] = (EntityKind.Album,
            And(Editions(Old), EditionCount(GreaterThan, Old, "2")),
            And(EditionCount(GreaterThan, Old, "2"))),
        // A block of the screen whose numbers come down to one: its link alone, as the screen writes a block of one number, never
        // a group of one condition the screen would present as a group (validation fonctionnelle de #752).
        ["block of numbers reduced to one number"] = (EntityKind.Album,
            And(Or(EditionCount(GreaterThanOrEqualTo, null, "2"), EditionCount(EqualTo, null, "3"))),
            And(EditionCount(GreaterThanOrEqualTo, null, "2"))),
        ["block of numbers reduced to « at least one »"] = (EntityKind.Album,
            And(Text("title", Contains, "Tintin"), Or(EditionCount(GreaterThanOrEqualTo, Old, "2"), EditionCount(EqualTo, Old, "1"))),
            And(Text("title", Contains, "Tintin"), Editions(Old))),
        // A group nested that is no group: replaced by its single condition, or spliced into a group of its operator, its
        // conditions then compared with those of that group (validation fonctionnelle de #752).
        ["group of a single condition replaced by it"] = (EntityKind.Edition,
            And(Text("publicationYear", EqualTo, "1930"), Or(Text("publicationYear", EqualTo, "1924"), And(Text("publicationYear", EqualTo, "1950")))),
            And(Text("publicationYear", EqualTo, "1930"), Or(Text("publicationYear", EqualTo, "1924"), Text("publicationYear", EqualTo, "1950")))),
        ["group of a single condition hiding a rewrite"] = (EntityKind.Edition,
            Or(Text("publicationYear", EqualTo, "1924"), And(Text("publicationYear", EqualTo, "1925"))),
            Or(Text("publicationYear", Between, "1924", "1925"))),
        ["group of the operator of its own group spliced"] = (EntityKind.Album,
            And(Text("title", Contains, "pirate"), And(Text("title", Contains, "Pirates"), Text("volumeNumber", GreaterThan, "3"))),
            And(Text("title", Contains, "Pirates"), Text("volumeNumber", GreaterThan, "3"))),
        // Every rewrite applies at every depth, a rewrite deep in the tree allowing another above it (décision de l'utilisateur,
        // validation fonctionnelle de #752): groups nested, under a NOT, in the conditions of a link.
        ["rewrites at every depth of groups"] = (EntityKind.Edition,
            And(Text("publicationYear", EqualTo, "1930"),
                Or(Text("publicationYear", EqualTo, "1924"), And(Or(Text("publicationYear", EqualTo, "1925"), And(Text("publicationYear", EqualTo, "1926")))))),
            And(Text("publicationYear", EqualTo, "1930"), Text("publicationYear", Between, "1924", "1926"))),
        ["rewrites under a NOT"] = (EntityKind.Album,
            And(new SearchNot(Or(Text("title", Contains, "pirate"), And(Text("title", Contains, "Pirates"))))),
            And(new SearchNot(Or(Text("title", Contains, "pirate"))))),
        ["rewrites in the conditions of a link"] = (EntityKind.Album,
            And(Editions(And(Text("publicationYear", LessThan, "1990"), And(Text("publicationYear", LessThan, "1985"))))),
            And(Editions(And(Text("publicationYear", LessThan, "1985"))))),
        ["block of numbers never spliced"] = (EntityKind.Album,
            Or(Text("title", Contains, "Tintin"), Or(EditionCount(EqualTo, null, "2"), EditionCount(EqualTo, null, "5"))),
            Or(Text("title", Contains, "Tintin"), Or(EditionCount(EqualTo, null, "2"), EditionCount(EqualTo, null, "5")))),
        ["group of one block replaced by the block"] = (EntityKind.Album,
            And(Or(EditionCount(GreaterThanOrEqualTo, null, "2"))),
            And(EditionCount(GreaterThanOrEqualTo, null, "2"))),
        ["numbers of related records covering every number left"] = (EntityKind.Album,
            Or(EditionCount(LessThanOrEqualTo, Old, "2"), EditionCount(GreaterThanOrEqualTo, Old, "2")),
            Or(EditionCount(LessThanOrEqualTo, Old, "2"), EditionCount(GreaterThanOrEqualTo, Old, "2"))),
        ["duplicates"] = (EntityKind.Album,
            And(Editions(Old), Text("title", Contains, "Tintin"), Editions(Old)),
            And(Editions(Old), Text("title", Contains, "Tintin"))),
        ["a rewrite allowing another"] = (EntityKind.Album,
            Or(Editions(Text("publicationYear", LessThan, "1990")), Editions(Text("possession", Is, "InCollection")),
                Editions(Text("publicationYear", LessThan, "1985"))),
            Or(Editions(Or(Text("publicationYear", LessThan, "1990"), Text("possession", Is, "InCollection"))))),
        ["a value still missing left"] = (EntityKind.Album,
            Or(Text("rating", Is, "Good"), new SearchCriterion("rating", IsOneOf, [])),
            Or(Text("rating", Is, "Good"), new SearchCriterion("rating", IsOneOf, []))),
        ["NOT of a comparison never turned into its contrary"] = (EntityKind.Album,
            And(new SearchNot(Text("volumeNumber", EqualTo, "3")), Text("volumeNumber", NotEqualTo, "4")),
            And(new SearchNot(Text("volumeNumber", EqualTo, "3")), Text("volumeNumber", NotEqualTo, "4"))),
    };

    public static TheoryData<string> RewriteNames => [.. Rewrites.Keys];

    [Theory]
    [MemberData(nameof(RewriteNames))]
    public void Criteria_AreRewritten(string name)
    {
        var (entity, criteria, optimized) = Rewrites[name];

        Assert.Equal(JsonOf(optimized), JsonOf(SearchOptimizer.Optimize(AdvancedSearchSchema.Of(entity), criteria, new HashSet<object>())));
    }

    // Two links « a number » whose conditions hold a variable condition are no block of numbers: a variable condition is the same
    // as no other (decision of the user), so their group, of the operator of its own, is spliced into it as any other.
    [Fact]
    public void LinksCountingWithVariableConditions_AreNoBlockOfNumbers()
    {
        var two = EditionCount(EqualTo, And(Text("publicationYear", EqualTo, "1990")), "2");
        var three = EditionCount(EqualTo, And(Text("publicationYear", EqualTo, "1990")), "3");
        var variables = new HashSet<object>(ReferenceEqualityComparer.Instance)
        {
            ((SearchGroup)two.Condition!).Conditions[0], ((SearchGroup)three.Condition!).Conditions[0],
        };

        var optimized = SearchOptimizer.Optimize(AdvancedSearchSchema.Of(EntityKind.Album), Or(Text("title", Contains, "Tintin"), Or(two, three)), variables);

        Assert.Equal(JsonOf(Or(Text("title", Contains, "Tintin"), two, three)), JsonOf(optimized));
    }

    [Fact]
    public async Task Endpoint_MovesTheVariableConditions_WithoutMergingThem()
    {
        var request = new OptimizeSearchRequest(
            EntityKind.Album,
            Or(Editions(Text("publicationYear", LessThan, "1990")), Text("rating", Is, "Good"), Text("rating", Is, "Poor"),
                Editions(Text("publicationYear", LessThan, "1985"))),
            ["/conditions/0/condition", "/conditions/1"]);

        var response = await _client.PostAsJsonAsync("/catalog/search/optimize", request);

        response.EnsureSuccessStatusCode();
        var optimized = (await response.Content.ReadFromJsonAsync<OptimizedSearch>())!;
        // The year variable moves into the link merged, never compared to the other year; « is Good », variable, never joined.
        Assert.Equal(
            JsonOf(Or(Editions(Or(Text("publicationYear", LessThan, "1990"), Text("publicationYear", LessThan, "1985"))), Text("rating", Is, "Good"),
                Text("rating", Is, "Poor"))),
            JsonOf(optimized.Criteria));
        Assert.Equal(["/conditions/0/condition/conditions/0", "/conditions/1"], optimized.Variables);
    }

    [Fact]
    public async Task Endpoint_RefusesAPointerDesignatingNothing()
    {
        var response = await _client.PostAsJsonAsync(
            "/catalog/search/optimize", new OptimizeSearchRequest(EntityKind.Album, Text("rating", Is, "Good"), ["/conditions/3"]));

        // Technical: the screen builds the pointers from the criteria it sends.
        await ProblemAssert.IsProblemAsync(response, System.Net.HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    // The rewrites whose query PostgreSQL plans at the same cost: comparisons of a same data it evaluates as cheaply one way or
    // the other, conditions on a link to one record through a navigation, which EF Core already joins once, and « between » of a
    // number of related records, which it counts once for each bound.
    private static readonly HashSet<string> SameQueryOnPaper =
    [
        "is and is one of joined in OR", "is not and is none of joined in AND", "lower and upper bounds in AND", "conditions on a link to one record",
        "numbers of related records bounded in AND",
    ];

    // The rewrites that change the query, on records of each case: the same results, at a cost the planner never estimates
    // higher, and lower wherever a subquery or a comparison goes.
    public static TheoryData<string> PlannedNames =>
    [
        "OR of links « at least one » of a same link", "AND of « none » of a same link", "conditions on a link to one record",
        "link without condition absorbed in AND", "is and is one of joined in OR", "is not and is none of joined in AND",
        "texts containing one another in AND", "lower and upper bounds in AND", "intervals touching in OR",
        "numbers of related records bounded in AND", "numbers of related records saying « at least one » in OR", "duplicates",
        "a rewrite allowing another",
    ];

    [Theory]
    [MemberData(nameof(PlannedNames))]
    public async Task Rewrite_KeepsTheResults_NeverAtAHigherCost(string name)
    {
        var (entity, criteria, optimized) = Rewrites[name];
        Assert.Equal(EntityKind.Album, entity);
        var albums = await SeedAsync();
        var mine = Text("title", Contains, _marker);

        var found = await AlbumIdsAsync(And(mine, criteria));

        Assert.Equal(found.Order(), (await AlbumIdsAsync(And(mine, optimized))).Order());
        Assert.Contains(found, albums.Contains);
        await GatherStatisticsAsync();
        var (cost, original) = (await CostAsync(optimized), await CostAsync(criteria));
        Assert.True(SameQueryOnPaper.Contains(name) ? cost <= original : cost < original, $"{name}: {cost} / {original}");
    }

    // Editions published before 1990.
    private static readonly SearchCriterion Old = Text("publicationYear", LessThan, "1990");

    // Albums of every case: with and without series, volumes, ratings, editions of several years.
    private async Task<IReadOnlyList<Guid>> SeedAsync()
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Éditeur {_marker}", null, []));
        var series = await PostAsync<SeriesForm>(
            "/admin/series",
            new SeriesContent($"Tintin {_marker}", null, SeriesStatus.Completed, null, false, false, false, null, null,
                new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null), [], [], []));
        var albums = new List<Guid>();
        var cases = new (string Title, Guid? Series, int? Volume, AlbumRating? Rating, int[] Years)[]
        {
            ("Les Pirates", series.Id, 1, AlbumRating.Good, [1980, 1986, 1995]),
            ("Le pirate", null, 4, AlbumRating.Poor, [1992]),
            ("Le Lotus", series.Id, 7, AlbumRating.Average, []),
            ("Tintin au Tibet", null, null, null, [1960, 1970]),
            ("Coke en stock", series.Id, 9, AlbumRating.VeryGood, [1958, 1989, 1990, 2001, 2010]),
        };
        foreach (var (title, seriesId, volume, rating, years) in cases)
        {
            var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
                $"{title} {_marker}", null, seriesId, AlbumType.Regular, false, volume, null, null, null, null, null, null, rating, [], [], []));
            albums.Add(album.Id);
            foreach (var (year, index) in years.Select((y, i) => (y, i)))
            {
                var version = (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{album.Id}"))!.Version;
                await PostAsync<EditionForm>(
                    $"/admin/albums/{album.Id}/editions",
                    new CreateEditionRequest(
                        new EditionContent(
                            publisher.Id, null, year, null, null, null, null, null, null, null, false, true, null, AcquisitionMode.Gift, false,
                            index % 2 == 0 ? new DateOnly(2020, 1, 1) : null, null, null, false, null, null, null, null),
                        version));
            }
        }
        return albums;
    }

    private async Task<IReadOnlyList<Guid>> AlbumIdsAsync(SearchCondition criteria)
    {
        var response = await _client.PostAsJsonAsync("/catalog/search/albums?pageSize=100", new AdvancedSearchRequest(criteria));
        response.EnsureSuccessStatusCode();
        return [.. (await response.Content.ReadFromJsonAsync<Page<AlbumCatalogListItem>>())!.Items.Select(a => a.Album.Id)];
    }

    // The planner estimates a cost from the statistics of the tables: gathered here, the records once saved, they are the same for
    // every cost compared. PostgreSQL otherwise gathers them by itself at any time, between two costs included.
    private async Task GatherStatisticsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BdthequeDbContext>().Database.ExecuteSqlRawAsync("ANALYZE");
    }

    // The total cost PostgreSQL estimates for the albums the criteria retain, from its plan of execution: their condition alone.
    // Neither navigation included, whose split query sorts the albums found, at a cost that grows with the number of them the
    // planner estimates, which the statistics of the shared database make vary, and which a same condition, written otherwise,
    // changes (two lists joined in one, estimated to retain more albums than their OR, whose estimate deducts what they share).
    private async Task<double> CostAsync(SearchCondition criteria)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        var condition = SearchTranslator.Translate<Album>(AdvancedSearchSchema.Of(EntityKind.Album), criteria, new SearchScope(context, 0, TimeZoneInfo.Utc));
        await using DbCommand command = context.Albums.AsNoTracking().IgnoreAutoIncludes().Where(condition).Select(a => a.Id).CreateDbCommand();
        command.CommandText = $"EXPLAIN (FORMAT JSON) {command.CommandText}";
        await context.Database.OpenConnectionAsync();
        try
        {
            using var plan = JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
            return plan.RootElement[0].GetProperty("Plan").GetProperty("Total Cost").GetDouble();
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private async Task<TForm> PostAsync<TForm>(string uri, object request)
    {
        var response = await _client.PostAsJsonAsync(uri, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }

    private static string JsonOf(SearchCondition condition) => JsonSerializer.Serialize(condition, Json);

    private static SearchCriterion Text(string field, SearchComparison comparison, params string[] values) =>
        new(field, comparison, values.Length == 0 ? null : values);

    private static SearchGroup And(params SearchCondition[] conditions) => new(SearchOperator.And, conditions);

    private static SearchGroup Or(params SearchCondition[] conditions) => new(SearchOperator.Or, conditions);

    private static SearchLink Editions(SearchCondition? condition) => new("editions", condition, new SearchQuantifier(SearchQuantifierKind.Any));

    private static SearchLink EditionCount(SearchComparison comparison, SearchCondition? condition, params string[] values) =>
        new("editions", condition, new SearchQuantifier(SearchQuantifierKind.Count, comparison, values));

    private static SearchLink Series(SearchCondition condition) => new("series", condition);
}
