using System.Linq.Expressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Domain.Common;
using Bdtheque.Domain.Entities;
using Microsoft.EntityFrameworkCore.Query;
using ContractEnums = Bdtheque.Contracts.Enums;
using DomainEnums = Bdtheque.Domain.Enums;

namespace Bdtheque.Api.Endpoints;

/// <summary>
/// Expressions shared by the lists and records of the consultation — what the labels of an album and of
/// an edition are built from, the summary of an edition targeted by an intent, the card of an album, the cover of an album or of an edition, the membership
/// of the collection, the purchase intents, the order of the albums —, written once and inserted into each query
/// (choix-implementation/api/recherche.md).
/// </summary>
/// <remarks>
/// EF Core translates an expression tree, never the call of a C# method: a query calls the shared
/// expressions through the marker methods below, which <see cref="Expand{TSource, TResult}"/> replaces
/// by the expression they stand for.
/// </remarks>
internal static class CatalogExpressions
{
    /// <summary>Marker of <see cref="CollectionMembership.IsOwned"/>, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static bool IsOwned(this Edition edition) => throw NotExpanded();

    /// <summary>Marker of a purchase intent as presented, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static PurchaseIntentItem ToItem(this PurchaseIntent intent) => throw NotExpanded();

    /// <summary>Marker of the purchase intent targeting the edition, if any, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static PurchaseIntentItem? PurchaseIntentOf(this Edition edition) => throw NotExpanded();

    /// <summary>Marker of the entry of a universe, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static UniverseListItem ToListItem(this Universe universe) => throw NotExpanded();

    /// <summary>
    /// Marker of an album of the genre, its own or that of its series (fonctionnel/regles-metier/genres-et-univers-d-un-album.md),
    /// for <see cref="Expand{TSource, TResult}"/> only.
    /// </summary>
    public static bool IsOfGenre(this Album album, Guid genreId) => throw NotExpanded();

    /// <summary>Marker of a series of the genre, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static bool IsOfGenre(this Series series, Guid genreId) => throw NotExpanded();

    /// <summary>Marker of contributions as presented, by role then by author, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static IEnumerable<ContributionItem> ToItems(this IEnumerable<Contribution> contributions) => throw NotExpanded();

    /// <summary>Marker of the roles an author holds among contributions, in role order, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static List<ContractEnums.ContributionRole> RolesOf(this IEnumerable<Contribution> contributions, Guid authorId) =>
        throw NotExpanded();

    /// <summary>Marker of the summary of an album, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static AlbumSummary ToSummary(this Album album) => throw NotExpanded();

    /// <summary>Marker of the summary of an edition, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static EditionSummary ToSummary(this Edition edition) => throw NotExpanded();

    /// <summary>
    /// Marker of what the summary of an edition targeted by a purchase intent is built from, for <see cref="Expand{TSource, TResult}"/>
    /// only.
    /// </summary>
    public static EditionTraits ToTraits(this Edition edition) => throw NotExpanded();

    /// <summary>Marker of where an album stands with regard to the collection, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static AlbumCollectionState CollectionState(this Album album) => throw NotExpanded();

    /// <summary>Marker of the card of an album, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static AlbumCard ToCard(this Album album) => throw NotExpanded();

    /// <summary>
    /// Marker of the cover of an album among all its editions, for <see cref="Expand{TSource, TResult}"/> only: the record of an
    /// album and its cards, which present all of them.
    /// </summary>
    public static AlbumCover CoverOf(this Album album) => throw NotExpanded();

    /// <summary>Marker of the cover of an edition, its first one, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static AlbumCover CoverOf(this Edition edition) => throw NotExpanded();

    /// <summary>Marker of the visual of the first cover of an edition, if any, for <see cref="Expand{TSource, TResult}"/> only.</summary>
    public static CoverVisual? CoverVisualOf(this Edition edition) => throw NotExpanded();

