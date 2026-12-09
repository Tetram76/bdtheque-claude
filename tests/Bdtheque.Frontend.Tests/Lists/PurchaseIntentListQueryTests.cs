using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// The criteria of the list of the purchase intents of the administration, carried by its address: what differs from the list
/// of the albums (AlbumListQueryTests), its paths, the navigation by initial of its albums, the cross filters of the albums
/// without the possession, no merge, and the functions of its actions.
/// </summary>
public sealed class PurchaseIntentListQueryTests
{
    private static readonly Guid Intent = Guid.Parse("01900000-0000-7000-8000-000000000003");

    [Fact]
    public void Href_CarriesTheSearchTheEntryAndThePage()
    {
        Assert.Equal(
            $"{AppPaths.AdminPurchaseIntents}?q=Tintin&entry=B&page=2", new PurchaseIntentListQuery(Text: "Tintin", Entry: "B", Page: 2).Href());
        Assert.Equal(AppPaths.AdminPurchaseIntents, new PurchaseIntentListQuery().Href());
        Assert.Equal(0, new PurchaseIntentListQuery(Text: "Tintin").ActiveFilterCount);
    }

    [Fact]
    public void Href_CarriesTheFiltersOfTheAlbums_UnderTheNamesOfThePublicList()
    {
        // Those of the public list of the intents, the possession excepted (visuel/listes/liste-par-liste.md, #713).
        var query = new PurchaseIntentListQuery(SeriesId: Intent, GenreId: Intent, FiltersOpen: true);

        Assert.Equal($"{AppPaths.AdminPurchaseIntents}?seriesId={Intent}&genreId={Intent}&filters=open", query.Href());
        Assert.Equal(2, query.ActiveFilterCount);
        Assert.Equal($"/admin/purchase-intents?seriesId={Intent}&genreId={Intent}&page=1&pageSize=50", query.ApiPath());
        Assert.Equal(query, PurchaseIntentListQuery.Parse(new Uri($"http://frontend{query.Href()}").Query));
        // « Tout effacer » keeps the search and the entry.
        Assert.Equal(new PurchaseIntentListQuery(Text: "Tintin", Entry: "T"), (query with { Text = "Tintin", Entry = "T" }).WithoutFilters());
    }

    [Fact]
    public void ApiPath_AsksThePageOfTheListOfTheIntents()
    {
        Assert.Equal(
            "/admin/purchase-intents?q=Tintin&entry=B&page=1&pageSize=50",
            new PurchaseIntentListQuery(Text: "Tintin", Entry: "B", Delete: Intent).ApiPath());
    }

    [Fact]
    public void Parse_ReadsBackTheAddressOfTheList_LeavingOutWhatItCannotRead_AMergeAmongThem()
    {
        var query = new PurchaseIntentListQuery(Text: "Tintin", Entry: "B", Page: 3, Delete: Intent);

        Assert.Equal(query, PurchaseIntentListQuery.Parse(new Uri($"http://frontend{query.Href()}").Query));
        // An intent is no record to merge, and the possession is no filter of the list.
        Assert.Equal(new PurchaseIntentListQuery(), PurchaseIntentListQuery.Parse($"?merge={Intent}&entry=AB&state=InCollection&albumId={Intent}"));
    }

    [Theory]
    [InlineData("q=Tintin", "admin.purchase-intents.search", "q=Tintin")]
    [InlineData("seriesId=01900000-0000-7000-8000-000000000003", "admin.purchase-intents.filter", "seriesId=01900000-0000-7000-8000-000000000003")]
    [InlineData("q=Tintin&entry=B", "admin.purchase-intents.initial", "q=Tintin&entry=B")]
    [InlineData("q=Tintin&entry=B&form=search", "admin.purchase-intents.search", "q=Tintin&entry=B")]
    [InlineData("q=Tintin&page=2", "admin.purchase-intents.page", "q=Tintin&page=2")]
    [InlineData("delete=01900000-0000-7000-8000-000000000003", "admin.purchase-intents.removal", "intent=01900000-0000-7000-8000-000000000003")]
    public void Action_IsThatOfTheListOfTheIntents(string address, string function, string parameters)
    {
        var action = PurchaseIntentListQuery.Parse(address).Action!.Value;

        Assert.Equal((function, parameters), (action.Function.Key, action.Parameters));
        Assert.Contains(action.Function, AudienceFunctions.Followed);
    }

    [Fact]
    public void Action_OfTheWholeList_IsNone()
    {
        Assert.Null(new PurchaseIntentListQuery().Action);
    }
}
