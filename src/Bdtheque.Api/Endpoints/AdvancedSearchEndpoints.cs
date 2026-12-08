using System.Data;
using System.Linq.Expressions;
using Bdtheque.Api.Search;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Entities;
using Bdtheque.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ContractEnums = Bdtheque.Contracts.Enums;
using EntityKind = Bdtheque.Contracts.Enums.EntityKind;

namespace Bdtheque.Api.Endpoints;

/// <summary>
/// The advanced search of the consultation (fonctionnel/recherche-avancee/recherche-avancee.md): the description of what it
/// queries, and the search of each entity, whose results are presented as the lists of the consultation
/// present it, in their order (choix-implementation/api/recherche.md).
/// </summary>
/// <remarks>
/// A search is a <c>POST</c>: its criteria, a tree of conditions, are the body of the request. It reads
/// only, as any route of the consultation.
/// </remarks>
internal static class AdvancedSearchEndpoints
{
    public static void MapAdvancedSearch(this RouteGroupBuilder catalog)
    {
        var search = catalog.MapGroup("/search");
        search.MapGet("/schema", () => AdvancedSearchSchema.Description);
        search.MapPost("/designations", SearchDesignationLabels.OfAsync);
        search.MapPost("/optimize", Optimize);
        foreach (var entity in Searches.Values)
            entity.Map(search);
    }

    /// <summary>
    /// The criteria presented by the screen of the search, rewritten in their form of the same meaning that is more efficient on
    /// paper (<see cref="SearchOptimizer"/>), with the pointers to their variable conditions, wherever the rewrite moved them.
    /// </summary>
    /// <exception cref="ArgumentException">Criteria or pointers the schema does not describe: a technical error.</exception>
    private static OptimizedSearch Optimize(OptimizeSearchRequest request)
    {
        var criteria = request.Criteria ?? throw new ArgumentException("Criteria are optimized.", nameof(request));
        var variables = VariableConditions.Of(criteria, request.Variables ?? []);
        var optimized = SearchOptimizer.Optimize(AdvancedSearchSchema.Of(request.Entity), criteria, variables);
        return new OptimizedSearch(optimized, VariableConditions.PointersOf(optimized, variables));
    }

    /// <summary>
    /// The records of <paramref name="entity"/> that satisfy <paramref name="criteria"/>, as its own route of the
    /// advanced search returns them: a <see cref="Page{T}"/> of the entries of its list.
    /// </summary>
    public static Task<object> SearchAsync(
        EntityKind entity, SearchCondition? criteria, BdthequeDbContext context, int page, int pageSize, TimeZoneInfo timeZone,
        CancellationToken cancellationToken) =>
        Searches[entity].RunAsync(criteria, context, page, pageSize, timeZone, cancellationToken);

    // Declared before the searches, whose initialization reads them.
    private static readonly Expression<Func<EditionVisual, EditionVisualListItem>> VisualListItem = CatalogExpressions.Expand(
        (EditionVisual v) => new EditionVisualListItem(
            v.Id,
            EnumMapping.Map<ContractEnums.VisualType>(v.Type)!.Value,
            v.Edition.Album.ToSummary(),
            v.Edition.ToSummary()));

    private static readonly Expression<Func<Contribution, ContributionListItem>> ContributionListItem = CatalogExpressions.Expand(
        (Contribution c) => new ContributionListItem(
            c.Id,
            EnumMapping.Map<ContractEnums.ContributionRole>(c.Role)!.Value,
            new AuthorListItem(c.AuthorId, c.Author.LastName, c.Author.FirstName, c.Author.Pseudonym),
            c.Album == null ? null : c.Album.ToSummary(),
            c.Series == null ? null : new SeriesListItem(c.Series.Id, c.Series.Title)));