    /// <summary>
    /// Marker of the cover of an album among <paramref name="editions"/>, those the context presents
    /// (fonctionnel/regles-metier/couverture-d-un-album.md), for <see cref="Expand{TSource, TResult}"/> only.
    /// </summary>
    public static AlbumCover CoverAmong(this IEnumerable<Edition> editions) => throw NotExpanded();

    /// <summary>
    /// Marker of the authors credited on an album, by role then by sort key, an author credited with several roles once per
    /// role, for <see cref="Expand{TSource, TResult}"/> only: the rows of the lists of the albums.
    /// </summary>
    public static List<AuthorListItem> CreditedAuthors(this Album album) => throw NotExpanded();

    /// <summary>The cover from its visual, or, without any, the generic visual in the shape of the edition it represents.</summary>
    /// <remarks>Built once read: the database stores the colours as numbers, which it does not write in CSS.</remarks>
    private static AlbumCover ToCover(CoverVisual? visual, bool isLandscape) =>
        visual is null ? new AlbumCover(null, null, isLandscape) : new AlbumCover(visual.Id, ToPalette(visual));

    /// <summary>The colours of a cover, from its visual, built once read like a cover.</summary>
    public static CoverPalette? ToPalette(CoverVisual? visual) =>
        visual is null ? null : new CoverPalette(visual.Dominant.ToString(), visual.Deep.ToString(), visual.Accent.ToString());

    /// <summary>The visual of a cover as read: its identifier and its colours.</summary>
    public sealed record CoverVisual(Guid Id, RgbColor Dominant, RgbColor Deep, RgbColor Accent);

    private static readonly Expression<Func<Album, AlbumSummary>> AlbumSummaryOf = a => new AlbumSummary(
        a.Id,
        a.Title,
        a.SeriesId,
        a.Series != null ? a.Series.Title : null,
        EnumMapping.Map<ContractEnums.AlbumType>(a.Type)!.Value,
        a.IsSpecialIssue,
        a.VolumeNumber,
        a.StartVolumeNumber,
        a.EndVolumeNumber,
        a.Editions.Any(e => e.IsOwned()));

    private static readonly Expression<Func<Edition, EditionSummary>> EditionSummaryOf = e => new EditionSummary(
        e.Id,
        e.PublisherId,
        e.Publisher.Name,
        e.PublisherCollectionId,
        e.PublisherCollection != null ? e.PublisherCollection.Name : null,
        e.PublicationYear,
        e.Isbn);

    // The summary of an edition targeted, the same wherever an intent is presented (fonctionnel/regles-metier/intention-d-acquisition.md).
    private static readonly Expression<Func<Edition, EditionTraits>> EditionTraitsOf = e => new EditionTraits(
        EnumMapping.Map<ContractEnums.EditionCategory>(e.Category),
        EnumMapping.Map<ContractEnums.EditionFormat>(e.Format),
        EnumMapping.Map<ContractEnums.BindingType>(e.Binding),
        EnumMapping.Map<ContractEnums.BookOrientation>(e.Orientation),
        EnumMapping.Map<ContractEnums.ReadingDirection>(e.ReadingDirection),
        e.PageCount,
        e.IsColor);

    private static readonly Expression<Func<Album, AlbumCard>> AlbumCardOf = a => new AlbumCard(
        a.ToSummary(),
        EnumMapping.Map<ContractEnums.AlbumRating>(a.Rating),
        a.CoverOf(),
        a.CollectionState());

    private static readonly Expression<Func<Album, AlbumCover>> AlbumCoverOf = a => a.Editions.CoverAmong();

