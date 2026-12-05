using Bdtheque.Api.Errors;
using Bdtheque.Api.Search;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Entities;
using Bdtheque.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DomainEnums = Bdtheque.Domain.Enums;
using EntityKind = Bdtheque.Contracts.Enums.EntityKind;

namespace Bdtheque.Api.Endpoints;

/// <summary>
/// The saved searches (fonctionnel/recherche-avancee/recherches-enregistrees.md): their administration
/// (<c>/admin/saved-searches</c>), and their list, criteria and replay in the consultation
/// (<c>/catalog/saved-searches</c>).
/// </summary>
/// <remarks>
/// The criteria are those of the advanced search, kept in its JSON form (<see cref="SearchCriteriaJson"/>), into
/// which the pointers to the variable conditions point. A saved search is checked against the schema of the advanced
/// search when written, and replayed by the same search as its entity's route (<see cref="AdvancedSearchEndpoints"/>).
/// </remarks>
internal static class SavedSearchEndpoints
{
    public static void MapSavedSearches(this RouteGroupBuilder admin)
    {
        var searches = admin.MapGroup("/saved-searches");
        searches.MapGet("/", ListForAdministrationAsync);
        searches.MapGet("/{id:guid}", GetAsync);
        searches.MapGet("/{id:guid}/list-position", GetListPositionAsync);
        searches.MapPost("/", CreateAsync);
        searches.MapPut("/{id:guid}", UpdateAsync);
        // fonctionnel/regles-metier/suppression-des-entites.md: deleted with no other effect.
        searches.MapDeletion<SavedSearch>([]);
    }

    public static void MapSavedSearchCatalog(this RouteGroupBuilder catalog)
    {
        var searches = catalog.MapGroup("/saved-searches");
        searches.MapGet("/", ListAsync);
        searches.MapGet("/{id:guid}", GetDetailAsync);
        searches.MapPost("/{id:guid}/results", ReplayAsync);
    }

    private static Task<Page<SavedSearchListItem>> ListAsync(
        BdthequeDbContext context, CancellationToken cancellationToken, string? q = null, int page = 1, int pageSize = Paging.DefaultSize) =>
        Search(context, q, entry: null)
            .ToPageAsync(page, pageSize, s => new SavedSearchListItem(s.Id, s.Name, s.Description, (EntityKind)s.Entity), cancellationToken);

    /// <summary>
    /// The list of the saved searches of the administration (visuel/listes/liste-par-liste.md): the search by name, the
    /// navigation by initial, the filters on the entity searched and on its variable conditions, by name. Each row carries its
    /// modification and its version, which its deletion sends back.
    /// </summary>
    /// <param name="parameterized">Whether the searches retained have variable conditions; all of them without.</param>
    private static Task<Page<SavedSearchAdminListItem>> ListForAdministrationAsync(
        BdthequeDbContext context, CancellationToken cancellationToken, string? q = null, string? entry = null, EntityKind? entity = null,
        bool? parameterized = null, int page = 1, int pageSize = Paging.DefaultSize) =>
        Search(context, q, entry, entity, parameterized).ToPageAsync(
            page, pageSize,
            s => new SavedSearchAdminListItem(
                s.Id, s.Name, s.Description, (EntityKind)s.Entity, s.ModifiedAt, EF.Property<uint>(s, BdthequeDbContext.VersionProperty)),
            cancellationToken);

    /// <summary>Where a saved search stands in the list of the administration without search: where its saving leads.</summary>
    /// <param name="underEntry">Whether the list is browsed by initial: under the entry of the search, rather than whole.</param>
    private static Task<ListPosition> GetListPositionAsync(
        Guid id, BdthequeDbContext context, CancellationToken cancellationToken, bool underEntry = false, int pageSize = Paging.DefaultSize) =>
        ListPositions.LocateAsync<SavedSearch>(
            context, id, underEntry, pageSize,
            context.SavedSearches.Where(s => s.Id == id).Select(s => s.NavigationEntry),
            entry => Search(context, text: null, entry).Select(s => s.Id),
            cancellationToken);

    /// <summary>
    /// The saved searches found by their name, under the entry of the navigation, of the entity searched, with or without
    /// variable conditions, by name.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An entry that is not one of the navigation: a technical error.</exception>
    private static IOrderedQueryable<SavedSearch> Search(
        BdthequeDbContext context, string? text, string? entry, EntityKind? entity = null, bool? parameterized = null)
    {
        CatalogFilters.EnsureNavigationEntry(entry);
        var searches = context.SavedSearches.AsNoTracking().IgnoreAutoIncludes().WhereContains(text, s => s.Name);
        if (entry is not null)
            searches = searches.Where(s => s.NavigationEntry == entry);
        if (EnumMapping.Map<DomainEnums.EntityKind>(entity) is { } searched)
            searches = searches.Where(s => s.Entity == searched);
        // The pointers are kept as their JSON array, compared whole: a search without variable condition keeps an empty one.
        var none = SearchVariables.Empty;
        if (parameterized is { } variable)
            searches = variable ? searches.Where(s => s.Variables != none) : searches.Where(s => s.Variables == none);
        return searches.OrderByEntry(s => s.NavigationEntry).ThenBy(s => s.Name).ThenBy(s => s.Id);
    }

