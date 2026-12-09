using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The criteria of the list of the purchase intents of the administration (visuel/listes/liste-par-liste.md), which its address
/// carries (<see cref="AdminListQuery"/>): its search, on the title of the album or of its series, the navigation by initial of
/// its albums, and the cross filters of the public list (<see cref="CatalogPurchaseIntentListQuery"/>), those of the list of the
/// albums applied to the album of each intent, without the possession; an intent is no record to merge, its dialogs being its
/// removal and its conversion into an intent on the whole album, which deletes the edition it targets.
/// </summary>
/// <param name="ToAlbum">The intent on an edition whose conversion into an intent on the whole album the dialog confirms.</param>
public sealed record PurchaseIntentListQuery(
    string? Text = null,
    string? Entry = null,
    Guid? SeriesId = null,
    Guid? AuthorId = null,
    Guid? PublisherId = null,
    Guid? PublisherCollectionId = null,
    Guid? GenreId = null,
    Guid? UniverseId = null,
    int Page = 1,
    bool FiltersOpen = false,
    Guid? Delete = null,
    Guid? ToAlbum = null) : AdminListQuery(Text, Entry, Page, FiltersOpen, Delete, Merge: null, MergeText: null)
{
    internal const string ToAlbumName = "to-album";

    private static readonly ListFunctions PurchaseIntentFunctions = new(
        "intent", AudienceFunctions.AdminPurchaseIntentsSearch, AudienceFunctions.AdminPurchaseIntentsFilter, AudienceFunctions.AdminPurchaseIntentsInitial,
        AudienceFunctions.AdminPurchaseIntentsPage, AudienceFunctions.AdminPurchaseIntentsRemoval, Merge: null);

    protected override string Path => AppPaths.AdminPurchaseIntents;

    protected override string ApiRoute => "/admin/purchase-intents";

    protected override ListFunctions Functions => PurchaseIntentFunctions;

    // The names of the filters in the address, those of the list of the albums, whose filters they are, as in the public list.
    protected override IEnumerable<(string Name, object? Value)> Filters =>
    [
        (AlbumListQuery.SeriesName, SeriesId), (AlbumListQuery.AuthorName, AuthorId), (AlbumListQuery.PublisherName, PublisherId),
        (AlbumListQuery.PublisherCollectionName, PublisherCollectionId), (AlbumListQuery.GenreName, GenreId), (AlbumListQuery.UniverseName, UniverseId),
    ];

    protected override IEnumerable<(string Name, string Value)> EntryParameters =>
        ToAlbum is { } converted ? [(ToAlbumName, converted.ToString())] : [];

    protected override (AudienceFunction Function, string? Parameters)? EntryAction =>
        ToAlbum is { } converted ? (AudienceFunctions.AdminPurchaseIntentsConversion, $"intent={converted}") : null;

    /// <summary>The list without its filters, back on its first page: « Tout effacer ».</summary>
    public PurchaseIntentListQuery WithoutFilters() => new(Text, Entry);

    /// <inheritdoc cref="AdminListQuery.Address"/>
    public static PurchaseIntentListQuery Parse(string query)
    {
        var address = new Address(query);
        return new PurchaseIntentListQuery(
            address.Search,
            address.Entry,
            address.Id(AlbumListQuery.SeriesName),
            address.Id(AlbumListQuery.AuthorName),
            address.Id(AlbumListQuery.PublisherName),
            address.Id(AlbumListQuery.PublisherCollectionName),
            address.Id(AlbumListQuery.GenreName),
            address.Id(AlbumListQuery.UniverseName),
            address.Page,
            address.FiltersOpen,
            address.Delete,
            address.Id(ToAlbumName)) { Saved = address.Saved, Submitted = address.Submitted };
    }
}
