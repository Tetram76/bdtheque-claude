using System.Net;
using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Common;
using SkiaSharp;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Tests;

/// <summary>
/// The advanced search of the consultation (<c>/catalog/search/…</c>): criteria on the data of each entity,
/// links to related records, combinations, and the description of what can be queried.
/// </summary>
/// <remarks>
/// The search covers the whole base, shared by the tests of the class: each test names its records with a
/// marker of its own, and narrows every search to it.
/// </remarks>
public sealed class AdvancedSearchTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private static readonly SeriesEditionTemplate NoTemplate = new(null, null, null, null, null, null, null, null, null);

    private readonly ApiWebApplicationFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task Schema_LeavesOutTheMediaReferenceOfAVisual()
    {
        // A technical datum, meaningless to the user (fonctionnel/recherche-avancee/donnees-interrogees.md).
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        var visual = schema.Entities.Single(e => e.Entity == EntityKind.EditionVisual);
        Assert.Equal(["createdAt", "displayOrder", "modifiedAt", "record", "type"], visual.Fields.Select(f => f.Key).Order());
    }

    [Fact]
    public async Task Schema_DescribesEveryEntityWithItsDataAndLinks()
    {
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        // Every entity but the saved searches themselves (fonctionnel/recherche-avancee/entites-recherchees.md).
        Assert.Equal(
            Enum.GetValues<EntityKind>().Where(k => k != EntityKind.SavedSearch).Order(), schema.Entities.Select(e => e.Entity).Order());
        foreach (var entity in schema.Entities)
        {
            Assert.Equal(entity.Fields.Count, entity.Fields.Select(f => f.Key).Distinct().Count());
            Assert.Equal(entity.Links.Count, entity.Links.Select(l => l.Key).Distinct().Count());
            Assert.Contains(entity.Fields, f => f is { Key: "record", Type: SearchDataType.Record } && f.Record == entity.Entity);
            Assert.Contains(entity.Fields, f => f is { Key: "createdAt", Type: SearchDataType.Date });
            Assert.Contains(entity.Fields, f => f is { Key: "modifiedAt", Type: SearchDataType.Date });
            foreach (var field in entity.Fields)
            {
                Assert.Equal(field.IsOptional, field.Comparisons.Contains(IsSet));
                Assert.Equal(field.IsOptional, field.Comparisons.Contains(IsNotSet));
                Assert.Equal(field.Type == SearchDataType.Enumeration, field.Members is { Count: > 0 });
                Assert.Equal(field.Type == SearchDataType.Date, field.DatePrecision is not null);
                // A boolean has two values: "is one of" or "is none of" them would only say whether it is set.
                if (field.Type == SearchDataType.Boolean)
                    Assert.Equal(field.IsOptional ? [Is, IsNot, IsSet, IsNotSet] : [Is, IsNot], field.Comparisons);
            }
        }

        var album = schema.Entities.Single(e => e.Entity == EntityKind.Album);
        var rating = album.Fields.Single(f => f.Key == "rating");
        Assert.Equal(
            new SearchFieldDescription("rating", SearchDataType.Enumeration, true, [Is, IsNot, IsOneOf, IsNoneOf, IsSet, IsNotSet], [Is, IsNot], null,
                nameof(AlbumRating), Enum.GetNames<AlbumRating>()),
            rating with { Comparisons = [.. rating.Comparisons], Members = [.. rating.Members!] },
            new RecordComparer());
        Assert.Contains(new SearchLinkDescription("editions", EntityKind.Edition, true, Reverse: "album"), album.Links);
        Assert.Contains(new SearchLinkDescription("series", EntityKind.Series, false, IsOptional: true, Reverse: "albums"), album.Links);
        var edition = schema.Entities.Single(e => e.Entity == EntityKind.Edition);
        // An edition always has its album: whether it is set says nothing (fonctionnel/recherche-avancee/liens-entre-entites.md).
        Assert.Contains(edition.Links, l => l is { Key: "album", Target: EntityKind.Album, IsMultiple: false, IsOptional: false });
        // Its states, named as wherever the possession of an album is presented (fonctionnel/regles-metier/appartenance-a-la-collection.md).
        var albumPossession = album.Fields.Single(f => f.Key == "possession");
        Assert.Equal(
            new SearchFieldDescription("possession", SearchDataType.Enumeration, false, [Is, IsNot, IsOneOf, IsNoneOf], [Is, IsNot], null,
                nameof(AlbumCollectionState), Enum.GetNames<AlbumCollectionState>()),
            albumPossession with { Comparisons = [.. albumPossession.Comparisons], Members = [.. albumPossession.Members!] },
            new RecordComparer());
        var editionPossession = edition.Fields.Single(f => f.Key == "possession");
        Assert.Equal(nameof(EditionCollectionState), editionPossession.Enumeration);
        Assert.Equal(Enum.GetNames<EditionCollectionState>(), editionPossession.Members);
        var acquisitionPrice = edition.Fields.Single(f => f.Key == "acquisitionPrice");
        Assert.Equal([IsSet, IsNotSet], acquisitionPrice.Comparisons);
        Assert.Empty(acquisitionPrice.DataComparisons);
    }

    /// <summary>
    /// Each link names its reverse, which names it back and leads back to its entity, where the model has one: only the genres and
    /// universes an album is attached to through its series too have none, the albums of a genre or a universe being those attached
    /// by themselves (visuel/recherche-avancee/recherche-avancee.md, menu de la donnée).
    /// </summary>
    [Fact]
    public async Task Schema_DescribesTheReverseOfEachLink()
    {
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        var withoutReverse = new List<string>();
        foreach (var entity in schema.Entities)
        {
            foreach (var link in entity.Links)
            {
                if (link.Reverse is null)
                {
                    withoutReverse.Add($"{entity.Entity}.{link.Key}");
                    continue;
                }

                var reverse = schema.Entities.Single(e => e.Entity == link.Target).Links.Single(l => l.Key == link.Reverse);
                Assert.Equal((entity.Entity, link.Key), (reverse.Target, reverse.Reverse));
            }
        }

        Assert.Equal(["Album.genres", "Album.universes"], withoutReverse);
    }

    /// <summary>
    /// The links to a single record never set on a record reached through a link, which the constraints of the purchase intents rule
    /// out (modele-metier/intention-d-acquisition.md): the intent on an album targets no edition, that on an edition no album, and an
    /// album with an edition is targeted by no intent on itself.
    /// </summary>
    [Fact]
    public async Task Schema_DescribesTheLinkedRecordsNeverSetThroughALink()
    {
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        var unset = schema.Entities
            .SelectMany(e => e.Links.Where(l => l.Unset is not null).Select(l => $"{e.Entity}.{l.Key}:{string.Join(',', l.Unset!)}"))
            .Order();
        Assert.Equal(["Album.purchaseIntent:edition", "Edition.album:purchaseIntent", "Edition.purchaseIntent:album"], unset);
        foreach (var link in schema.Entities.SelectMany(e => e.Links).Where(l => l.Unset is not null))
        {
            var target = schema.Entities.Single(e => e.Entity == link.Target);
            Assert.All(link.Unset!, key => Assert.Contains(target.Links, l => l.Key == key && !l.IsMultiple));
        }
    }

    /// <summary>
    /// To another data, a data is compared by the comparisons of its type that need a single value: neither
    /// "between", nor "is one of", nor "is set".
    /// </summary>
    [Fact]
    public async Task Schema_DescribesTheComparisonsOfEachDataToAnother()
    {
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        foreach (var field in schema.Entities.SelectMany(e => e.Fields))
        {
            SearchComparison[] expected = field.Type switch
            {
                SearchDataType.Text => [Contains, DoesNotContain, StartsWith, EqualTo, NotEqualTo],
                SearchDataType.Number or SearchDataType.Date => [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo],
                SearchDataType.Boolean or SearchDataType.Enumeration or SearchDataType.Record => [Is, IsNot],
                _ => [],
            };
            Assert.Equal(expected, field.DataComparisons);
        }
    }

    /// <summary>
    /// Every data of every entity, with every comparison it allows, and every link with every quantifier,
    /// is translated into a query PostgreSQL runs.
    /// </summary>
    [Fact]
    public async Task EveryDataAndLink_IsTranslatedIntoAQuery()
    {
        var schema = (await _client.GetFromJsonAsync<SearchSchema>("/catalog/search/schema"))!;

        foreach (var entity in schema.Entities)
        {
            foreach (var field in entity.Fields)
            {
                foreach (var comparison in field.Comparisons)
                {
                    var criterion = new SearchCriterion(field.Key, comparison, SampleValues(field, comparison));
                    var response = await PostSearchAsync(entity.Entity, criterion);
                    Assert.True(response.IsSuccessStatusCode, $"{entity.Entity}.{field.Key} {comparison}: {response.StatusCode}");
                }

                foreach (var comparison in field.DataComparisons)
                {
                    var precision = field.Type == SearchDataType.Date ? SearchDatePrecision.Day : (SearchDatePrecision?)null;
                    var response = await PostSearchAsync(entity.Entity, Data(field.Key, comparison, new SearchOperand(field.Key), precision));
                    Assert.True(response.IsSuccessStatusCode, $"{entity.Entity}.{field.Key} {comparison} {field.Key}: {response.StatusCode}");
                }
            }

            foreach (var link in entity.Links)
            {
                SearchQuantifier?[] quantifiers = link.IsMultiple
                    ? [new(SearchQuantifierKind.Any), new(SearchQuantifierKind.Count, GreaterThan, ["1"])]
                    : [null];
                foreach (var quantifier in quantifiers)
                {
                    var response = await PostSearchAsync(entity.Entity, new SearchLink(link.Key, new SearchCriterion("createdAt", LessThan, ["9999"]), quantifier));
                    Assert.True(response.IsSuccessStatusCode, $"{entity.Entity}.{link.Key} {quantifier?.Kind}: {response.StatusCode}");
                }
            }
        }
    }

    [Fact]
    public async Task Text_IsComparedIgnoringCaseAndAccentsUnlessTheCriterionAsksOtherwise()
    {
        var epee = await CreateAlbumAsync($"L'Épée {_marker}");
        var lower = await CreateAlbumAsync($"l'epee {_marker}");
        var other = await CreateAlbumAsync($"Le Sabre {_marker}");

        AssertIds([epee.Id, lower.Id], await AlbumIdsAsync(Text("title", Contains, $"EPEE {_marker}")));
        AssertIds([epee.Id], await AlbumIdsAsync(new SearchCriterion("title", Contains, [$"Épée {_marker}"], MatchCaseAndAccents: true)));
        AssertIds([epee.Id, lower.Id], await AlbumIdsAsync(Text("title", StartsWith, "l'EPÉE")));
        AssertIds([lower.Id], await AlbumIdsAsync(new SearchCriterion("title", EqualTo, [$"l'epee {_marker}"], MatchCaseAndAccents: true)));
        AssertIds([epee.Id, lower.Id], await AlbumIdsAsync(Text("title", EqualTo, $"L'EPEE {_marker}")));
        AssertIds([other.Id], await AlbumIdsAsync(Text("title", DoesNotContain, "epee")));
        AssertIds([other.Id], await AlbumIdsAsync(Text("title", NotEqualTo, $"l'épée {_marker}")));
    }

    [Fact]
    public async Task Text_OfANameUniqueRegardlessOfCaseAndAccents_IsComparedWithThemWhenTheCriterionAsks()
    {
        // A label is stored under the case- and accent-insensitive collation of its uniqueness: the comparison does not rely on it.
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Épopée {_marker}"));
        async Task<IEnumerable<Guid>> GenreIdsAsync(SearchCondition criteria) =>
            Ids(await SearchAsync<GenreListItem>(EntityKind.Genre, And(Text("label", Contains, _marker), criteria)));

        AssertIds([genre.Id], await GenreIdsAsync(Text("label", EqualTo, $"EPOPEE {_marker}")));
        Assert.Empty(await GenreIdsAsync(new SearchCriterion("label", EqualTo, [$"EPOPEE {_marker}"], MatchCaseAndAccents: true)));
        Assert.Empty(await GenreIdsAsync(new SearchCriterion("label", StartsWith, ["epopee"], MatchCaseAndAccents: true)));
        AssertIds([genre.Id], await GenreIdsAsync(new SearchCriterion("label", Contains, [$"Épopée {_marker}"], MatchCaseAndAccents: true)));
        AssertIds([genre.Id], await GenreIdsAsync(new SearchDataComparison("label", StartsWith, new SearchOperand("label"), MatchCaseAndAccents: true)));
    }

    // choix-implementation/api/recherche.md: a text pasted from an office application writes an apostrophe, a space or a hyphen
    // in one of its typographic variants, on either side, whether case and accents are matched or not.
    [Fact]
    public async Task Text_TreatsTheTypographicVariantsOfACharacterAsTheSame()
    {
        var typographic = await CreateAlbumAsync($"L\u2019Épée\u00A0de\u2011feu {_marker}");
        var plain = await CreateAlbumAsync($"L'Aube rouge-sang {_marker}");
        var series = await CreateSeriesAsync($"L'Épée de-feu {_marker}");
        var inSeries = await CreateAlbumAsync($"L\u2019Épée de\u2013feu {_marker}", series.Id);

        AssertIds([typographic.Id, inSeries.Id], await AlbumIdsAsync(Text("title", Contains, "l'epee de-feu")));
        AssertIds([plain.Id], await AlbumIdsAsync(new SearchCriterion("title", EqualTo, [$"L\u2018Aube\u202Frouge\u2014sang {_marker}"], MatchCaseAndAccents: true)));
        AssertIds([typographic.Id, inSeries.Id], await AlbumIdsAsync(new SearchCriterion("title", StartsWith, ["L'Épée de-feu"], MatchCaseAndAccents: true)));
        Assert.Empty(await AlbumIdsAsync(new SearchCriterion("title", StartsWith, ["l'épée de-feu"], MatchCaseAndAccents: true)));
        AssertIds([inSeries.Id], await AlbumIdsAsync(Data("title", EqualTo, new SearchOperand("title", ["series"]))));

        // A label is stored under the case- and accent-insensitive collation of its uniqueness.
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Cape et d\u2019épée {_marker}"));
        AssertIds([genre.Id], Ids(await SearchAsync<GenreListItem>(EntityKind.Genre, Text("label", EqualTo, $"cape et d'epee {_marker}"))));
        AssertIds(
            [genre.Id],
            Ids(await SearchAsync<GenreListItem>(EntityKind.Genre, new SearchCriterion("label", Contains, [$"d'épée {_marker}"], MatchCaseAndAccents: true))));
    }

    [Fact]
    public async Task Text_LooksForTheWildcardsOfLikeAsTheyAre()
    {
        var percent = await CreateAlbumAsync($"{_marker} 100%");
        await CreateAlbumAsync($"{_marker} 1000");

        AssertIds([percent.Id], await AlbumIdsAsync(Text("title", Contains, "100%")));
    }

    [Fact]
    public async Task AbsentData_SatisfiesNoComparisonButIsNotSet_WhereasNotKeepsWhatTheCriterionDoesNotEstablish()
    {
        var good = await CreateAlbumAsync($"Bon {_marker}", rating: AlbumRating.Good);
        var poor = await CreateAlbumAsync($"Mauvais {_marker}", rating: AlbumRating.Poor);
        var unrated = await CreateAlbumAsync($"Sans note {_marker}");

        AssertIds([poor.Id], await AlbumIdsAsync(Text("rating", IsNot, "Good")));
        AssertIds([poor.Id, unrated.Id], await AlbumIdsAsync(new SearchNot(Text("rating", Is, "Good"))));
        AssertIds([unrated.Id], await AlbumIdsAsync(new SearchCriterion("rating", IsNotSet)));
        AssertIds([good.Id, poor.Id], await AlbumIdsAsync(Text("rating", IsOneOf, "Good", "Poor")));
        AssertIds([good.Id], await AlbumIdsAsync(Text("rating", IsNoneOf, "Poor", "VeryPoor")));
        AssertIds([good.Id, poor.Id], await AlbumIdsAsync(Text("rating", IsSet)));
    }

    /// <summary>
    /// The values of "is one of" form a single parameter, whatever their number: one parameter per value
    /// would exceed the 65,535 parameters PostgreSQL accepts in a query.
    /// </summary>
    [Fact]
    public async Task IsOneOf_SendsItsValuesAsASingleParameter()
    {
        var album = await CreateAlbumAsync($"Album {_marker}");
        var values = Enumerable.Range(0, 70_000).Select(_ => Guid.NewGuid().ToString()).Append(album.Id.ToString()).ToArray();

        AssertIds([album.Id], await AlbumIdsAsync(Text("record", IsOneOf, values)));
    }

    [Fact]
    public async Task PartialDate_SatisfiesACriterionOnlyIfItsPrecisionEstablishesIt()
    {
        var march2020 = await CreateAlbumAsync($"Mars 2020 {_marker}", publication: (2020, 3));
        var year2020 = await CreateAlbumAsync($"2020 {_marker}", publication: (2020, null));
        var december2019 = await CreateAlbumAsync($"Décembre 2019 {_marker}", publication: (2019, 12));
        var unknown = await CreateAlbumAsync($"Inconnue {_marker}");

        AssertIds([march2020.Id], await AlbumIdsAsync(Text("firstPublicationDate", EqualTo, "2020-03")));
        AssertIds([march2020.Id, year2020.Id], await AlbumIdsAsync(Text("firstPublicationDate", EqualTo, "2020")));
        AssertIds([december2019.Id], await AlbumIdsAsync(Text("firstPublicationDate", NotEqualTo, "2020-03")));
        AssertIds(
            [year2020.Id, december2019.Id, unknown.Id],
            await AlbumIdsAsync(new SearchNot(Text("firstPublicationDate", EqualTo, "2020-03"))));
        AssertIds([december2019.Id], await AlbumIdsAsync(Text("firstPublicationDate", LessThan, "2020")));
        AssertIds([march2020.Id, december2019.Id], await AlbumIdsAsync(Text("firstPublicationDate", LessThanOrEqualTo, "2020-03-31")));
        AssertIds([march2020.Id], await AlbumIdsAsync(Text("firstPublicationDate", GreaterThan, "2020-02")));
        AssertIds([march2020.Id, year2020.Id], await AlbumIdsAsync(Text("firstPublicationDate", GreaterThanOrEqualTo, "2020-01-01")));
        AssertIds([march2020.Id, december2019.Id], await AlbumIdsAsync(Text("firstPublicationDate", Between, "2019-12", "2020-03")));
        // 2020 alone is neither established within February to December 2020, nor outside.
        AssertIds([march2020.Id], await AlbumIdsAsync(Text("firstPublicationDate", Between, "2020-02", "2020-12")));
        AssertIds([december2019.Id], await AlbumIdsAsync(Text("firstPublicationDate", NotBetween, "2020-02", "2020-12")));
        AssertIds([unknown.Id], await AlbumIdsAsync(Text("firstPublicationDate", IsNotSet)));
    }

    [Fact]
    public async Task Number_NotBetween_KeepsWhatIsSetOutsideBothBounds()
    {
        var series = await CreateSeriesAsync($"Série {_marker}");
        var first = await CreateAlbumAsync($"Tome 1 {_marker}", series.Id, volumeNumber: 1);
        var third = await CreateAlbumAsync($"Tome 3 {_marker}", series.Id, volumeNumber: 3);
        var fifth = await CreateAlbumAsync($"Tome 5 {_marker}", series.Id, volumeNumber: 5);
        await CreateAlbumAsync($"Hors tomaison {_marker}", series.Id);

        AssertIds([third.Id], await AlbumIdsAsync(Text("volumeNumber", Between, "2", "4")));
        AssertIds([first.Id, fifth.Id], await AlbumIdsAsync(Text("volumeNumber", NotBetween, "2", "4")));
        AssertIds([first.Id, third.Id, fifth.Id], await AlbumIdsAsync(Text("volumeNumber", NotBetween, "6", "9")));
    }

    [Fact]
    public async Task Dates_AreComparedAtThePrecisionChosen()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}");
        // The last minute of a year: the editions are created in it, and not in the next one.
        _factory.Clock.UtcNow = new DateTimeOffset(2025, 12, 31, 23, 59, 0, TimeSpan.Zero);
        EditionForm june, july;
        try
        {
            june = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 1985, acquisitionDate: new DateOnly(2021, 6, 15));
            july = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 2001, acquisitionDate: new DateOnly(2021, 7, 1));
        }
        finally
        {
            _factory.Clock.UtcNow = null;
        }

        var mine = new SearchLink("publisher", Text("name", Contains, _marker));
        AssertIds([june.Id], await EditionIdsAsync(And(mine, Text("acquisitionDate", EqualTo, "2021-06"))));
        AssertIds([june.Id, july.Id], await EditionIdsAsync(And(mine, Text("acquisitionDate", EqualTo, "2021"))));
        AssertIds([july.Id], await EditionIdsAsync(And(mine, Text("acquisitionDate", GreaterThan, "2021-06-15"))));
        AssertIds([june.Id], await EditionIdsAsync(And(mine, Text("publicationYear", EqualTo, "1985"))));
        Assert.Empty(await EditionIdsAsync(And(mine, Text("publicationYear", EqualTo, "1985-01"))));
        AssertIds([june.Id, july.Id], await EditionIdsAsync(And(mine, Text("createdAt", EqualTo, "2025"))));
        Assert.Empty(await EditionIdsAsync(And(mine, Text("createdAt", EqualTo, "2026"))));
    }

    [Fact]
    public async Task DateAndTime_IsComparedByItsDayInTheTimeZoneOfTheBrowser()
    {
        // fonctionnel/presentation/langue-et-culture-d-affichage.md: a date presented and the same date searched
        // designate the same day. 23:30 universal time on New Year's Eve is already New Year's Day in Paris.
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}");
        _factory.Clock.UtcNow = new DateTimeOffset(2025, 12, 31, 23, 30, 0, TimeSpan.Zero);
        EditionForm edition;
        try
        {
            edition = await CreateEditionAsync(album.Id, publisher.Id, acquisitionDate: new DateOnly(2026, 1, 1));
        }
        finally
        {
            _factory.Clock.UtcNow = null;
        }

        var mine = new SearchLink("publisher", Text("name", Contains, _marker));
        const string paris = "Europe/Paris";
        AssertIds([edition.Id], await EditionIdsAsync(And(mine, Text("createdAt", EqualTo, "2026-01-01")), paris));
        Assert.Empty(await EditionIdsAsync(And(mine, Text("createdAt", EqualTo, "2025")), paris));
        AssertIds([edition.Id], await EditionIdsAsync(And(mine, Text("createdAt", LessThan, "2026-01-02")), paris));
        Assert.Empty(await EditionIdsAsync(And(mine, Text("createdAt", LessThan, "2026-01-01")), paris));
        // Without a time zone, as for a client that gives none, universal time.
        AssertIds([edition.Id], await EditionIdsAsync(And(mine, Text("createdAt", EqualTo, "2025-12-31"))));

        // Compared to another data, the date and time is taken at its day in the same time zone.
        var sameDay = And(mine, Data("createdAt", EqualTo, new SearchOperand("acquisitionDate"), SearchDatePrecision.Day));
        AssertIds([edition.Id], await EditionIdsAsync(sameDay, paris));
        Assert.Empty(await EditionIdsAsync(sameDay));
    }

    [Fact]
    public async Task UnknownTimeZone_IsATechnicalError()
    {
        var response = await _client.PostAsJsonAsync(
            $"/catalog/search/albums?{AdvancedSearchQuery.TimeZoneParameter}=Nowhere/Atlantis",
            new AdvancedSearchRequest(new SearchCriterion("createdAt", EqualTo, ["2026"])));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest, ProblemTypes.Technical);
    }

    [Fact]
    public async Task Dates_AreComparedToEachOtherAtThePrecisionChosen_EachCoveringTheWholePeriodItIsKnownTo()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}", publication: (2000, 6));
        var reprint = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 2010, acquisitionDate: new DateOnly(2009, 12, 24));
        var sameYear = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 2010, acquisitionDate: new DateOnly(2010, 3, 1));
        var original = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 2000, acquisitionDate: new DateOnly(2000, 6, 30));
        var notAcquiredOn = await CreateEditionAsync(album.Id, publisher.Id, publicationYear: 2000);

        var mine = new SearchLink("publisher", Text("name", Contains, _marker));
        var acquisition = new SearchOperand("acquisitionDate");
        var albumPublication = new SearchOperand("firstPublicationDate", ["album"]);

        // fonctionnel/recherche-avancee/comparaisons.md: editions published after their acquisition, or before the first publication of their album.
        AssertIds([reprint.Id], await EditionIdsAsync(And(mine, Data("publicationYear", GreaterThan, acquisition, SearchDatePrecision.Year))));
        AssertIds([sameYear.Id, original.Id], await EditionIdsAsync(And(mine, Data("publicationYear", EqualTo, acquisition, SearchDatePrecision.Year))));
        AssertIds([original.Id, notAcquiredOn.Id], await EditionIdsAsync(And(mine, Data("publicationYear", LessThanOrEqualTo, albumPublication, SearchDatePrecision.Year))));
        Assert.Empty(await EditionIdsAsync(And(mine, Data("publicationYear", LessThan, albumPublication, SearchDatePrecision.Year))));

        // At the month, a year covers its twelve months: no month of 2010 is established equal to, before or after March 2010.
        Assert.Empty(await EditionIdsAsync(And(mine, Data("publicationYear", EqualTo, acquisition, SearchDatePrecision.Month))));
        AssertIds([reprint.Id], await EditionIdsAsync(And(mine, Data("publicationYear", GreaterThan, acquisition, SearchDatePrecision.Month))));
        AssertIds([reprint.Id], await EditionIdsAsync(And(mine, Data("publicationYear", NotEqualTo, acquisition, SearchDatePrecision.Year))));
        AssertIds(
            [sameYear.Id, original.Id, notAcquiredOn.Id],
            await EditionIdsAsync(And(mine, new SearchNot(Data("publicationYear", GreaterThan, acquisition, SearchDatePrecision.Month)))));
        AssertIds(
            [sameYear.Id, original.Id],
            await EditionIdsAsync(And(mine, Data("acquisitionDate", GreaterThanOrEqualTo, new SearchOperand("publicationYear"), SearchDatePrecision.Year))));
    }

    [Fact]
    public async Task Data_OfEachType_IsComparedToAnotherOfTheSameType_OfTheRecordOrOfARecordItLeadsTo()
    {
        var series = await CreateSeriesAsync($"Série {_marker} 1_0");
        var same = await CreateAlbumAsync($"SERIE {_marker} 1_0", series.Id, volumeNumber: 1);
        var sequel = await CreateAlbumAsync($"Série {_marker} 1_0 : la suite", series.Id, volumeNumber: 1);
        var other = await CreateAlbumAsync($"Série {_marker} 1x0", series.Id, volumeNumber: 2);
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        await CreateEditionAsync(sequel.Id, publisher.Id);
        var seriesTitle = new SearchOperand("title", ["series"]);

        AssertIds([same.Id], await AlbumIdsAsync(Data("title", EqualTo, seriesTitle)));
        Assert.Empty(await AlbumIdsAsync(new SearchDataComparison("title", EqualTo, seriesTitle, MatchCaseAndAccents: true)));
        AssertIds([same.Id, sequel.Id], await AlbumIdsAsync(Data("title", StartsWith, seriesTitle)));
        // The wildcards of LIKE in the other data are looked for as they are: "1x0" neither starts with nor contains "1_0".
        AssertIds([other.Id], await AlbumIdsAsync(Data("title", DoesNotContain, seriesTitle)));
        AssertIds([same.Id, sequel.Id, other.Id], await AlbumIdsAsync(Data("volumeNumber", LessThanOrEqualTo, new SearchOperand("volumeNumber"))));
        AssertIds([same.Id, sequel.Id, other.Id], await AlbumIdsAsync(Data("manualSortKey", Is, new SearchOperand("manualSortKey", ["series"]))));
        Assert.Empty(await AlbumIdsAsync(Data("record", IsNot, new SearchOperand("record"))));
    }

    [Fact]
    public async Task OtherData_IsReachedThroughALinkToAtMostOneRecordWithoutNavigation()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var intended = await CreateAlbumAsync($"Intention {_marker}");
        await CreateIntentAsync(intended.Id, publisher.Id);
        var album = await CreateAlbumAsync($"Sans intention {_marker}");
        await CreateEditionAsync(album.Id, publisher.Id);

        // Through the editions of an album, the search of the editions being limited to those in the collection, which no intent targets.
        AssertIds(
            [intended.Id],
            await AlbumIdsAsync(Editions(SearchQuantifierKind.Any, Data("record", Is, new SearchOperand("record", ["purchaseIntent", "edition"])))));
    }

    [Fact]
    public async Task Link_ToSeveralRecords_IsSatisfiedByAtLeastOneOrANumberOfThem()
    {
        var dargaud = await CreatePublisherAsync($"Dargaud {_marker}");
        var other = await CreatePublisherAsync($"Autre {_marker}");
        var sameEdition = await CreateAlbumAsync($"Même édition {_marker}");
        await CreateEditionAsync(sameEdition.Id, dargaud.Id, publicationYear: 2000);
        var twoEditions = await CreateAlbumAsync($"Deux éditions {_marker}");
        await CreateEditionAsync(twoEditions.Id, dargaud.Id, publicationYear: 1990);
        await CreateEditionAsync(twoEditions.Id, other.Id, publicationYear: 2000);
        var noEdition = await CreateAlbumAsync($"Sans édition {_marker}");

        var atDargaud = new SearchLink("publisher", Text("name", StartsWith, "Dargaud"));
        var in2000 = Text("publicationYear", EqualTo, "2000");

        // fonctionnel/recherche-avancee/liens-entre-entites.md: one edition satisfying both, or each by a different edition.
        AssertIds([sameEdition.Id], await AlbumIdsAsync(Editions(SearchQuantifierKind.Any, And(atDargaud, in2000))));
        AssertIds(
            [twoEditions.Id, sameEdition.Id],
            await AlbumIdsAsync(And(Editions(SearchQuantifierKind.Any, atDargaud), Editions(SearchQuantifierKind.Any, in2000))));
        // « aucune » is the NOT of at least one; « toutes », at least one and not one that does not.
        AssertIds([noEdition.Id], await AlbumIdsAsync(new SearchNot(Editions(SearchQuantifierKind.Any, null))));
        AssertIds(
            [sameEdition.Id],
            await AlbumIdsAsync(And(Editions(SearchQuantifierKind.Any, null), new SearchNot(Editions(SearchQuantifierKind.Any, new SearchNot(atDargaud))))));
        AssertIds([twoEditions.Id], await AlbumIdsAsync(EditionCount(GreaterThan, null, "1")));
        AssertIds([twoEditions.Id], await AlbumIdsAsync(EditionCount(EqualTo, null, "2")));
        AssertIds([twoEditions.Id, sameEdition.Id], await AlbumIdsAsync(EditionCount(EqualTo, atDargaud, "1")));
    }

    [Fact]
    public async Task Path_OfSeveralLinks_CarriesAQuantifierOnEachLinkToSeveralRecords()
    {
        var dargaud = await CreatePublisherAsync($"Dargaud {_marker}");
        var other = await CreatePublisherAsync($"Autre {_marker}");
        var allAtDargaud = await CreateSeriesAsync($"Toute chez Dargaud {_marker}");
        await CreateEditionAsync((await CreateAlbumAsync(null, allAtDargaud.Id, volumeNumber: 1)).Id, dargaud.Id);
        var second = await CreateAlbumAsync(null, allAtDargaud.Id, volumeNumber: 2);
        await CreateEditionAsync(second.Id, other.Id);
        await CreateEditionAsync(second.Id, dargaud.Id);
        var partly = await CreateSeriesAsync($"En partie {_marker}");
        await CreateEditionAsync((await CreateAlbumAsync(null, partly.Id, volumeNumber: 1)).Id, dargaud.Id);
        await CreateAlbumAsync(null, partly.Id, volumeNumber: 2);

        // fonctionnel/recherche-avancee/liens-entre-entites.md: series that have albums, none of which without an edition at Dargaud.
        var atDargaud = Editions(SearchQuantifierKind.Any, new SearchLink("publisher", Text("name", StartsWith, "Dargaud")));
        var criteria = And(
            Text("title", Contains, _marker),
            new SearchLink("albums", null, new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchNot(new SearchLink("albums", new SearchNot(atDargaud), new SearchQuantifier(SearchQuantifierKind.Any))));

        AssertIds([allAtDargaud.Id], Ids(await SearchAsync<SeriesCatalogListItem>(EntityKind.Series, criteria)));
    }

    [Fact]
    public async Task Count_OfRelatedRecords_IsComparedAsAnyNumber()
    {
        var first = await CreateAuthorAsync($"Premier {_marker}");
        var second = await CreateAuthorAsync($"Second {_marker}");
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var twoIllustrators = await CreateAlbumAsync(
            $"Deux dessinateurs {_marker}",
            contributions: [new(first.Id, ContributionRole.Illustrator), new(second.Id, ContributionRole.Illustrator)]);
        var oneIllustrator = await CreateAlbumAsync(
            $"Un dessinateur {_marker}",
            contributions: [new(first.Id, ContributionRole.Illustrator), new(second.Id, ContributionRole.Scenarist)]);
        var edition = await CreateEditionAsync(twoIllustrators.Id, publisher.Id);
        await CreateEditionAsync(oneIllustrator.Id, publisher.Id);

        // fonctionnel/recherche-avancee/liens-entre-entites.md: editions whose album has more than one illustrator.
        var criteria = And(
            new SearchLink("publisher", Text("name", Contains, _marker)),
            new SearchLink("album", new SearchLink(
                "contributions", Text("role", Is, nameof(ContributionRole.Illustrator)),
                new SearchQuantifier(SearchQuantifierKind.Count, GreaterThan, ["1"]))));

        AssertIds([edition.Id], await EditionIdsAsync(criteria));
    }

    [Fact]
    public async Task Universe_CoversItsSubUniverses_AndAnAlbumShowsTheGenresAndUniversesOfItsSeries()
    {
        var parent = await CreateUniverseAsync($"Parent {_marker}", null);
        var child = await CreateUniverseAsync($"Enfant {_marker}", parent.Id);
        var grandChild = await CreateUniverseAsync($"Petit-enfant {_marker}", child.Id);
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Genre {_marker}"));
        var series = await CreateSeriesAsync($"Série {_marker}", genreIds: [genre.Id], universeIds: [grandChild.Id]);
        var inSeries = await CreateAlbumAsync($"Dans la série {_marker}", series.Id, volumeNumber: 1);
        var own = await CreateAlbumAsync($"Album {_marker}", universeIds: [child.Id]);

        var inParent = Text("record", Is, parent.Id.ToString());
        AssertIds([own.Id], await AlbumIdsAsync(Universes("ownUniverses", inParent)));
        AssertIds([own.Id, inSeries.Id], await AlbumIdsAsync(Universes("universes", inParent)));
        AssertIds([own.Id], await AlbumIdsAsync(Universes("ownUniverses", Text("name", StartsWith, "Parent"))));
        AssertIds(
            [inSeries.Id],
            await AlbumIdsAsync(new SearchLink("genres", Text("record", Is, genre.Id.ToString()), new SearchQuantifier(SearchQuantifierKind.Any))));
        Assert.Empty(await AlbumIdsAsync(new SearchLink("ownGenres", null, new SearchQuantifier(SearchQuantifierKind.Any))));

        var universes = await SearchAsync<UniverseListItem>(
            EntityKind.Universe,
            And(Text("name", Contains, _marker), new SearchLink("albums", null, new SearchQuantifier(SearchQuantifierKind.Any))));
        // The albums attached to the universe or a descendant themselves: those of a series through the series.
        AssertIds([child.Id, parent.Id], Ids(universes));
        var throughSeries = await SearchAsync<UniverseListItem>(
            EntityKind.Universe,
            And(Text("name", Contains, _marker), new SearchLink("series", new SearchLink("albums", null, new SearchQuantifier(SearchQuantifierKind.Any)), new SearchQuantifier(SearchQuantifierKind.Any))));
        AssertIds([grandChild.Id, child.Id, parent.Id], Ids(throughSeries));

        var anyAlbum = new SearchQuantifier(SearchQuantifierKind.Any);
        Assert.Empty(await SearchAsync<GenreListItem>(EntityKind.Genre, And(Text("record", Is, genre.Id.ToString()), new SearchLink("albums", null, anyAlbum))));
        Assert.Single(await SearchAsync<GenreListItem>(
            EntityKind.Genre, And(Text("record", Is, genre.Id.ToString()), new SearchLink("series", new SearchLink("albums", null, anyAlbum), anyAlbum))));
    }

    /// <summary>
    /// The records criteria designate, at every level, are labelled in their order, each once, for the screen to present them by
    /// name (visuel/recherche-avancee/recherche-avancee.md); one that no longer exists, or that is never chosen by its name, is left out.
    /// </summary>
    [Fact]
    public async Task Designations_LabelTheRecordsTheCriteriaDesignate()
    {
        var series = await CreateSeriesAsync($"Série {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}", series.Id, volumeNumber: 2);
        var author = await CreateAuthorAsync($"Auteur {_marker}");
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var edition = await CreateEditionAsync(album.Id, publisher.Id);
        var missing = Guid.NewGuid();
        var any = new SearchQuantifier(SearchQuantifierKind.Any);

        var criteria = And(
            Text("record", IsOneOf, album.Id.ToString(), missing.ToString()),
            new SearchLink("series", Text("record", Is, series.Id.ToString())),
            new SearchLink("contributions", new SearchLink("author", Text("record", Is, author.Id.ToString())), any),
            new SearchLink("editions", And(
                Text("record", Is, edition.Id.ToString()),
                new SearchLink("publisher", Text("record", IsNot, publisher.Id.ToString()))), any),
            new SearchLink("series", Text("record", Is, series.Id.ToString())));

        var response = await _client.PostAsJsonAsync("/catalog/search/designations", new SearchDesignationsRequest(EntityKind.Album, criteria));
        response.EnsureSuccessStatusCode();

        Assert.Equal(
            [
                new SearchDesignation(EntityKind.Album, album.Id, new AlbumLabel($"Album {_marker}", $"Série {_marker}", AlbumType.Regular, false, 2, null, null)),
                new SearchDesignation(EntityKind.Series, series.Id, new NameLabel($"Série {_marker}")),
                new SearchDesignation(EntityKind.Author, author.Id, new AuthorLabel(null, null, $"Auteur {_marker}")),
                new SearchDesignation(EntityKind.Publisher, publisher.Id, new NameLabel($"Éditeur {_marker}")),
            ],
            (await response.Content.ReadFromJsonAsync<SearchDesignation[]>())!);
    }

    [Fact]
    public async Task Designations_OfCriteriaTheSchemaDoesNotDescribe_AreATechnicalError()
    {
        var response = await _client.PostAsJsonAsync(
            "/catalog/search/designations", new SearchDesignationsRequest(EntityKind.Album, new SearchLink("nowhere", null, null)));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    [Fact]
    public async Task PurchaseIntent_LinksTheAlbumOnlyWhenItTargetsTheAlbumItself()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var onAlbum = await CreateAlbumAsync($"Intention album {_marker}");
        var albumIntent = await CreateIntentAsync(onAlbum.Id, null);
        var onEdition = await CreateAlbumAsync($"Intention édition {_marker}");
        var editionIntent = await CreateIntentAsync(onEdition.Id, publisher.Id);

        // modele-metier/relations-et-cardinalites.md#intention-dachat--relations: an intent targets an album or an
        // edition, exclusively.
        AssertIds([onAlbum.Id], await AlbumIdsAsync(new SearchLink("purchaseIntent")));
        AssertIds(
            [onEdition.Id],
            await AlbumIdsAsync(new SearchLink("editions", new SearchLink("purchaseIntent"), new SearchQuantifier(SearchQuantifierKind.Any))));

        var mine = new SearchLink("album", Text("title", Contains, _marker));
        var viaEdition = new SearchLink("edition", new SearchLink("album", Text("title", Contains, _marker)));
        AssertIds([albumIntent], Ids(await SearchAsync<PurchaseIntentListItem>(EntityKind.PurchaseIntent, mine)));
        AssertIds([editionIntent], Ids(await SearchAsync<PurchaseIntentListItem>(EntityKind.PurchaseIntent, viaEdition)));
    }

    [Fact]
    public async Task DeducedData_AreQueried()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var series = await CreateSeriesAsync($"Zorglub {_marker}");
        var untitled = await CreateAlbumAsync(null, series.Id, volumeNumber: 1);
        var owned = await CreateAlbumAsync($"Possédé {_marker}");
        await CreateEditionAsync(owned.Id, publisher.Id);

        AssertIds([owned.Id], await AlbumIdsAsync(Text("possession", Is, nameof(AlbumCollectionState.InCollection))));
        AssertIds([untitled.Id], await AlbumIdsAsync(Text("initial", EqualTo, "Z")));
        AssertIds([untitled.Id], await AlbumIdsAsync(Text("sortKey", StartsWith, "zorglub")));
    }

    /// <summary>
    /// An album is in one of three states, named as wherever its possession is presented or filtered; an edition is
    /// owned or targeted by a purchase intent (fonctionnel/regles-metier/appartenance-a-la-collection.md#états-dun-album).
    /// </summary>
    [Fact]
    public async Task Possession_IsTheStateOfAnAlbumAmongThree_AndThatOfAnEditionAmongTwo()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var owned = await CreateAlbumAsync($"Possédé {_marker}");
        await CreateEditionAsync(owned.Id, publisher.Id);
        // Owned, whatever its intents.
        await CreateIntentAsync(owned.Id, publisher.Id);
        var intentOnAlbum = await CreateAlbumAsync($"Intention album {_marker}");
        await CreateIntentAsync(intentOnAlbum.Id, null);
        var intentOnEdition = await CreateAlbumAsync($"Intention édition {_marker}");
        await CreateIntentAsync(intentOnEdition.Id, publisher.Id);
        var catalogued = await CreateAlbumAsync($"Catalogué {_marker}");

        AssertIds([owned.Id], await AlbumIdsAsync(Text("possession", Is, nameof(AlbumCollectionState.InCollection))));
        AssertIds([intentOnAlbum.Id, intentOnEdition.Id], await AlbumIdsAsync(Text("possession", Is, nameof(AlbumCollectionState.PurchaseIntent))));
        AssertIds([catalogued.Id], await AlbumIdsAsync(Text("possession", Is, nameof(AlbumCollectionState.OutsideCollection))));
        AssertIds(
            [owned.Id, catalogued.Id],
            await AlbumIdsAsync(Text("possession", IsNoneOf, nameof(AlbumCollectionState.PurchaseIntent))));

        // The possession of an edition is queried through the editions of an album, the search of the editions being limited to
        // those in the collection (EditionSearch_RetainsTheEditionsInTheCollectionOnly).
        Task<IEnumerable<Guid>> AlbumsOfEditionsAsync(EditionCollectionState state) =>
            AlbumIdsAsync(Editions(SearchQuantifierKind.Any, Text("possession", Is, state.ToString())));
        AssertIds([owned.Id], await AlbumsOfEditionsAsync(EditionCollectionState.InCollection));
        AssertIds([owned.Id, intentOnEdition.Id], await AlbumsOfEditionsAsync(EditionCollectionState.PurchaseIntent));
    }

    /// <summary>
    /// The advanced search of the editions is limited to the editions in the collection: an edition targeted by a purchase intent never
    /// comes out of it, and is searched through the purchase intents (fonctionnel/recherche-avancee/entites-recherchees.md).
    /// </summary>
    [Fact]
    public async Task EditionSearch_RetainsTheEditionsInTheCollectionOnly()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}");
        var owned = await CreateEditionAsync(album.Id, publisher.Id);
        await CreateIntentAsync(album.Id, publisher.Id);

        AssertIds([owned.Id], await EditionIdsAsync(new SearchLink("publisher", Text("name", Contains, _marker))));
        Assert.Empty(await EditionIdsAsync(And(
            new SearchLink("publisher", Text("name", Contains, _marker)), Text("possession", Is, nameof(EditionCollectionState.PurchaseIntent)))));
    }

    /// <summary>
    /// Any other entity has no possession of its own: it contains albums in the state chosen
    /// (fonctionnel/regles-metier/perimetre-de-la-consultation.md), through the link to its albums.
    /// </summary>
    [Fact]
    public async Task Possession_OfTheAlbumsOfASeries_IsQueriedThroughItsAlbums()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var mixed = await CreateSeriesAsync($"Mélangée {_marker}");
        var owned = await CreateAlbumAsync($"Possédé {_marker}", mixed.Id);
        await CreateEditionAsync(owned.Id, publisher.Id);
        await CreateAlbumAsync($"Catalogué {_marker}", mixed.Id);
        var intended = await CreateSeriesAsync($"Visée {_marker}");
        await CreateIntentAsync((await CreateAlbumAsync($"Intention {_marker}", intended.Id)).Id, null);
        await CreateSeriesAsync($"Vide {_marker}");

        async Task<IEnumerable<Guid>> SeriesWithAlbumsAsync(AlbumCollectionState state) =>
            Ids(await SearchAsync<SeriesCatalogListItem>(
                EntityKind.Series,
                And(
                    Text("title", Contains, _marker),
                    new SearchLink("albums", Text("possession", Is, state.ToString()), new SearchQuantifier(SearchQuantifierKind.Any)))));
        AssertIds([mixed.Id], await SeriesWithAlbumsAsync(AlbumCollectionState.InCollection));
        AssertIds([intended.Id], await SeriesWithAlbumsAsync(AlbumCollectionState.PurchaseIntent));
        AssertIds([mixed.Id], await SeriesWithAlbumsAsync(AlbumCollectionState.OutsideCollection));
    }

    [Fact]
    public async Task Isbn_IsComparedWhateverItsSeparators()
    {
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}");
        var album = await CreateAlbumAsync($"Album {_marker}");
        var edition = await CreateEditionAsync(album.Id, publisher.Id, isbn: "978-2-205-01234-5");
        // Entered by pasting it from an office application, with non-breaking spaces and hyphens.
        var pasted = await CreateEditionAsync(album.Id, publisher.Id, isbn: "978\u00A02\u2011203\u202F00120\u20138");

        AssertIds(
            [edition.Id],
            await EditionIdsAsync(And(new SearchLink("publisher", Text("name", Contains, _marker)), Text("isbn", EqualTo, "978 2205 012345"))));
        AssertIds(
            [edition.Id],
            await EditionIdsAsync(And(new SearchLink("publisher", Text("name", Contains, _marker)), Text("isbn", EqualTo, "978\u00A02\u2011205\u202F01234\u20135"))));
        AssertIds(
            [pasted.Id],
            await EditionIdsAsync(And(new SearchLink("publisher", Text("name", Contains, _marker)), Text("isbn", EqualTo, "9782203001208"))));
    }

    [Fact]
    public async Task Groups_CombineByAndOrAndNotAtAnyLevel()
    {
        var a = await CreateAlbumAsync($"Alpha {_marker}", rating: AlbumRating.Good, publication: (2000, null));
        var b = await CreateAlbumAsync($"Bêta {_marker}", rating: AlbumRating.Poor, publication: (2010, null));
        var c = await CreateAlbumAsync($"Gamma {_marker}", publication: (2000, null));

        AssertIds(
            [a.Id, c.Id],
            await AlbumIdsAsync(new SearchGroup(SearchOperator.Or, [Text("title", StartsWith, "alpha"), Text("title", StartsWith, "gamma")])));
        AssertIds(
            [c.Id],
            await AlbumIdsAsync(And(Text("firstPublicationDate", EqualTo, "2000"), new SearchNot(Text("rating", IsSet)))));
        AssertIds([a.Id, b.Id], await AlbumIdsAsync(new SearchNot(new SearchGroup(SearchOperator.Or, [Text("title", StartsWith, "gamma")]))));
    }

    [Fact]
    public async Task Results_ArePresentedAsTheConsultationPresentsTheirEntity()
    {
        var author = await CreateAuthorAsync($"Auteur {_marker}");
        var publisher = await CreatePublisherAsync($"Éditeur {_marker}", "https://editeur.example");
        var series = await CreateSeriesAsync($"Série {_marker}", contributions: [new(author.Id, ContributionRole.Scenarist)]);
        var album = await CreateAlbumAsync(null, series.Id, volumeNumber: 1, contributions: [new(author.Id, ContributionRole.Scenarist)]);
        var edition = await CreateEditionAsync(album.Id, publisher.Id);
        var visual = Assert.Single((await UploadCoverAsync(edition)).Visuals);

        var albumSummary = new AlbumSummary(album.Id, null, series.Id, $"Série {_marker}", AlbumType.Regular, false, 1, null, null, true);
        var editionSummary = new EditionSummary(edition.Id, publisher.Id, $"Éditeur {_marker}", null, null, null, null);
        var ofMyEdition = new SearchLink("edition", Text("record", Is, edition.Id.ToString()));

        Assert.Equal(
            [new EditionVisualListItem(visual.Id, VisualType.Cover, albumSummary, editionSummary)],
            await SearchAsync<EditionVisualListItem>(EntityKind.EditionVisual, ofMyEdition));
        Assert.Equal(
            [new EditionListItem(albumSummary, editionSummary, true)],
            await SearchAsync<EditionListItem>(EntityKind.Edition, Text("record", Is, edition.Id.ToString())));
        Assert.Equal(
            [new PublisherListItem(publisher.Id, $"Éditeur {_marker}", "https://editeur.example")],
            await SearchAsync<PublisherListItem>(EntityKind.Publisher, Text("name", Contains, _marker)));

        // The albums, series and authors as the rows of their lists of the consultation.
        var authorItem = new AuthorListItem(author.Id, null, null, $"Auteur {_marker}");
        var albumRow = Assert.Single(await SearchAsync<AlbumCatalogListItem>(EntityKind.Album, Text("record", Is, album.Id.ToString())));
        Assert.Equal(albumSummary, albumRow.Album);
        Assert.Equal([authorItem], albumRow.Authors);
        Assert.Equal(visual.Id, albumRow.Cover?.VisualId);
        Assert.Equal(AlbumCollectionState.InCollection, albumRow.State);
        var seriesRow = Assert.Single(await SearchAsync<SeriesCatalogListItem>(EntityKind.Series, Text("record", Is, series.Id.ToString())));
        Assert.Equal((series.Id, $"Série {_marker}", 1, 1), (seriesRow.Id, seriesRow.Title, seriesRow.Overview.AlbumCount, seriesRow.AlbumsInCollectionCount));
        var authorRow = Assert.Single(await SearchAsync<AuthorCatalogListItem>(EntityKind.Author, Text("record", Is, author.Id.ToString())));
        Assert.Equal((author.Id, 1, 1), (authorRow.Id, authorRow.CreditedAlbumCount, authorRow.CreditedAlbumsInCollectionCount));
        Assert.Equal([ContributionRole.Scenarist], authorRow.Roles);

        var contributions = await SearchAsync<ContributionListItem>(
            EntityKind.Contribution, new SearchLink("author", Text("record", Is, author.Id.ToString())));
        Assert.Equal(2, contributions.Count);
        Assert.Contains(contributions, c => c.Series == new SeriesListItem(series.Id, $"Série {_marker}") && c.Album is null && c.Author == authorItem);
        Assert.Contains(contributions, c => c.Album == albumSummary && c.Series is null && c.Role == ContributionRole.Scenarist);
    }

    [Fact]
    public async Task MissingValue_IsABusinessError()
    {
        var response = await PostSearchAsync(EntityKind.Album, new SearchCriterion("title", Contains, [""]));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchValueMissing);
    }

    // A nested group left without condition, in the criteria or in the conditions of a linked record, is refused as a value left
    // missing (decision of the user, #763); the root without condition runs, on every record, as the conditions of a linked
    // record left without any, a link without condition.
    [Theory]
    [InlineData("any, among all")]
    [InlineData("none, among any")]
    [InlineData("any, in the conditions of a linked record")]
    public async Task AGroupWithoutCondition_IsABusinessError(string place)
    {
        SearchGroup empty = new(SearchOperator.Or, []);
        SearchCondition criteria = place switch
        {
            "any, among all" => new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["pirate"]), empty]),
            "none, among any" => new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["pirate"]), new SearchNot(empty)]),
            _ => new SearchLink("series", new SearchGroup(SearchOperator.And, [empty])),
        };

        var response = await PostSearchAsync(EntityKind.Album, criteria);

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchGroupEmpty);
    }

    [Fact]
    public async Task TheConditionsOfALinkedRecordLeftWithoutAny_AreALinkWithoutCondition()
    {
        var withSeries = await CreateAlbumAsync($"Avec série {_marker}", (await CreateSeriesAsync($"Série vide {_marker}")).Id);

        AssertIds(
            await AlbumIdsAsync(new SearchLink("series")),
            await AlbumIdsAsync(new SearchLink("series", new SearchGroup(SearchOperator.And, []))));
        Assert.Contains(withSeries.Id, await AlbumIdsAsync(new SearchLink("series", new SearchGroup(SearchOperator.And, []))));
    }

    [Fact]
    public async Task TheRootWithoutCondition_RetainsEveryRecord()
    {
        await CreateAlbumAsync($"Racine {_marker}");

        Assert.NotEmpty(await SearchAsync<AlbumCatalogListItem>(EntityKind.Album, new SearchGroup(SearchOperator.And, [])));
        Assert.NotEmpty(await SearchAsync<AlbumCatalogListItem>(EntityKind.Album, new SearchNot(new SearchGroup(SearchOperator.Or, []))));
    }

    // fonctionnel/recherche-avancee/liens-entre-entites.md: the link without a number says « au moins une », one way only.
    [Theory]
    [InlineData(GreaterThanOrEqualTo, new[] { "1" })]
    [InlineData(GreaterThan, new[] { "0" })]
    [InlineData(NotEqualTo, new[] { "0" })]
    [InlineData(NotBetween, new[] { "0", "0" })]
    // Up to the greatest number of records there can be: recognized without counting up to it.
    [InlineData(Between, new[] { "1", "2147483647" })]
    public async Task Count_SayingAtLeastOne_IsABusinessError(SearchComparison comparison, string[] values)
    {
        var response = await PostSearchAsync(
            EntityKind.Album, new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, comparison, values)));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchCountSaysAtLeastOne);
    }

    // fonctionnel/recherche-avancee/liens-entre-entites.md: the NOT of the link without a number says « aucune », one way only
    // (decision of the user, #752).
    [Theory]
    [InlineData(EqualTo, new[] { "0" })]
    [InlineData(LessThan, new[] { "1" })]
    [InlineData(LessThanOrEqualTo, new[] { "0" })]
    [InlineData(Between, new[] { "0", "0" })]
    public async Task Count_SayingNone_IsABusinessError(SearchComparison comparison, string[] values)
    {
        var response = await PostSearchAsync(
            EntityKind.Album, new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, comparison, values)));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.AdvancedSearchCountSaysNone);
    }

    // Neither « au moins une » nor « aucune ».
    [Theory]
    [InlineData(GreaterThanOrEqualTo, new[] { "2" })]
    [InlineData(GreaterThan, new[] { "1" })]
    [InlineData(EqualTo, new[] { "1" })]
    [InlineData(LessThan, new[] { "2" })]
    [InlineData(Between, new[] { "1", "3" })]
    [InlineData(Between, new[] { "0", "1" })]
    [InlineData(NotBetween, new[] { "1", "2" })]
    // A great number is told from « au moins une » at once, without counting up to it nor overflowing.
    [InlineData(Between, new[] { "1", "2000000000" })]
    [InlineData(GreaterThanOrEqualTo, new[] { "2147483647" })]
    [InlineData(NotBetween, new[] { "2", "2147483647" })]
    public async Task Count_SayingMoreThanAtLeastOne_IsSearched(SearchComparison comparison, string[] values)
    {
        var response = await PostSearchAsync(
            EntityKind.Album, new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, comparison, values)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"kind":"criterion","field":"unknown","comparison":"IsSet"}""")]
    [InlineData("""{"kind":"criterion","field":"title","comparison":"GreaterThan","values":["a"]}""")]
    [InlineData("""{"kind":"criterion","field":"volumeNumber","comparison":"EqualTo","values":["1","2"]}""")]
    [InlineData("""{"kind":"link","link":"editions"}""")]
    [InlineData("""{"kind":"link","link":"series","quantifier":{"kind":"Any"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"title","comparison":"EqualTo","other":{"field":"volumeNumber"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"rating","comparison":"Is","other":{"field":"type"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"record","comparison":"Is","other":{"field":"record","links":["series"]}}""")]
    [InlineData("""{"kind":"dataComparison","field":"title","comparison":"EqualTo","other":{"field":"title","links":["contributions"]}}""")]
    [InlineData("""{"kind":"dataComparison","field":"title","comparison":"EqualTo","other":{"field":"unknown"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"volumeNumber","comparison":"Between","other":{"field":"startVolumeNumber"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"firstPublicationDate","comparison":"EqualTo","other":{"field":"createdAt"}}""")]
    [InlineData("""{"kind":"dataComparison","field":"firstPublicationDate","comparison":"EqualTo","other":{"field":"createdAt"},"datePrecision":7}""")]
    [InlineData("""{"kind":"dataComparison","field":"title","comparison":"EqualTo","other":{"field":"summary"},"datePrecision":"Year"}""")]
    [InlineData("""{"kind":"dataComparison","field":"volumeNumber","comparison":"EqualTo","other":{"field":"startVolumeNumber"},"matchCaseAndAccents":true}""")]
    public async Task MalformedCriteria_AreATechnicalError(string criteria)
    {
        var response = await _client.PostAsync(
            "/catalog/search/albums", new StringContent($$"""{"criteria":{{criteria}}}""", System.Text.Encoding.UTF8, "application/json"));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError, ProblemTypes.Technical);
    }

    private static IReadOnlyList<string>? SampleValues(SearchFieldDescription field, SearchComparison comparison)
    {
        string value = field.Type switch
        {
            SearchDataType.Text => "x",
            SearchDataType.Number => "1",
            SearchDataType.Date => "2020-03",
            SearchDataType.Boolean => "true",
            SearchDataType.Enumeration => field.Members![0],
            SearchDataType.Record => Guid.NewGuid().ToString(),
            _ => "",
        };
        return comparison switch
        {
            IsSet or IsNotSet => null,
            Between or NotBetween => field.Type == SearchDataType.Date ? ["2019", "2020-03-15"] : [value, value],
            IsOneOf or IsNoneOf => [value, value],
            _ => [value],
        };
    }

    private static void AssertIds(IEnumerable<Guid> expected, IEnumerable<Guid> actual) => Assert.Equivalent(expected, actual, strict: true);

    private static SearchCriterion Text(string field, SearchComparison comparison, params string[] values) =>
        new(field, comparison, values.Length == 0 ? null : values);

    private static SearchDataComparison Data(string field, SearchComparison comparison, SearchOperand other, SearchDatePrecision? precision = null) =>
        new(field, comparison, other, DatePrecision: precision);

    private static SearchGroup And(params SearchCondition[] conditions) => new(SearchOperator.And, conditions);

    private static SearchLink Editions(SearchQuantifierKind kind, SearchCondition? condition) => new("editions", condition, new SearchQuantifier(kind));

    // The number of editions of an album that satisfy condition, all of them without condition.
    private static SearchLink EditionCount(SearchComparison comparison, SearchCondition? condition, params string[] values) =>
        new("editions", condition, new SearchQuantifier(SearchQuantifierKind.Count, comparison, values));

    private static SearchLink Universes(string link, SearchCondition condition) =>
        new(link, condition, new SearchQuantifier(SearchQuantifierKind.Any));

    // The albums of the test: those whose label contains its marker, by their title or that of their series.
    private async Task<IEnumerable<Guid>> AlbumIdsAsync(SearchCondition criteria)
    {
        var mine = new SearchGroup(SearchOperator.Or, [Text("title", Contains, _marker), new SearchLink("series", Text("title", Contains, _marker))]);
        return (await SearchAsync<AlbumCatalogListItem>(EntityKind.Album, And(mine, criteria))).Select(a => a.Album.Id);
    }

    private async Task<IEnumerable<Guid>> EditionIdsAsync(SearchCondition criteria, string? timeZone = null) =>
        (await SearchAsync<EditionListItem>(EntityKind.Edition, criteria, timeZone)).Select(e => e.Edition.Id);

    private async Task<IReadOnlyList<T>> SearchAsync<T>(EntityKind entity, SearchCondition criteria, string? timeZone = null)
    {
        var response = await PostSearchAsync(entity, criteria, timeZone);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Page<T>>())!.Items;
    }

    private Task<HttpResponseMessage> PostSearchAsync(EntityKind entity, SearchCondition criteria, string? timeZone = null) =>
        _client.PostAsJsonAsync(
            $"/catalog/search/{Route(entity)}?pageSize=100{(timeZone is null ? "" : $"&{AdvancedSearchQuery.TimeZoneParameter}={Uri.EscapeDataString(timeZone)}")}",
            new AdvancedSearchRequest(criteria));

    private static string Route(EntityKind entity) => entity switch
    {
        EntityKind.Album => "albums",
        EntityKind.Series => "series",
        EntityKind.Edition => "editions",
        EntityKind.Author => "authors",
        EntityKind.Publisher => "publishers",
        EntityKind.PublisherCollection => "publisher-collections",
        EntityKind.Genre => "genres",
        EntityKind.Universe => "universes",
        EntityKind.EditionVisual => "edition-visuals",
        EntityKind.PurchaseIntent => "purchase-intents",
        EntityKind.Contribution => "contributions",
        _ => throw new ArgumentOutOfRangeException(nameof(entity)),
    };

    private static IEnumerable<Guid> Ids<T>(IEnumerable<T> items) =>
        items.Select(item => (Guid)typeof(T).GetProperty("Id")!.GetValue(item)!);

    private Task<SeriesForm> CreateSeriesAsync(
        string title, Guid[]? genreIds = null, Guid[]? universeIds = null, ContributionContent[]? contributions = null) =>
        PostAsync<SeriesForm>(
            "/admin/series",
            new SeriesContent(title, null, null, null, false, false, false, null, null, NoTemplate, genreIds ?? [], universeIds ?? [], contributions ?? []));

    private Task<AlbumForm> CreateAlbumAsync(
        string? title, Guid? seriesId = null, int? volumeNumber = null, Guid[]? universeIds = null, AlbumRating? rating = null,
        (int Year, int? Month)? publication = null, ContributionContent[]? contributions = null) =>
        PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            title, null, seriesId, AlbumType.Regular, false, volumeNumber, null, null, publication?.Year, publication?.Month, null, null, rating,
            [], universeIds ?? [], contributions ?? []));

    private Task<AuthorForm> CreateAuthorAsync(string pseudonym) =>
        PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest(null, null, pseudonym, null, null));

    private Task<PublisherForm> CreatePublisherAsync(string name, string? website = null) =>
        PostAsync<PublisherForm>("/admin/publishers", new PublisherContent(name, website, []));

    private Task<UniverseForm> CreateUniverseAsync(string name, Guid? parentId) =>
        PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest(name, null, parentId));

    private async Task<EditionForm> CreateEditionAsync(
        Guid albumId, Guid publisherId, int? publicationYear = null, string? isbn = null, DateOnly? acquisitionDate = null) =>
        await PostAsync<EditionForm>(
            $"/admin/albums/{albumId}/editions",
            new CreateEditionRequest(
                new EditionContent(
                    publisherId, null, publicationYear, isbn, null, null, null, null, null, null, false, true, null,
                    AcquisitionMode.Gift, false, acquisitionDate, null, null, false, null, null, null, null),
                (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{albumId}"))!.Version));

    /// <returns>The identifier of the intent: on the whole album without <paramref name="publisherId"/>, on a new edition otherwise.</returns>
    private async Task<Guid> CreateIntentAsync(Guid albumId, Guid? publisherId)
    {
        var edition = publisherId is null
            ? null
            : new PurchaseIntentEditionContent(publisherId, null, null, null, null, null, null, null, null, null, true);
        var intents = await PostAsync<PurchaseIntentsForm>(
            $"/admin/albums/{albumId}/purchase-intents",
            new CreatePurchaseIntentRequest(edition, (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{albumId}"))!.Version));
        return Assert.Single(intents.Intents).Id;
    }

    private async Task<EditionVisualsForm> UploadCoverAsync(EditionForm edition)
    {
        var version = (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{edition.AlbumId}"))!.Version;
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(TestImages.Encode(20, 30, SKEncodedImageFormat.Jpeg)), UploadVisualFields.File, "visual.jpg" },
            { new StringContent(nameof(VisualType.Cover)), UploadVisualFields.Type },
            { new StringContent(version.ToString()), UploadVisualFields.AlbumVersion },
        };
        var response = await _client.PostAsync($"/admin/albums/{edition.AlbumId}/editions/{edition.Id}/visuals", form);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<EditionVisualsForm>())!;
    }

    private async Task<TForm> PostAsync<TForm>(string uri, object request)
    {
        var response = await _client.PostAsJsonAsync(uri, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }

    // Compares the descriptions of a data by value, lists included (a record compares its lists by reference).
    private sealed class RecordComparer : IEqualityComparer<SearchFieldDescription>
    {
        public bool Equals(SearchFieldDescription? x, SearchFieldDescription? y) =>
            x is not null && y is not null
            && x with { Comparisons = [], DataComparisons = [], Members = null } == y with { Comparisons = [], DataComparisons = [], Members = null }
            && x.Comparisons.SequenceEqual(y.Comparisons)
            && x.DataComparisons.SequenceEqual(y.DataComparisons)
            && (x.Members ?? []).SequenceEqual(y.Members ?? []);

        public int GetHashCode(SearchFieldDescription obj) => obj.Key.GetHashCode(StringComparison.Ordinal);
    }
}
