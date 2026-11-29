using System.Net;
using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Frontend.Api;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// The list of the administration back from the saving of one of its records (visuel/listes/principes-communs.md, fiche
/// enregistrée): the address that carries the record, which no link of the list carries further, the action of the list it is
/// not, and the place of the record the list is led to.
/// </summary>
public sealed class SavedRecordPlacementTests
{
    private static readonly Guid Album = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid Series = Guid.Parse("01900000-0000-7000-8000-000000000002");

    [Fact]
    public void SavedHref_CarriesTheRecord_AfterTheCriteriaOfTheList()
    {
        Assert.Equal($"{AppPaths.AdminAlbums}?saved={Album}", AlbumListQuery.All.SavedHref(Album));
        Assert.Equal($"{AppPaths.AdminAlbums}?entry=T&page=2&saved={Album}", (AlbumListQuery.All with { Entry = "T", Page = 2 }).SavedHref(Album));
        Assert.Equal($"{AppPaths.AdminAlbums}?q=lotus&saved={Album}", AdminListQuery.WithSaved($"{AppPaths.AdminAlbums}?q=lotus", Album));
    }

    [Fact]
    public void Saved_IsReadFromTheAddress_AndNoLinkOfTheListCarriesIt()
    {
        var query = AlbumListQuery.Parse($"?entry=T&saved={Album}");

        Assert.Equal(Album, query.Saved);
        Assert.Equal($"{AppPaths.AdminAlbums}?entry=T", query.Href());
        Assert.Equal($"{AppPaths.AdminAlbums}?entry=T&page=3", (query with { Page = 3 }).Href());
        Assert.Equal($"{AppPaths.AdminAlbums}?entry=T", query.LeftHref());
    }

    [Fact]
    public void Saved_IsReadByEveryListWhoseRecordsLeadBackToIt()
    {
        Assert.Equal(Album, SeriesListQuery.Parse($"?saved={Album}").Saved);
        Assert.Equal(Album, AuthorListQuery.Parse($"?saved={Album}").Saved);
        Assert.Equal(Album, PublisherListQuery.Parse($"?saved={Album}").Saved);
        Assert.Equal(Album, GenreListQuery.Parse($"?saved={Album}").Saved);
        Assert.Equal(Album, UniverseListQuery.Parse($"?saved={Album}").Saved);
        Assert.Equal(Album, PurchaseIntentListQuery.Parse($"?saved={Album}").Saved);
    }

    [Fact]
    public void ReturnAfterTheSaving_IsNoActionOfTheList()
    {
        Assert.Null(AlbumListQuery.Parse($"?entry=T&page=2&saved={Album}").Action);
        Assert.NotNull(AlbumListQuery.Parse("?entry=T&page=2").Action);
    }

    [Fact]
    public void LeftHref_LeavesOutWhatTheAddressOpensOverTheList()
    {
        Assert.Equal($"{AppPaths.AdminAlbums}?q=lotus", (AlbumListQuery.All with { Text = "lotus", Delete = Album, FiltersOpen = true }).LeftHref());
        Assert.Equal($"{AppPaths.AdminAuthors}?entry=H", AuthorListQuery.Parse($"?entry=H&edit={Album}").LeftHref());
    }

    [Fact]
    public void ListPositionApiPath_AsksUnderTheEntryOnlyForAListBrowsedByInitial()
    {
        Assert.Equal($"/admin/albums/{Album}/list-position?underEntry=false&pageSize=50", AlbumListQuery.All.ListPositionApiPath(Album));
        Assert.Equal(
            $"/admin/albums/{Album}/list-position?underEntry=true&pageSize=50", (AlbumListQuery.All with { Entry = "T" }).ListPositionApiPath(Album));
    }

    [Fact]
    public async Task List_BrowsedByInitial_IsLedUnderTheEntryOfTheRecord_OnItsPage()
    {
        var api = Api(new ListPosition("R", 3));

        Assert.Equal(
            $"{AppPaths.AdminAlbums}?entry=R&page=3&saved={Album}",
            await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?entry=H&saved={Album}")));
    }

    [Fact]
    public async Task List_WithoutEntry_StaysWithoutOne_OnThePageOfTheRecord()
    {
        var api = Api(new ListPosition("R", 2));

        Assert.Equal($"{AppPaths.AdminAlbums}?page=2&saved={Album}", await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?saved={Album}")));
    }

    [Fact]
    public async Task List_AlreadyOnThePlaceOfTheRecord_IsNotLedElsewhere()
    {
        var api = Api(new ListPosition("R", 2));

        Assert.Null(await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?entry=R&page=2&saved={Album}")));
    }

    // A list is narrowed by its search or a filter, whatever its form; the navigation by initial is no filter.
    [Fact]
    public async Task List_NarrowedBySearchOrFilter_KeepsItsCriteriaAndItsPage_WithoutAskingThePlace()
    {
        var api = new ApiClient(new HttpClient(new StubHandler(_ => throw new InvalidOperationException("No place is asked.")))
        {
            BaseAddress = new Uri("http://api"),
        });

        Assert.Null(await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?q=lotus&page=2&saved={Album}")));
        Assert.Null(await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?entry=H&seriesId={Series}&saved={Album}")));
    }

    [Fact]
    public async Task Record_DeletedMeanwhile_LeavesTheListAsAsked()
    {
        var api = new ApiClient(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)))
        {
            BaseAddress = new Uri("http://api"),
        });

        Assert.Null(await SavedRecordPlacement.PlaceAsync(api, AlbumListQuery.Parse($"?entry=H&saved={Album}")));
    }

    [Fact]
    public async Task List_WithoutReturn_IsNotPlaced()
    {
        Assert.Null(await SavedRecordPlacement.PlaceAsync(Api(new ListPosition("R", 2)), AlbumListQuery.Parse("?entry=H")));
    }

    private static ApiClient Api(ListPosition position) =>
        new(new HttpClient(new StubHandler(request =>
        {
            Assert.Equal($"/admin/albums/{Album}/list-position", request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(position) };
        }))
        {
            BaseAddress = new Uri("http://api"),
        });

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
