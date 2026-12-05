using Bdtheque.Domain.Entities;
using Bdtheque.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using DomainEnums = Bdtheque.Domain.Enums;
using EntityKind = Bdtheque.Contracts.Enums.EntityKind;

namespace Bdtheque.Api.Endpoints;

/// <summary>
/// The search, navigation by initial and filters of the list of the saved searches of the administration
/// (visuel/listes/liste-par-liste.md), bound as a whole from the query of its request (<c>[AsParameters]</c>), as those of the
/// other lists: the search is its parameter <c>q</c>, each other criterion that of its name.
/// </summary>
/// <param name="Entity">The entity the searches retained search.</param>
/// <param name="Parameterized">Whether the searches retained have variable conditions; all of them without.</param>
internal sealed record SavedSearchFilters([FromQuery(Name = "q")] string? Text, string? Entry, EntityKind? Entity, bool? Parameterized)
{
    /// <summary>The saved searches found by their name, under the entry of the navigation, then filtered, by name.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An entry that is not one of the navigation: a technical error.</exception>
    public IOrderedQueryable<SavedSearch> Apply(IQueryable<SavedSearch> searches)
    {
        CatalogFilters.EnsureNavigationEntry(Entry);
        searches = searches.WhereContains(Text, s => s.Name);
        if (Entry is not null)
            searches = searches.Where(s => s.NavigationEntry == Entry);
        if (EnumMapping.Map<DomainEnums.EntityKind>(Entity) is { } searched)
            searches = searches.Where(s => s.Entity == searched);
        // The pointers are kept as their JSON array, compared whole: a search without variable condition keeps an empty one.
        var none = SearchVariables.Empty;
        if (Parameterized is { } variable)
            searches = variable ? searches.Where(s => s.Variables != none) : searches.Where(s => s.Variables == none);
        return searches.OrderByEntry(s => s.NavigationEntry).ThenBy(s => s.Name).ThenBy(s => s.Id);
    }
}