    // fonctionnel/regles-metier/couverture-d-un-album.md, among the editions given: the oldest edition with a cover, by
    // year (PostgreSQL sorts nulls last), then its first cover in the order of its visuals (that of
    // Edition.GetOrderedVisuals). Editions of the same year are told apart by identifier, time-ordered:
    // the first created. Without any cover, the generic visual has the shape of the oldest of these editions, in the same
    // order (fonctionnel/regles-metier/visuel-par-defaut.md), an upright one without edition.
    private static readonly Expression<Func<IEnumerable<Edition>, AlbumCover>> CoverAmongEditions = editions => ToCover(
        editions
            .SelectMany(e => e.Visuals
                .Where(v => v.Type == DomainEnums.VisualType.Cover)
                .Select(v => new { e.PublicationYear, EditionId = e.Id, Visual = v }))
            .OrderBy(c => c.PublicationYear)
            .ThenBy(c => c.EditionId)
            .ThenBy(c => c.Visual.DisplayOrder)
            .ThenBy(c => c.Visual.Id)
            .Select(c => new CoverVisual(c.Visual.Id, c.Visual.Palette.Dominant, c.Visual.Palette.Deep, c.Visual.Palette.Accent))
            .FirstOrDefault(),
        editions
            .OrderBy(e => e.PublicationYear)
            .ThenBy(e => e.Id)
            .Select(e => e.Orientation == DomainEnums.BookOrientation.Landscape)
            .FirstOrDefault());

    private static readonly Expression<Func<Edition, AlbumCover>> EditionCoverOf =
        e => ToCover(e.CoverVisualOf(), e.Orientation == DomainEnums.BookOrientation.Landscape);

    // The first cover of an edition in the order of its visuals (that of Edition.GetOrderedVisuals): an edition
    // represented by its own cover, e.g. in the spotlight of the dashboard.
    private static readonly Expression<Func<Edition, CoverVisual?>> EditionCoverVisualOf = e => e.Visuals
        .Where(v => v.Type == DomainEnums.VisualType.Cover)
        .OrderBy(v => v.DisplayOrder)
        .ThenBy(v => v.Id)
        .Select(v => new CoverVisual(v.Id, v.Palette.Dominant, v.Palette.Deep, v.Palette.Accent))
        .FirstOrDefault();

    // Owned first, whatever its intents; then aimed at by an intent, on the album or on one of its editions, whose
    // intents carry its identifier.
    private static readonly Expression<Func<Album, AlbumCollectionState>> CollectionStateOf = a =>
        a.Editions.Any(e => e.IsOwned())
            ? AlbumCollectionState.InCollection
            : a.PurchaseIntents.Any() ? AlbumCollectionState.PurchaseIntent : AlbumCollectionState.OutsideCollection;

    private static readonly Expression<Func<Album, Guid, bool>> AlbumOfGenre =
        (album, genreId) => album.Genres.Any(g => g.Id == genreId) || album.Series!.Genres.Any(g => g.Id == genreId);

    private static readonly Expression<Func<Series, Guid, bool>> SeriesOfGenre = (series, genreId) => series.Genres.Any(g => g.Id == genreId);

    private static readonly Expression<Func<Universe, UniverseListItem>> UniverseListItemOf =
        u => new UniverseListItem(u.Id, u.Name, u.ParentId, u.Parent != null ? u.Parent.Name : null);

    private static readonly Expression<Func<IEnumerable<Contribution>, IEnumerable<ContributionItem>>> ContributionItemsOf =
        contributions => contributions
            .OrderBy(c => c.Role)
            .ThenBy(c => c.Author.SortKey)
            .ThenBy(c => c.Id)
            .Select(c => new ContributionItem(
                c.Id,
                new AuthorListItem(c.AuthorId, c.Author.LastName, c.Author.FirstName, c.Author.Pseudonym),
                EnumMapping.Map<ContractEnums.ContributionRole>(c.Role)!.Value,
                c.CreatedAt,
                c.ModifiedAt));

    private static readonly Expression<Func<IEnumerable<Contribution>, Guid, List<ContractEnums.ContributionRole>>> RolesOfAuthor =
        (contributions, authorId) => contributions
            .Where(c => c.AuthorId == authorId)
            .OrderBy(c => c.Role)
            .Select(c => EnumMapping.Map<ContractEnums.ContributionRole>(c.Role)!.Value)
            .ToList();

