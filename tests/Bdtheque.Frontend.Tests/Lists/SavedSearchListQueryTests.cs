using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// The criteria of the list of the saved searches of the administration, carried by its address: a list without filters, with
/// its navigation by initial, whose searches are created and modified on the screen of the advanced search
/// (fonctionnel/recherche-avancee/recherches-enregistrees.md), its paths and the functions of its actions.
/// </summary>
public sealed class SavedSearchListQueryTests
{
    private static readonly Guid Search = Guid.Parse("01900000-0000-7000-8000-000000000091");

    [Fact]
    public void Href_CarriesTheSearchTheEntryThePage_AndTheDeletion()
    {
        Assert.Equal($"{AppPaths.AdminSavedSearches}?q=pir&entry=P&page=2&delete={Search}", new SavedSearchListQuery("pir", "P", 2, Search).Href());
    }

    [Fact]
    public void Paths_OfTheChangeAndOfTheCreation_LeadToTheScreenOfTheAdministration()
    {
        Assert.Equal("/admin/saved-searches/new", AppPaths.AdminNewSavedSearch);
        Assert.Equal($"/admin/saved-searches/{Search}", AppPaths.AdminEditSavedSearch(Search));
        Assert.Equal(AppPaths.AdminEditSavedSearch(Search), AppPaths.AdminEdit(Contracts.Enums.RecordType.SavedSearch, Search, null));
    }

    [Fact]
    public void ApiPath_AsksThePageOfTheListOfTheSavedSearches()
    {
        Assert.Equal("/admin/saved-searches?q=pir&page=1&pageSize=50", new SavedSearchListQuery(Text: "pir").ApiPath());
    }

    [Fact]
    public void Parse_ReadsBackTheAddressOfTheList()
    {
        var query = new SavedSearchListQuery("pir", "P", 3, Search);

        Assert.Equal(query, SavedSearchListQuery.Parse(new Uri($"http://frontend{query.Href()}").Query));
        Assert.Equal(Search, SavedSearchListQuery.Parse($"?saved={Search}").Saved);
    }

    [Theory]
    [InlineData("q=pir", "admin.saved-searches.search", "q=pir")]
    [InlineData("entry=P", "admin.saved-searches.initial", "entry=P")]
    [InlineData("page=2", "admin.saved-searches.page", "page=2")]
    [InlineData("delete=01900000-0000-7000-8000-000000000091", "admin.saved-searches.deletion", "saved=01900000-0000-7000-8000-000000000091")]
    public void Action_IsThatOfTheListOfTheSavedSearches(string address, string function, string? parameters)
    {
        var action = SavedSearchListQuery.Parse(address).Action!.Value;

        Assert.Equal((function, parameters), (action.Function.Key, action.Parameters));
        Assert.Contains(action.Function, AudienceFunctions.Followed);
    }
}