    private static async Task<SavedSearchDetail> GetDetailAsync(Guid id, BdthequeDbContext context, CancellationToken cancellationToken)
    {
        var search = await FindAsync(context, id, cancellationToken);
        return new SavedSearchDetail(
            search.Id, search.Name, search.Description, EnumMapping.Map<EntityKind>(search.Entity)!.Value,
            SearchCriteriaJson.Deserialize(search.Criteria), [.. search.Variables]);
    }

    /// <summary>
    /// Runs the search, each variable condition given its values; the results are those of the advanced search of its
    /// entity, a variable condition left without values reported as a value missing.
    /// </summary>
    private static async Task<Ok<object>> ReplayAsync(
        Guid id, ReplaySavedSearchRequest request, BdthequeDbContext context, CancellationToken cancellationToken, int page = 1,
        int pageSize = Paging.DefaultSize, [FromQuery(Name = AdvancedSearchQuery.TimeZoneParameter)] string? timeZone = null)
    {
        var search = await FindAsync(context, id, cancellationToken);
        var criteria = SearchCriteriaJson.Deserialize(search.CriteriaWith(request.Values ?? new Dictionary<string, IReadOnlyList<string>>()));
        return TypedResults.Ok(await AdvancedSearchEndpoints.SearchAsync(
            EnumMapping.Map<EntityKind>(search.Entity)!.Value, criteria, context, page, pageSize, SearchTimeZones.Resolve(timeZone), cancellationToken));
    }

    private static async Task<SavedSearchForm> GetAsync(Guid id, BdthequeDbContext context, CancellationToken cancellationToken) =>
        ToForm(context, await context.SavedSearches.SingleOrDefaultAsync(s => s.Id == id, cancellationToken)
                        ?? throw new EntityNotFoundException(typeof(SavedSearch), id));

    private static async Task<Created<SavedSearchForm>> CreateAsync(
        SavedSearchContent content, BdthequeDbContext context, ContentFields fields, CancellationToken cancellationToken)
    {
        var (entity, criteria, variables, designated) = Checked(content, context);
        var search = fields.Create("", () => new SavedSearch(content.Name, content.Description, entity, criteria, variables, designated));
        context.SavedSearches.Add(search);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Created($"/admin/saved-searches/{search.Id}", ToForm(context, search));
    }

    // The search is entered under /content of the request, next to its version.
    private static async Task<SavedSearchForm> UpdateAsync(
        Guid id, UpdateSavedSearchRequest request, BdthequeDbContext context, ContentFields fields, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var search = await context.LoadAggregateForWriteAsync<SavedSearch>(id, request.Version, cancellationToken: cancellationToken);
        fields.Place(search, "/content");
        var (entity, criteria, variables, designated) = Checked(request.Content, context);
        search.SetName(request.Content.Name);
        search.SetDescription(request.Content.Description);
        search.SetSearch(entity, criteria, variables, designated);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToForm(context, search);
    }

    /// <summary>
    /// The search as the domain keeps it, once its criteria are known to be a search of its entity: the variable conditions
    /// left without values, which the replay gives; the criteria translated as they would be replayed, so that a constant
    /// condition left without its value is the same business error (<c>AdvancedSearch.ValueMissing</c>), and criteria the
    /// schema does not describe the same technical error. The records the constant conditions designate, which only the
    /// schema tells, come with them.
    /// </summary>
    private static (DomainEnums.EntityKind Entity, string Criteria, IReadOnlyList<string> Variables, IEnumerable<DesignatedRecord> Designated)
        Checked(SavedSearchContent content, BdthequeDbContext context)
    {
        var sent = content.Criteria ?? throw new ArgumentException("A saved search has criteria.", nameof(content));
        var pointers = content.Variables ?? [];
        var (criteria, variables) = VariableConditions.WithoutValues(sent, pointers);
        var entity = AdvancedSearchSchema.Of(content.Entity);
        // Only built, never run: the depth of the hierarchy of the universes does not change what is checked.
        SearchTranslator.Check(entity, criteria, new SearchScope(context, 0, TimeZoneInfo.Utc, variables));
        return (
            EnumMapping.Map<DomainEnums.EntityKind>(content.Entity)!.Value,
            SearchCriteriaJson.Serialize(criteria),
            VariableConditions.PointersOf(criteria, variables),
            SearchDesignations.Of(entity, criteria).Select(r => new DesignatedRecord(EnumMapping.Map<DomainEnums.EntityKind>(r.Kind)!.Value, r.Id)));
    }

    private static async Task<SavedSearch> FindAsync(BdthequeDbContext context, Guid id, CancellationToken cancellationToken) =>
        await context.SavedSearches.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new EntityNotFoundException(typeof(SavedSearch), id);

    private static SavedSearchForm ToForm(BdthequeDbContext context, SavedSearch search) =>
        new(
            search.Id,
            new SavedSearchContent(
                search.Name, search.Description, EnumMapping.Map<EntityKind>(search.Entity)!.Value,
                SearchCriteriaJson.Deserialize(search.Criteria), [.. search.Variables]),
            context.VersionOf(search));
}