    private static readonly Expression<Func<Album, List<AuthorListItem>>> CreditedAuthorsOf = a => a.Contributions
        .OrderBy(c => c.Role).ThenBy(c => c.Author.SortKey).ThenBy(c => c.AuthorId)
        .Select(c => new AuthorListItem(c.AuthorId, c.Author.LastName, c.Author.FirstName, c.Author.Pseudonym))
        .ToList();

    private static readonly Expression<Func<PurchaseIntent, PurchaseIntentItem>> PurchaseIntentItemOf =
        p => new PurchaseIntentItem(p.Id, p.CreatedAt, p.ModifiedAt);

    // The intents of an album carry its identifier, those on its editions included.
    private static readonly Expression<Func<Edition, PurchaseIntentItem?>> PurchaseIntentOfEdition =
        e => e.Album.PurchaseIntents.Where(p => p.EditionId == e.Id).Select(p => p.ToItem()).FirstOrDefault();

    /// <summary>Replaces every marker method of <paramref name="expression"/> by the expression it stands for.</summary>
    public static Expression<Func<TSource, TResult>> Expand<TSource, TResult>(Expression<Func<TSource, TResult>> expression) =>
        (Expression<Func<TSource, TResult>>)new MarkerExpander().Visit(expression);

    /// <summary>
    /// Keeps the records whose album is filed under <paramref name="entry"/> of the navigation by initial, an album without
    /// a title of its own under the current entry of its series (modele-metier/album.md): the lists of the albums, of the
    /// editions and of the purchase intents, ranged in the order of the albums, share it (visuel/listes/liste-par-liste.md).
    /// All of them for no entry (« Toutes »).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An entry that is not one of the navigation: a technical error.</exception>
    public static IQueryable<T> WhereAlbumEntry<T>(this IQueryable<T> source, Expression<Func<T, Album>> album, string? entry)
    {
        CatalogFilters.EnsureNavigationEntry(entry);
        return entry is null ? source : source.Where(Of(album, Compose(AlbumEntry, e => e == entry)));
    }

    /// <summary>
    /// Sorts by the entry of the navigation by initial, in the order of the navigation: <c>#</c>, then <c>A</c> to
    /// <c>Z</c>, then <c>@</c> in a single block (fonctionnel/presentation/tri-et-navigation-par-initiale.md#entrées-de-la-navigation-par-initiale).
    /// The letters share a rank: the sort key, or the name, that the caller sorts by next, orders them along the French
    /// collation, from which the entry is computed (choix-implementation/api/recherche.md).
    /// </summary>
    public static IOrderedQueryable<T> OrderByEntry<T>(this IQueryable<T> source, Expression<Func<T, string>> entry) =>
        source.OrderBy(Compose(entry, EntryRank));

    /// <summary>
    /// Sorts in the order of the albums: by entry of the navigation by initial, then by sort key, those of the series
    /// standing in for an album without a title of its own (modele-metier/album.md), then by volume, then by album for
    /// a total order.
    /// </summary>
    public static IOrderedQueryable<T> OrderByAlbum<T>(this IQueryable<T> source, Expression<Func<T, Album>> album) =>
        source
            .OrderByEntry(Of(album, AlbumEntry))
            .ThenBy(Of(album, a => a.SortKey ?? a.Series!.SortKey))
            .ThenBy(Of(album, a => a.VolumeNumber))
            .ThenBy(Of(album, a => a.Id));

    /// <summary>
    /// Sorts albums by series, each series in its order
    /// (fonctionnel/regles-metier/ordre-des-albums-dans-une-serie.md): the albums not special issues first, then
    /// the special issues; in each, by volume — its
    /// first one for an omnibus —, failing which by first publication, the albums without volume coming
    /// after those with one (PostgreSQL sorts nulls last); then by sort key and album, for a total order.
    /// </summary>
    public static IOrderedQueryable<Album> OrderInSeries(this IQueryable<Album> albums) =>
        albums
            .OrderBy(a => a.SeriesId)
            .ThenBy(a => a.IsSpecialIssue)
            .ThenBy(a => a.Type == DomainEnums.AlbumType.Omnibus ? a.StartVolumeNumber : a.VolumeNumber)
            .ThenBy(a => a.FirstPublicationYear)
            .ThenBy(a => a.FirstPublicationMonth)
            .ThenBy(a => a.SortKey)
            .ThenBy(a => a.Id);

