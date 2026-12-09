using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Lists;

/// <summary>
/// The criteria of the list of the editions of the administration (visuel/listes/liste-par-liste.md), which its address
/// carries (<see cref="AdminListQuery"/>): its search, on the ISBN, the navigation by initial of its albums, and its cross
/// filters, those of the list of the consultation.
/// </summary>
/// <param name="Move">The dialog of the move of an edition to another album, besides those of every list.</param>
public sealed record EditionListQuery(
    string? Text = null,
    string? Entry = null,
    Guid? SeriesId = null,
    Guid? AlbumId = null,
    Guid? PublisherId = null,
    Guid? PublisherCollectionId = null,
    int Page = 1,
    bool FiltersOpen = false,
    Guid? Delete = null,
    Guid? Merge = null,
    string? MergeText = null,
    EditionMove? Move = null) : AdminListQuery(Text, Entry, Page, FiltersOpen, Delete, Merge, MergeText)
{
    internal const string SeriesName = "seriesId";
    internal const string AlbumName = "albumId";
    internal const string PublisherName = "publisherId";
    internal const string PublisherCollectionName = "publisherCollectionId";

    private static readonly ListFunctions EditionFunctions = new(
        "edition", AudienceFunctions.AdminEditionsSearch, AudienceFunctions.AdminEditionsFilter, AudienceFunctions.AdminEditionsInitial,
        AudienceFunctions.AdminEditionsPage, AudienceFunctions.AdminEditionsDeletion, AudienceFunctions.AdminEditionsMerge);

    protected override string Path => AppPaths.AdminEditions;

    protected override string ApiRoute => "/admin/editions";

    protected override ListFunctions Functions => EditionFunctions;

    protected override IEnumerable<(string Name, object? Value)> Filters =>
        [(SeriesName, SeriesId), (AlbumName, AlbumId), (PublisherName, PublisherId), (PublisherCollectionName, PublisherCollectionId)];

    // The move of an edition to another album, a dialog of a row besides the deletion and the merge
    // (fonctionnel/regles-metier/deplacement-d-une-edition.md).
    protected override IEnumerable<(string Name, string Value)> EntryParameters => Move?.Parameters() ?? [];

    protected override (AudienceFunction Function, string? Parameters)? EntryAction =>
        Move is { } move ? (AudienceFunctions.AdminEditionsMove, move.AudienceParameters) : null;

    /// <summary>The list without its filters, back on its first page: « Tout effacer ».</summary>
    public EditionListQuery WithoutFilters() => new(Text, Entry);

    /// <inheritdoc cref="AdminListQuery.Address"/>
    public static EditionListQuery Parse(string query)
    {
        var address = new Address(query);
        return new EditionListQuery(
            address.Search,
            address.Entry,
            address.Id(SeriesName),
            address.Id(AlbumName),
            address.Id(PublisherName),
            address.Id(PublisherCollectionName),
            address.Page,
            address.FiltersOpen,
            address.Delete,
            address.Merge,
            address.MergeText,
            EditionMove.Of(address.Id(EditionMove.EditionName), address.Text(EditionMove.TextName), address.Id(EditionMove.ToName))) { Saved = address.Saved, Submitted = address.Submitted };
    }
}
