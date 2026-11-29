namespace Bdtheque.Contracts.Admin;

/// <summary>
/// Where a record stands in its list of the administration without search nor filter (visuel/listes/principes-communs.md,
/// fiche enregistrée): what the list placed on the record just saved opens on.
/// </summary>
/// <param name="Entry">
/// The entry of the navigation by initial the record is filed under; <c>null</c> for a list without navigation (the universes).
/// </param>
/// <param name="Page">
/// The page, from 1, whose rows show the record: in the list under <paramref name="Entry"/> when asked for, in the whole
/// list otherwise.
/// </param>
public sealed record ListPosition(string? Entry, int Page);
