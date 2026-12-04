using Bdtheque.Api.Endpoints;
using Bdtheque.Contracts.Search;
using Bdtheque.Infrastructure;
using Microsoft.EntityFrameworkCore;
using EntityKind = Bdtheque.Contracts.Enums.EntityKind;
using Labels = Bdtheque.Contracts.Admin;

namespace Bdtheque.Api.Search;

/// <summary>
/// The records criteria designate, each with what its label is built from, for the screen of the advanced search to present
/// them by name (visuel/recherche-avancee/recherche-avancee.md): the criteria carry only their identifiers.
/// </summary>
internal static class SearchDesignationLabels
{
    /// <summary>
    /// The records <paramref name="request"/> designates, in their order, each once; a record that no longer exists is left out,
    /// as the search finds nothing it would designate.
    /// </summary>
    /// <remarks>
    /// Only the records the screen designates are labelled, those chosen by their name: an edition, a visual, a purchase intent
    /// or a contribution never is.
    /// </remarks>
    /// <exception cref="ArgumentException">Criteria the schema does not describe.</exception>
    public static async Task<IReadOnlyList<SearchDesignation>> OfAsync(
        SearchDesignationsRequest request, BdthequeDbContext context, CancellationToken cancellationToken)
    {
        var entity = AdvancedSearchSchema.Of(request.Entity);
        SearchTranslator.Check(entity, request.Criteria, new SearchScope(context, 0, TimeZoneInfo.Utc));
        var designated = SearchDesignations.Of(entity, request.Criteria);

        var labels = new Dictionary<(EntityKind, Guid), Labels.RecordLabel>();
        foreach (var kind in designated.GroupBy(d => d.Kind))
        {
            List<Guid> ids = [.. kind.Select(d => d.Id)];
            foreach (var (id, label) in await LabelsAsync(context, kind.Key, ids, cancellationToken))
                labels[(kind.Key, id)] = label;
        }

        return [.. designated.Where(labels.ContainsKey).Select(d => new SearchDesignation(d.Kind, d.Id, labels[d]))];
    }

    private static async Task<IEnumerable<(Guid Id, Labels.RecordLabel Label)>> LabelsAsync(
        BdthequeDbContext context, EntityKind kind, List<Guid> ids, CancellationToken cancellationToken) =>
        kind switch
        {
            EntityKind.Album => (await context.Albums.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(AlbumEndpoints.ListItem).ToListAsync(cancellationToken))
                .Select(a => (a.Id, (Labels.RecordLabel)new Labels.AlbumLabel(
                    a.Title, a.SeriesTitle, a.Type, a.IsSpecialIssue, a.VolumeNumber, a.StartVolumeNumber, a.EndVolumeNumber))),
            EntityKind.Series => Named(await context.Series.AsNoTracking().Where(s => ids.Contains(s.Id))
                .Select(s => new { s.Id, Name = s.Title }).ToListAsync(cancellationToken), s => (s.Id, s.Name)),
            EntityKind.Author => (await context.Authors.AsNoTracking().Where(a => ids.Contains(a.Id))
                    .Select(a => new { a.Id, a.LastName, a.FirstName, a.Pseudonym }).ToListAsync(cancellationToken))
                .Select(a => (a.Id, (Labels.RecordLabel)new Labels.AuthorLabel(a.LastName, a.FirstName, a.Pseudonym))),
            EntityKind.Publisher => Named(await context.Publishers.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Name }).ToListAsync(cancellationToken), p => (p.Id, p.Name)),
            EntityKind.PublisherCollection => (await context.PublisherCollections.AsNoTracking().Where(c => ids.Contains(c.Id))
                    .Select(c => new { c.Id, c.Name, PublisherName = c.Publisher.Name }).ToListAsync(cancellationToken))
                .Select(c => (c.Id, (Labels.RecordLabel)new Labels.PublisherCollectionLabel(c.Name, c.PublisherName))),
            EntityKind.Genre => Named(await context.Genres.AsNoTracking().Where(g => ids.Contains(g.Id))
                .Select(g => new { g.Id, Name = g.Label }).ToListAsync(cancellationToken), g => (g.Id, g.Name)),
            EntityKind.Universe => Named(await context.Universes.AsNoTracking().Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Name }).ToListAsync(cancellationToken), u => (u.Id, u.Name)),
            _ => [],
        };

    private static IEnumerable<(Guid Id, Labels.RecordLabel Label)> Named<T>(IEnumerable<T> records, Func<T, (Guid Id, string Name)> named) =>
        records.Select(named).Select(r => (r.Id, (Labels.RecordLabel)new Labels.NameLabel(r.Name)));
}
