using Bdtheque.Contracts.Admin;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// The criteria of the list of the ISBN to check, carried by its address: those of the list of the editions
/// (EditionListQueryTests), and the state of the errors it presents, those to correct by default, which is no filter.
/// </summary>
public sealed class InvalidIsbnListQueryTests
{
    private static readonly Guid Album = Guid.Parse("01900000-0000-7000-8000-000000000001");

    [Fact]
    public void Href_CarriesTheStateFirstAmongItsFilters_TheErrorsToCorrectByDefaultBeingLeftOut()
    {
        var query = new InvalidIsbnListQuery(Text: "978-2", Entry: "L", State: InvalidIsbnState.All, AlbumId: Album, Page: 2);

        Assert.Equal($"{AppPaths.AdminInvalidIsbns}?q=978-2&entry=L&state=All&albumId={Album}&page=2", query.Href());
        Assert.Equal(AppPaths.AdminInvalidIsbns, new InvalidIsbnListQuery(State: InvalidIsbnState.ToCorrect).Href());
    }

    [Theory]
    // The errors to correct, by default, are a filter applied, left out of the address; every error alone filters nothing
    // (visuel/listes/liste-par-liste.md, filtre « État » par défaut).
    [InlineData(null, 2)]
    [InlineData(InvalidIsbnState.ToCorrect, 2)]
    [InlineData(InvalidIsbnState.Accepted, 2)]
    [InlineData(InvalidIsbnState.All, 1)]
    public void ActiveFilterCount_CountsTheStateUnlessEveryErrorIsPresented(InvalidIsbnState? state, int count)
    {
        Assert.Equal(count, new InvalidIsbnListQuery(State: state, AlbumId: Album).ActiveFilterCount);
    }

    [Fact]
    // A search alone, under the state by default, is a search, as the control used.
    public void Action_OfASearchUnderTheStateByDefault_IsTheSearch()
    {
        Assert.Equal("admin.invalid-isbns.search", InvalidIsbnListQuery.Parse("q=978").Action!.Value.Function.Key);
    }

    // The edition just saved, whose entry form opened from the list leads back to it (visuel/listes/principes-communs.md, fiche
    // enregistrée, #715): read from the address, never written in the links of the list, and no action of the list.
    [Fact]
    public void Saved_ReadFromTheAddress_NeitherInTheLinksNorAnAction()
    {
        var edition = Guid.Parse("01900000-0000-7000-8000-000000000001");

        var query = InvalidIsbnListQuery.Parse($"state=All&saved={edition}");

        Assert.Equal(edition, query.Saved);
        Assert.Equal($"{AppPaths.AdminInvalidIsbns}?state=All", query.Href());
        Assert.Null(query.Action);
        Assert.Equal($"/admin/editions/invalid-isbns/{edition}/list-position?underEntry=false&pageSize=50", query.ListPositionApiPath(edition));
    }

    [Fact]
    public void ApiPath_AsksThePageOfTheListOfTheIsbnToCheck()
    {
        var query = new InvalidIsbnListQuery(Text: "978", State: InvalidIsbnState.Accepted);

        Assert.Equal("/admin/editions/invalid-isbns?q=978&state=Accepted&page=1&pageSize=50", query.ApiPath());
    }

    [Theory]
    [InlineData("?state=All", InvalidIsbnState.All)]
    [InlineData("?state=Accepted", InvalidIsbnState.Accepted)]
    [InlineData("?state=ToCorrect", InvalidIsbnState.ToCorrect)]
    [InlineData("?state=2", InvalidIsbnState.ToCorrect)]
    [InlineData("?state=nope", InvalidIsbnState.ToCorrect)]
    [InlineData("", InvalidIsbnState.ToCorrect)]
    public void Parse_ReadsTheStateByItsName_TheErrorsToCorrectOtherwise(string address, InvalidIsbnState shown)
    {
        Assert.Equal(shown, InvalidIsbnListQuery.Parse(address).ShownState);
    }

    [Fact]
    public void Parse_ReadsBackTheAddressOfTheList()
    {
        var query = new InvalidIsbnListQuery(Text: "978-2", Entry: "L", State: InvalidIsbnState.All, AlbumId: Album, Page: 3, FiltersOpen: true);

        Assert.Equal(query, InvalidIsbnListQuery.Parse(new Uri($"http://frontend{query.Href()}").Query));
    }

    [Theory]
    [InlineData("q=978-2", "admin.invalid-isbns.search", "q=978-2")]
    [InlineData("q=978-2&entry=L", "admin.invalid-isbns.initial", "q=978-2&entry=L")]
    [InlineData("q=978-2&entry=L&form=search", "admin.invalid-isbns.search", "q=978-2&entry=L")]
    [InlineData("state=All", "admin.invalid-isbns.filter", "state=All")]
    [InlineData("q=978&page=2", "admin.invalid-isbns.page", "q=978&page=2")]
    public void Action_IsThatOfTheListOfTheIsbnToCheck(string address, string function, string parameters)
    {
        var action = InvalidIsbnListQuery.Parse(address).Action!.Value;

        Assert.Equal((function, parameters), (action.Function.Key, action.Parameters));
        Assert.Contains(action.Function, AudienceFunctions.Followed);
    }

    [Fact]
    public void WithoutFilters_KeepsTheSearchAndTheEntry_PresentingEveryError()
    {
        var query = new InvalidIsbnListQuery(Text: "978-2", Entry: "L", AlbumId: Album, Page: 3);

        Assert.Equal(new InvalidIsbnListQuery(Text: "978-2", Entry: "L", State: InvalidIsbnState.All), query.WithoutFilters());
        Assert.Equal(0, query.WithoutFilters().ActiveFilterCount);
    }
}
