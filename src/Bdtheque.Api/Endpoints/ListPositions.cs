using System.Data;
using System.Diagnostics;
using Bdtheque.Contracts.Admin;
using Bdtheque.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Bdtheque.Api.Endpoints;

/// <summary>
/// Where a record stands in its list of the administration without search nor filter, as that list orders it
/// (<see cref="ListPosition"/>): the list placed on the record just saved (visuel/listes/principes-communs.md).
/// </summary>
internal static class ListPositions
{
    /// <summary>The position of the record <paramref name="id"/>, under its own entry or in the whole list.</summary>
    /// <param name="entryOfRecord">The entry of the navigation the record is filed under, read from the record alone.</param>
    /// <param name="list">
    /// The identifiers of the list under an entry, or of the whole list for none, in the order of the list itself: its own
    /// query, without search nor filter, so that the position cannot differ from the page the list presents.
    /// </param>
    /// <exception cref="EntityNotFoundException">The record no longer exists.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A size of page outside the bounds of the lists.</exception>
    public static async Task<ListPosition> LocateAsync<TRecord>(
        BdthequeDbContext context, Guid id, bool underEntry, int pageSize, IQueryable<string> entryOfRecord,
        Func<string?, Task<IQueryable<Guid>>> list, CancellationToken cancellationToken)
    {
        // A single snapshot: the record read is among the list read. The list is read whole: a few thousand identifiers at
        // most, which an ordered count of the rows before the record, over the composite order of each list, would only spare.
        await using var snapshot = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var entry = await entryOfRecord.SingleOrDefaultAsync(cancellationToken) ?? throw new EntityNotFoundException(typeof(TRecord), id);
        var ids = await (await list(underEntry ? entry : null)).ToListAsync(cancellationToken);
        var index = ids.IndexOf(id);
        if (index < 0)
            throw new UnreachableException("A record read is missing from its list read in the same snapshot.");
        return new ListPosition(entry, Paging.PageOf(index, pageSize));
    }

    /// <inheritdoc cref="LocateAsync{TRecord}(BdthequeDbContext, Guid, bool, int, IQueryable{string}, Func{string?, Task{IQueryable{Guid}}}, CancellationToken)"/>
    public static Task<ListPosition> LocateAsync<TRecord>(
        BdthequeDbContext context, Guid id, bool underEntry, int pageSize, IQueryable<string> entryOfRecord,
        Func<string?, IQueryable<Guid>> list, CancellationToken cancellationToken) =>
        LocateAsync<TRecord>(context, id, underEntry, pageSize, entryOfRecord, entry => Task.FromResult(list(entry)), cancellationToken);

    /// <summary>
    /// The position of the record <paramref name="id"/> in a list ordered in memory: without navigation, or under the entry
    /// <paramref name="entry"/> of the record when <paramref name="ordered"/> is the list under it.
    /// </summary>
    /// <exception cref="EntityNotFoundException">
    /// The record is not in <paramref name="ordered"/>: it no longer exists, or the list no longer presents it.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A size of page outside the bounds of the lists.</exception>
    public static ListPosition Locate<TRecord>(IReadOnlyList<Guid> ordered, Guid id, int pageSize, string? entry = null)
    {
        var index = ordered.ToList().IndexOf(id);
        if (index < 0)
            throw new EntityNotFoundException(typeof(TRecord), id);
        return new ListPosition(entry, Paging.PageOf(index, pageSize));
    }
}
