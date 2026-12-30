using Bdtheque.Contracts.Enums;

namespace Bdtheque.Frontend.Components.Merge;

/// <summary>What the merge presents of a record above its values (visuel/fusion/fusion-de-deux-fiches.md).</summary>
/// <param name="Kind">Its type, which the mention of its last modification agrees with (« modifiée le » for a series).</param>
/// <param name="Name">The name of the record, as its list names it.</param>
/// <param name="Links">What is attached to it (« crédité sur 2 séries · 24 albums »), if anything (<see cref="MergeTexts.Head"/>).</param>
/// <param name="ModifiedAt">Its last modification, with what is attached to it.</param>
public sealed record MergeRecordHead(EntityKind Kind, string Name, string? Links, DateTimeOffset ModifiedAt);
