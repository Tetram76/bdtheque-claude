using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Contracts.Admin;

/// <summary>
/// A saved search as its administration form edits it (fonctionnel/recherche-avancee/recherches-enregistrees.md), with the dates
/// of the record, which the form presents.
/// </summary>
/// <param name="Version">Version of the search, sent back with any modification or deletion.</param>
public sealed record SavedSearchForm(Guid Id, SavedSearchContent Content, DateTimeOffset CreatedAt, DateTimeOffset ModifiedAt, uint Version);

/// <summary>
/// Everything the administrator edits on a saved search, sent to create it, and sent whole to modify it:
/// renaming it, describing it, changing its criteria or its variable conditions.
/// </summary>
/// <param name="Name">Under which the search is offered in the consultation, unique ignoring case and accents.</param>
/// <param name="Description">What the search retains, as the administrator describes it; <c>null</c> without any.</param>
/// <param name="Entity">The entity the search returns, whose schema the criteria follow.</param>
/// <param name="Criteria">
/// What the records must satisfy, as for an advanced search; the variable conditions are saved without their
/// values, which the replay gives, those sent being removed.
/// </param>
/// <param name="Variables">
/// The variable conditions, each by its JSON pointer (RFC 6901) into the criteria, as they are written in JSON:
/// a criterion that takes a value (e.g. <c>/conditions/1</c>), or the number of records of a link
/// (e.g. <c>/conditions/0/quantifier</c>). A condition without value, or comparing two data, is never variable.
/// </param>
public sealed record SavedSearchContent(
    string Name, string? Description, EntityKind Entity, SearchCondition Criteria, IReadOnlyList<string> Variables);

/// <param name="Version">Version of the search the form was read at.</param>
public sealed record UpdateSavedSearchRequest(SavedSearchContent Content, uint Version);
