using System.Net;
using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Errors;

namespace Bdtheque.Api.Tests;

/// <summary>
/// Where a record stands in its list of the administration without search nor filter
/// (<c>GET /admin/{list}/{id}/list-position</c>, visuel/listes/principes-communs.md): the entry it is filed under, and the
/// page of the list, under that entry or whole, whose rows show it.
/// </summary>
/// <remarks>
/// The lists cover the whole base, shared by the tests of the class: whatever the records of the other tests, the page given
/// is checked against the list itself, read with the same criteria and pages of two rows, so that the record is rarely on the
/// first one.
/// </remarks>
public sealed class ListPositionTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private const int PageSize = 2;
    // The same ISBN, its check digit consistent or not (fonctionnel/regles-metier/validation-de-l-isbn.md).
    private const string ConsistentIsbn = "9782203001206";
    private const string InconsistentIsbn = "9782203001207";
    private static readonly SeriesEditionTemplate NoTemplate = new(null, null, null, null, null, null, null, null, null);

    private readonly HttpClient _client = factory.CreateApiClient();
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task Album_IsOnThePageOfItsList_UnderItsEntry_AndInTheWholeList()
    {
        // Albums before it under its entry, so that it is not on the first page of two rows.
        await CreateAlbumAsync($"Kaa {_marker}", null);
        await CreateAlbumAsync($"Kab {_marker}", null);
        var album = await CreateAlbumAsync($"Kac {_marker}", null);

        await AssertPlacedAsync("albums", album.Id, "K", async query =>
            (await GetAsync<AlbumAdminList>($"/admin/albums?{query}")).Albums.Items.Select(row => row.Album.Id));
    }

    [Fact]
    public async Task Album_WithoutATitleOfItsOwn_IsFiledUnderTheEntryOfItsSeries()
    {
        var series = await CreateSeriesAsync($"Quasar {_marker}");
        var album = await CreateAlbumAsync(null, series.Id);

        await AssertPlacedAsync("albums", album.Id, "Q", async query =>
            (await GetAsync<AlbumAdminList>($"/admin/albums?{query}")).Albums.Items.Select(row => row.Album.Id));
    }

    [Fact]
    public async Task Series_IsOnThePageOfItsList()
    {
        var series = await CreateSeriesAsync($"Les Mondes {_marker}");

        // Its article in suffix of its sort key (fonctionnel/presentation/tri-et-navigation-par-initiale.md).
        await AssertPlacedAsync("series", series.Id, "M", async query =>
            (await GetAsync<SeriesAdminList>($"/admin/series?{query}")).Series.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task Author_IsOnThePageOfItsList_UnderTheEntryOfTheirLastName()
    {
        var author = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Remi{_marker}", "Georges", null, null, null));

        await AssertPlacedAsync("authors", author.Id, "R", async query =>
            (await GetAsync<Page<AuthorAdminListItem>>($"/admin/authors?{query}")).Items.Select(row => row.Id));
    }

    [Fact]
    public async Task Publisher_IsOnThePageOfItsList()
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Dargaud {_marker}", null, []));

        await AssertPlacedAsync("publishers", publisher.Id, "D", async query =>
            (await GetAsync<Page<PublisherAdminListItem>>($"/admin/publishers?{query}")).Items.Select(row => row.Id));
    }

    [Fact]
    public async Task Genre_IsOnThePageOfItsList()
    {
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Épopée {_marker}"));

        await AssertPlacedAsync("genres", genre.Id, "E", async query =>
            (await GetAsync<Page<GenreAdminListItem>>($"/admin/genres?{query}")).Items.Select(row => row.Id));
    }

    [Fact]
    public async Task SavedSearch_IsOnThePageOfItsList()
    {
        var search = await PostAsync<SavedSearchForm>("/admin/saved-searches", new SavedSearchContent(
            $"Éditions {_marker}", null, EntityKind.Edition, new Contracts.Search.SearchCriterion("isbn", Contracts.Search.SearchComparison.IsSet), []));

        await AssertPlacedAsync("saved-searches", search.Id, "E", async query =>
            (await GetAsync<Page<SavedSearchAdminListItem>>($"/admin/saved-searches?{query}")).Items.Select(row => row.Id));
    }

    [Fact]
    public async Task Universe_IsOnThePageOfItsList_InTheOrderOfTheHierarchy_WithoutEntry()
    {
        var parent = await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Zénith {_marker}", null, null));
        await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Aube {_marker}", null, parent.Id));
        var universe = await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Brume {_marker}", null, parent.Id));

        var position = await PositionAsync("universes", universe.Id, underEntry: false);

        Assert.Null(position.Entry);
        Assert.Contains(universe.Id,
            (await GetAsync<Page<UniverseAdminListItem>>($"/admin/universes?page={position.Page}&pageSize={PageSize}")).Items.Select(row => row.Id));
    }

    [Fact]
    public async Task PurchaseIntent_IsOnThePageOfItsList_UnderTheEntryOfItsAlbum()
    {
        var album = await CreateAlbumAsync($"Vortex {_marker}", null);
        var intents = await PostAsync<PurchaseIntentsForm>(
            $"/admin/albums/{album.Id}/purchase-intents",
            new CreatePurchaseIntentRequest(null, (await GetAsync<AlbumForm>($"/admin/albums/{album.Id}")).Version));
        var intent = Assert.Single(intents.Intents);

        await AssertPlacedAsync("purchase-intents", intent.Id, "V", async query =>
            (await GetAsync<PurchaseIntentAdminList>($"/admin/purchase-intents?{query}")).Intents.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task Edition_IsOnThePageOfItsList_UnderTheEntryOfItsAlbum()
    {
        var album = await CreateAlbumAsync($"Xylophage {_marker}", null);
        var publisher = await CreatePublisherAsync();
        await CreateOwnedEditionAsync(album.Id, publisher.Id, null, 2001);
        await CreateOwnedEditionAsync(album.Id, publisher.Id, null, 2002);
        var edition = await CreateOwnedEditionAsync(album.Id, publisher.Id, null, 2003);

        await AssertPlacedAsync("editions", edition.Id, "X", async query =>
            (await GetAsync<EditionAdminList>($"/admin/editions?{query}")).Editions.Items.Select(row => row.Edition.Id));
    }

    [Fact]
    public async Task Edition_TargetedByAnIntent_IsNotFoundInTheListOfTheEditions()
    {
        // The list of the editions presents those of the collection only, an edition targeted being one of the intents.
        var album = await CreateAlbumAsync($"Yole {_marker}", null);
        var targeted = await CreateIntendedEditionAsync(album.Id, (await CreatePublisherAsync()).Id, null);

        var response = await _client.GetAsync($"/admin/editions/{targeted}/list-position");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    [Fact]
    public async Task EditionWithAnInconsistentIsbn_IsOnThePageOfTheListOfTheIsbnToCheck_EveryErrorPresented()
    {
        var album = await CreateAlbumAsync($"Wapiti {_marker}", null);
        var publisher = await CreatePublisherAsync();
        await CreateOwnedEditionAsync(album.Id, publisher.Id, InconsistentIsbn, 2001);
        // An edition targeted by an intent is one of the errors of the list as well as an owned one.
        await CreateIntendedEditionAsync(album.Id, publisher.Id, InconsistentIsbn);
        var edition = await CreateOwnedEditionAsync(album.Id, publisher.Id, InconsistentIsbn, 2003);

        await AssertPlacedAsync("editions/invalid-isbns", edition.Id, "W", async query =>
            (await GetAsync<InvalidIsbnList>($"/admin/editions/invalid-isbns?state=All&{query}")).Editions.Items.Select(row => row.Edition.Id));
    }

    [Fact]
    public async Task EditionWithAConsistentIsbn_IsNotFoundInTheListOfTheIsbnToCheck()
    {
        var album = await CreateAlbumAsync($"Wombat {_marker}", null);
        var edition = await CreateOwnedEditionAsync(album.Id, (await CreatePublisherAsync()).Id, ConsistentIsbn, 2001);

        var response = await _client.GetAsync($"/admin/editions/invalid-isbns/{edition.Id}/list-position");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    [Fact]
    public async Task Record_ThatNoLongerExists_IsNotFound()
    {
        var response = await _client.GetAsync($"/admin/genres/{Guid.NewGuid()}/list-position");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    // Under its own entry, then in the whole list: each time, the page given is one whose rows show the record.
    private async Task AssertPlacedAsync(string list, Guid id, string entry, Func<string, Task<IEnumerable<Guid>>> rows)
    {
        var underEntry = await PositionAsync(list, id, underEntry: true);
        Assert.Equal(entry, underEntry.Entry);
        Assert.Contains(id, await rows($"entry={Uri.EscapeDataString(entry)}&page={underEntry.Page}&pageSize={PageSize}"));

        var whole = await PositionAsync(list, id, underEntry: false);
        Assert.Equal(entry, whole.Entry);
        Assert.Contains(id, await rows($"page={whole.Page}&pageSize={PageSize}"));
    }

    private Task<ListPosition> PositionAsync(string list, Guid id, bool underEntry) =>
        GetAsync<ListPosition>($"/admin/{list}/{id}/list-position?underEntry={underEntry}&pageSize={PageSize}");

    private async Task<T> GetAsync<T>(string uri) => (await _client.GetFromJsonAsync<T>(uri))!;

    private Task<SeriesForm> CreateSeriesAsync(string title) =>
        PostAsync<SeriesForm>("/admin/series", new SeriesContent(title, null, null, null, false, false, false, null, null, NoTemplate, [], [], []));

    private Task<AlbumForm> CreateAlbumAsync(string? title, Guid? seriesId) =>
        PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            title, null, seriesId, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));

    private Task<PublisherForm> CreatePublisherAsync() => PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Casterman {Guid.NewGuid():N}", null, []));

    private async Task<EditionForm> CreateOwnedEditionAsync(Guid albumId, Guid publisherId, string? isbn, int year) =>
        await PostAsync<EditionForm>(
            $"/admin/albums/{albumId}/editions",
            new CreateEditionRequest(
                new EditionContent(publisherId, null, year, isbn, null, null, null, null, null, null, false, true, null,
                    AcquisitionMode.Purchase, false, null, null, null, false, null, null, null, null),
                await GetAlbumVersionAsync(albumId)));

    // The identifier of the edition the new intent targets.
    private async Task<Guid> CreateIntendedEditionAsync(Guid albumId, Guid publisherId, string? isbn)
    {
        var form = await PostAsync<PurchaseIntentsForm>(
            $"/admin/albums/{albumId}/purchase-intents",
            new CreatePurchaseIntentRequest(
                new PurchaseIntentEditionContent(publisherId, null, null, isbn, null, null, null, null, null, null, true),
                await GetAlbumVersionAsync(albumId)));
        return Assert.Single(form.Intents).EditionId!.Value;
    }

    private async Task<uint> GetAlbumVersionAsync(Guid albumId) => (await GetAsync<AlbumForm>($"/admin/albums/{albumId}")).Version;

    private async Task<TForm> PostAsync<TForm>(string uri, object request)
    {
        var response = await _client.PostAsJsonAsync(uri, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
