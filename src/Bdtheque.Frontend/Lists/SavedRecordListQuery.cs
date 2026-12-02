namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The criteria of a list of the administration an entry form leads back to (visuel/listes/principes-communs.md, fiche
/// enregistrée): those of every list (<see cref="ListQuery"/>), and the record just saved its address carries, which the list is
/// placed on and signals. Written once for every such list, whether dialogs open over it (<see cref="AdminListQuery"/>) or not
/// (the list of the ISBN to check).
/// </summary>
public abstract record SavedRecordListQuery(string? Text, string? Entry, int Page, bool FiltersOpen)
    : ListQuery(Text, Entry, Page, FiltersOpen)
{
    internal const string SavedName = "saved";

    /// <summary>
    /// The record just saved, whose saving led back to the list (visuel/listes/principes-communs.md, fiche enregistrée): the
    /// list is placed on it, unless narrowed, and signals its row. Only the return after the saving carries it
    /// (<see cref="SavedHref(Guid)"/>): no link of the list does, so that the signal goes with the first step taken from it.
    /// </summary>
    public Guid? Saved { get; init; }

    protected sealed override bool IsReturnAfterSaving => Saved is not null;

    /// <summary>The address of the list with these criteria, back from the saving of <paramref name="saved"/>.</summary>
    public string SavedHref(Guid saved) => WithSaved(Href(), saved);

    /// <summary>
    /// The address of a list, <paramref name="listHref"/> as the user left it (<see cref="ListMemory"/>), back from the saving
    /// of <paramref name="saved"/>: where an entry form saved on a page of its own leads.
    /// </summary>
    public static string WithSaved(string listHref, Guid saved) =>
        $"{listHref}{(listHref.Contains('?', StringComparison.Ordinal) ? '&' : '?')}{SavedName}={saved}";

    /// <summary>
    /// Where the record <paramref name="saved"/> stands in the list without search nor filter, in the API: under its own entry
    /// for a list browsed by initial, in the whole list otherwise, in pages of the size of the list.
    /// </summary>
    public string ListPositionApiPath(Guid saved) =>
        $"{ApiRoute}/{saved}/list-position?underEntry={(Entry is not null ? "true" : "false")}&pageSize={PageSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>The list at <paramref name="entry"/> of the navigation and at <paramref name="page"/>, its other criteria kept.</summary>
    public SavedRecordListQuery At(string? entry, int page) => this with { Entry = entry, Page = page };

    /// <inheritdoc cref="ListQuery.Address"/>
    /// <remarks>The record just saved, besides the criteria of every list.</remarks>
    protected new class Address(string query) : ListQuery.Address(query)
    {
        public Guid? Saved => Id(SavedName);
    }
}
