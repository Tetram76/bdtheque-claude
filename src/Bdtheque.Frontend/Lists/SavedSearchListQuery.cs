using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The criteria of the list of the saved searches of the administration (visuel/listes/liste-par-liste.md), which its address
/// carries (<see cref="AdminListQuery"/>): its search, on the name, and its navigation by initial, without filters; a saved
/// search is deleted from its row, never merged, and modified on the screen of the advanced search.
/// </summary>
public sealed record SavedSearchListQuery(
    string? Text = null,
    string? Entry = null,
    int Page = 1,
    Guid? Delete = null) : AdminListQuery(Text, Entry, Page, FiltersOpen: false, Delete, Merge: null, MergeText: null)
{
    private static readonly ListFunctions SavedSearchFunctions = new(
        "saved", AudienceFunctions.AdminSavedSearchesSearch, Filter: null, AudienceFunctions.AdminSavedSearchesInitial,
        AudienceFunctions.AdminSavedSearchesPage, AudienceFunctions.AdminSavedSearchesDeletion, Merge: null);

    protected override string Path => AppPaths.AdminSavedSearches;

    protected override string ApiRoute => "/admin/saved-searches";

    protected override ListFunctions Functions => SavedSearchFunctions;

    protected override IEnumerable<(string Name, object? Value)> Filters => [];

    /// <inheritdoc cref="AdminListQuery.Address"/>
    public static SavedSearchListQuery Parse(string query)
    {
        var address = new Address(query);
        return new SavedSearchListQuery(address.Search, address.Entry, address.Page, address.Delete) { Saved = address.Saved };
    }
}
