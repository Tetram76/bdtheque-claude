using Bdtheque.Contracts.Admin;
using Bdtheque.Frontend.Api;

namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The list of the administration placed on the record just saved (visuel/listes/principes-communs.md, fiche enregistrée),
/// written once for every list: a list neither searched nor filtered opens on the page whose rows show the record, under the
/// entry of its initial as saved when it was browsed by initial; a narrowed list keeps its criteria and its page.
/// </summary>
public static class SavedRecordPlacement
{
    /// <summary>
    /// The address the list back from a saving (<see cref="SavedRecordListQuery.Saved"/>) is to be led to; none when it already
    /// presents the place of the record, when it is narrowed, or when the record no longer exists (deleted meanwhile), the
    /// list being then presented as asked.
    /// </summary>
    /// <exception cref="ApiProblemException">The position could not be read for another reason, as the list itself.</exception>
    public static async Task<string?> PlaceAsync(ApiClient api, SavedRecordListQuery query, CancellationToken cancellationToken = default)
    {
        if (query is not { Saved: { } saved, IsNarrowed: false })
            return null;

        ListPosition position;
        try
        {
            position = await api.GetAsync<ListPosition>(query.ListPositionApiPath(saved), cancellationToken);
        }
        catch (ApiProblemException exception) when (exception.Problem.Status == StatusCodes.Status404NotFound)
        {
            return null;
        }

        // Browsed by initial, the list stays so, under the entry of the record; without entry, it stays without one.
        var placed = query.At(query.Entry is null ? null : position.Entry, position.Page);
        return placed == query ? null : placed.SavedHref(saved);
    }
}
