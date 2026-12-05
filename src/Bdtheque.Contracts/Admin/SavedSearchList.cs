using Bdtheque.Contracts.Enums;

namespace Bdtheque.Contracts.Admin;

/// <summary>A saved search as a row of the list of the administration presents it (visuel/listes/liste-par-liste.md).</summary>
/// <param name="Description">What the search retains, under its name; <c>null</c> without any.</param>
/// <param name="Entity">The entity the search returns, its column « Recherche des ».</param>
/// <param name="Version">Version of the search, sent back with its deletion.</param>
public sealed record SavedSearchAdminListItem(
    Guid Id, string Name, string? Description, EntityKind Entity, DateTimeOffset ModifiedAt, uint Version);
