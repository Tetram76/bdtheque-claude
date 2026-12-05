using Bdtheque.Contracts.Enums;

namespace Bdtheque.Contracts.Search;

/// <summary>A saved search, as the consultation offers it to be replayed (fonctionnel/recherche-avancee/recherches-enregistrees.md).</summary>
/// <param name="Description">What the search retains, as the administrator describes it; <c>null</c> without any.</param>
/// <param name="Entity">The entity the search returns.</param>
public sealed record SavedSearchListItem(Guid Id, string Name, string? Description, EntityKind Entity);

/// <summary>
/// A saved search, with what its replay asks and what preloads the form of a new search: its criteria,
/// with no link kept to the saved search.
/// </summary>
/// <param name="Criteria">The criteria, each variable condition without values.</param>
/// <param name="Variables">
/// The variable conditions, whose values the replay asks, each by its JSON pointer (RFC 6901) into the criteria: a
/// criterion, or the quantifier of a link that counts its records.
/// </param>
public sealed record SavedSearchDetail(
    Guid Id, string Name, string? Description, EntityKind Entity, SearchCondition Criteria, IReadOnlyList<string> Variables);

/// <summary>The replay of a saved search, whose results are paginated by the query of the request.</summary>
/// <param name="Values">
/// The values of each variable condition, by its JSON pointer, written as the values of the criteria: every one of
/// them receives some, a condition left without values being reported as a value missing
/// (<c>AdvancedSearch.ValueMissing</c>), as by the advanced search.
/// </param>
public sealed record ReplaySavedSearchRequest(IReadOnlyDictionary<string, IReadOnlyList<string>>? Values);

/// <summary>
/// Criteria of an advanced search to optimize (fonctionnel/recherche-avancee/recherches-enregistrees.md): rewritten under
/// another form of the same meaning, more efficient on paper, when they have one.
/// </summary>
/// <param name="Entity">The entity searched, whose schema the criteria follow.</param>
/// <param name="Variables">
/// The variable conditions, by their JSON pointers into the criteria: their values unknown, no rewrite merges, removes or
/// compares them, but they move with the conditions that hold them.
/// </param>
public sealed record OptimizeSearchRequest(EntityKind Entity, SearchCondition Criteria, IReadOnlyList<string>? Variables = null);

/// <summary>The criteria optimized, with the pointers to their variable conditions where they now stand.</summary>
public sealed record OptimizedSearch(SearchCondition Criteria, IReadOnlyList<string> Variables);