    private static readonly IReadOnlyDictionary<EntityKind, EntitySearch> Searches = new EntitySearch[]
    {
        // The albums, series and authors as the rows of their lists of the consultation, which present them.
        new EntitySearch<Album, AlbumCatalogListItem>("albums", EntityKind.Album, albums => albums.OrderByAlbum(a => a),
            (_, albums, page, pageSize, cancellationToken) => AlbumEndpoints.CatalogPageAsync(albums, page, pageSize, cancellationToken)),
        new EntitySearch<Series, SeriesCatalogListItem>("series", EntityKind.Series, SeriesEndpoints.InListOrder,
            (context, series, page, pageSize, cancellationToken) => SeriesEndpoints.CatalogPageAsync(context, series, page, pageSize, cancellationToken)),
        // The editions in the collection only: an edition targeted by a purchase intent is searched through the purchase intents
        // (fonctionnel/recherche-avancee/entites-recherchees.md).
        new EntitySearch<Edition, EditionListItem>("editions", EntityKind.Edition,
            editions => editions.OrderByAlbum(e => e.Album).ThenBy(e => e.PublicationYear).ThenBy(e => e.Id), Rows(EditionEndpoints.ListItem))
        {
            Among = CatalogExpressions.Expand((Edition e) => e.IsOwned()),
        },
        new EntitySearch<Author, AuthorCatalogListItem>("authors", EntityKind.Author, AuthorEndpoints.InListOrder, AuthorEndpoints.CatalogPageAsync),
        new EntitySearch<Publisher, PublisherListItem>("publishers", EntityKind.Publisher,
            publishers => publishers.OrderByEntry(p => p.NavigationEntry).ThenBy(p => p.Name).ThenBy(p => p.Id), Rows((Publisher p) => new PublisherListItem(p.Id, p.Name, p.Website))),
        new EntitySearch<PublisherCollection, PublisherCollectionListItem>("publisher-collections", EntityKind.PublisherCollection,
            collections => collections.OrderBy(c => c.Name).ThenBy(c => c.Publisher.Name).ThenBy(c => c.Id),
            Rows((PublisherCollection c) => new PublisherCollectionListItem(c.Id, c.Name, c.PublisherId, c.Publisher.Name))),
        new EntitySearch<Genre, GenreListItem>(
            "genres", EntityKind.Genre, genres => genres.OrderByEntry(g => g.NavigationEntry).ThenBy(g => g.Label).ThenBy(g => g.Id), Rows((Genre g) => new GenreListItem(g.Id, g.Label))),
        new EntitySearch<Universe, UniverseListItem>(
            "universes", EntityKind.Universe, universes => universes.OrderBy(u => u.Name).ThenBy(u => u.Id), Rows(UniverseEndpoints.ListItem)),
        // The visuals of each edition in their order (fonctionnel/regles-metier/ordre-des-visuels-d-une-edition.md).
        new EntitySearch<EditionVisual, EditionVisualListItem>("edition-visuals", EntityKind.EditionVisual,
            visuals => visuals.OrderByAlbum(v => v.Edition.Album).ThenBy(v => v.Edition.PublicationYear).ThenBy(v => v.EditionId)
                .ThenBy(v => v.Type).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id),
            Rows(VisualListItem)),
        new EntitySearch<PurchaseIntent, PurchaseIntentListItem>("purchase-intents", EntityKind.PurchaseIntent,
            intents => intents.OrderByAlbum(p => p.Album).ThenBy(p => p.Id), Rows(PurchaseIntentEndpoints.ListItem)),
        // In the order of the albums, the series standing in for the album of a contribution of their own.
        new EntitySearch<Contribution, ContributionListItem>("contributions", EntityKind.Contribution,
            contributions => contributions
                .OrderByEntry(c => c.Album != null ? c.Album.NavigationEntry ?? c.Album.Series!.NavigationEntry : c.Series!.NavigationEntry)
                .ThenBy(c => c.Album != null ? c.Album.SortKey ?? c.Album.Series!.SortKey : c.Series!.SortKey)
                .ThenBy(c => c.Album!.VolumeNumber)
                .ThenBy(c => c.AlbumId)
                .ThenBy(c => c.Role)
                .ThenBy(c => c.Author.SortKey)
                .ThenBy(c => c.Id),
            Rows(ContributionListItem)),
    }.ToDictionary(s => s.Entity);

    // A page of records, each projected by the query into the entry of its list.
    private static PageReader<T, TItem> Rows<T, TItem>(Expression<Func<T, TItem>> item) =>
        (_, records, page, pageSize, cancellationToken) => records.ToPageAsync(page, pageSize, item, cancellationToken);

    /// <summary>Reads a page of the records found, in their order, as the entries of their list.</summary>
    private delegate Task<Page<TItem>> PageReader<T, TItem>(
        BdthequeDbContext context, IOrderedQueryable<T> records, int page, int pageSize, CancellationToken cancellationToken);

    private abstract record EntitySearch(string Route, EntityKind Entity)
    {
        public abstract void Map(RouteGroupBuilder search);

        public abstract Task<object> RunAsync(
            SearchCondition? criteria, BdthequeDbContext context, int page, int pageSize, TimeZoneInfo timeZone, CancellationToken cancellationToken);
    }

    /// <summary>The search of one entity: its route, the order of its results, and the entry of its list each one is presented as.</summary>
    private sealed record EntitySearch<T, TItem>(
        string Route, EntityKind Entity, Func<IQueryable<T>, IOrderedQueryable<T>> Order, PageReader<T, TItem> Read)
        : EntitySearch(Route, Entity)
        where T : class
    {
        /// <summary>The records the search looks among, before its criteria; all of them when <c>null</c>.</summary>
        public Expression<Func<T, bool>>? Among { get; init; }

        public override void Map(RouteGroupBuilder search) =>
            search.MapPost(
                $"/{Route}",
                (AdvancedSearchRequest request, BdthequeDbContext context, CancellationToken cancellationToken, int page = 1,
                    int pageSize = Paging.DefaultSize, [FromQuery(Name = AdvancedSearchQuery.TimeZoneParameter)] string? timeZone = null) =>
                    PageAsync(request.Criteria, context, page, pageSize, SearchTimeZones.Resolve(timeZone), cancellationToken));

        public override async Task<object> RunAsync(
            SearchCondition? criteria, BdthequeDbContext context, int page, int pageSize, TimeZoneInfo timeZone,
            CancellationToken cancellationToken) =>
            await PageAsync(criteria, context, page, pageSize, timeZone, cancellationToken);

        private async Task<Page<TItem>> PageAsync(
            SearchCondition? criteria, BdthequeDbContext context, int page, int pageSize, TimeZoneInfo timeZone, CancellationToken cancellationToken)
        {
            var definition = AdvancedSearchSchema.Of(Entity);
            // Read only for the criteria that follow the hierarchy of the universes: a small reference table. Its depth
            // and the results are then read in a single snapshot, as any reads assembled into one another: a
            // universe moved deeper in between would otherwise escape a predicate built for the former depth.
            var followsUniverses = SearchTranslator.FollowsUniverseHierarchy(definition, criteria);
            await using var snapshot = followsUniverses
                ? await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;
            var universeLevels = followsUniverses ? (await UniverseTree.LoadAsync(context, cancellationToken)).MaxAncestorCount : 0;
            var condition = SearchTranslator.Translate<T>(definition, criteria, new SearchScope(context, universeLevels, timeZone));

            var records = context.Set<T>().AsNoTracking();
            if (Among is not null)
                records = records.Where(Among);
            return await Read(context, Order(records.Where(condition)), page, pageSize, cancellationToken);
        }
    }
}