    /// <summary>
    /// The entry of the navigation by initial a record is filed under by its album, that of its series for an album without a
    /// title of its own (modele-metier/album.md): the entry <see cref="WhereAlbumEntry"/> and <see cref="OrderByAlbum"/> read.
    /// </summary>
    public static Expression<Func<T, string>> EntryOfAlbum<T>(Expression<Func<T, Album>> album) => Of(album, AlbumEntry);

    // The entry of an album, that of its series for an album without a title of its own (modele-metier/album.md).
    private static readonly Expression<Func<Album, string>> AlbumEntry = a => a.NavigationEntry ?? a.Series!.NavigationEntry;

    // The rank of an entry in the order of the navigation, the letters sharing theirs.
    private static readonly Expression<Func<string, int>> EntryRank =
        e => e == NavigationEntryCalculator.DigitEntry ? 0 : e == NavigationEntryCalculator.OtherEntry ? 2 : 1;

    private static Expression<Func<T, TKey>> Of<T, TKey>(Expression<Func<T, Album>> album, Expression<Func<Album, TKey>> key) =>
        Compose(album, key);

    // The expression of the result of a value, written once for any expression of that value: EF Core translates the
    // composed tree, never a call.
    private static Expression<Func<T, TResult>> Compose<T, TValue, TResult>(
        Expression<Func<T, TValue>> value, Expression<Func<TValue, TResult>> result) =>
        Expression.Lambda<Func<T, TResult>>(ReplacingExpressionVisitor.Replace(result.Parameters[0], value.Body, result.Body), value.Parameters);

    private static InvalidOperationException NotExpanded() =>
        new($"A marker of {nameof(CatalogExpressions)}, only meaningful in an expression passed to {nameof(Expand)}.");

    private sealed class MarkerExpander : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            LambdaExpression? expression = node.Method.DeclaringType != typeof(CatalogExpressions) ? null : node.Method.Name switch
            {
                nameof(IsOwned) => CollectionMembership.IsOwned,
                nameof(ToItem) => PurchaseIntentItemOf,
                nameof(PurchaseIntentOf) => PurchaseIntentOfEdition,
                nameof(ToListItem) => UniverseListItemOf,
                nameof(IsOfGenre) when node.Method.GetParameters()[0].ParameterType == typeof(Album) => AlbumOfGenre,
                nameof(IsOfGenre) => SeriesOfGenre,
                nameof(ToItems) => ContributionItemsOf,
                nameof(RolesOf) => RolesOfAuthor,
                nameof(ToSummary) when node.Method.ReturnType == typeof(AlbumSummary) => AlbumSummaryOf,
                nameof(ToSummary) => EditionSummaryOf,
                nameof(ToTraits) => EditionTraitsOf,
                nameof(ToCard) => AlbumCardOf,
                nameof(CollectionState) => CollectionStateOf,
                nameof(CoverOf) when node.Method.GetParameters()[0].ParameterType == typeof(Album) => AlbumCoverOf,
                nameof(CoverOf) => EditionCoverOf,
                nameof(CoverVisualOf) => EditionCoverVisualOf,
                nameof(CoverAmong) => CoverAmongEditions,
                nameof(CreditedAuthors) => CreditedAuthorsOf,
                _ => null,
            };
            if (expression is null)
                return base.VisitMethodCall(node);

            // Visited again: a shared expression may itself call markers (the summary of an album, the
            // membership of its editions).
            var body = expression.Body;
            for (var i = 0; i < expression.Parameters.Count; i++)
                body = ReplacingExpressionVisitor.Replace(expression.Parameters[i], Visit(node.Arguments[i]), body);
            return Visit(body);
        }
    }
}
