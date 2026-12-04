using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;

namespace Bdtheque.Contracts.Search;

/// <summary>The criteria of an advanced search of <paramref name="Entity"/>, whose designated records a client names.</summary>
public sealed record SearchDesignationsRequest(EntityKind Entity, SearchCondition Criteria);

/// <summary>
/// A record criteria designate by its identifier (e.g. « Série est l'une de … »), with what its label is built from, for a client
/// to present it by name: the criteria themselves carry only identifiers.
/// </summary>
public sealed record SearchDesignation(EntityKind Kind, Guid Id, RecordLabel Label);
