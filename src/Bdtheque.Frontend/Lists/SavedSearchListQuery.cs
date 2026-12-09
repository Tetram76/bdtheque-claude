using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The criteria of the list of the saved searches of the administration (visuel/listes/liste-par-liste.md), which its address
/// carries (<see cref="AdminListQuery"/>): its search, on the name, its navigation by initial, and its filters, on the entity
/// searched and on whether the search has variable conditions; a saved search is deleted from its row, never merged, and
/// modified on the screen of the advanced search.
/// </summary>
/// <param name="Entity">The entity searched (« Recherche des »).</param>
/// <param name="Parameterized">Whether the searches presented have variable conditions (« Paramétrable »); all of them without.</param>
public sealed record SavedSearchListQuery(
    string? Text = null,
    string? Entry = null,
    EntityKind? Entity = null,
    bool? Parameterized = null,
    int Page = 1,
    bool FiltersOpen = false,
    Guid? Delete = null) : AdminListQuery(Text, Entry, Page, FiltersOpen, Delete, Merge: null, MergeText: null)
{
    // The names of the API.
    internal const string EntityName = "entity";
    internal const string ParameterizedName = "parameterized";

    private static readonly ListFunctions SavedSearchFunctions = new(
        "saved", AudienceFunctions.AdminSavedSearchesSearch, AudienceFunctions.AdminSavedSearchesFilter, AudienceFunctions.AdminSavedSearchesInitial,
        AudienceFunctions.AdminSavedSearchesPage, AudienceFunctions.AdminSavedSearchesDeletion, Merge: null);

    protected override string Path => AppPaths.AdminSavedSearches;

    protected override string ApiRoute => "/admin/saved-searches";

    protected override ListFunctions Functions => SavedSearchFunctions;

    protected override IEnumerable<(string Name, object? Value)> Filters =>
        [(EntityName, Entity?.ToString()), (ParameterizedName, YesNo(Parameterized))];

    /// <summary>The list without its filters, back on its first page: « Tout effacer ».</summary>
    public SavedSearchListQuery WithoutFilters() => new(Text, Entry);

    /// <inheritdoc cref="AdminListQuery.Address"/>
    public static SavedSearchListQuery Parse(string query)
    {
        var address = new Address(query);
        return new SavedSearchListQuery(
            address.Search,
            address.Entry,
            address.Enum<EntityKind>(EntityName),
            address.Boolean(ParameterizedName),
            address.Page,
            address.FiltersOpen,
            address.Delete) { Saved = address.Saved, Submitted = address.Submitted };
    }
}
