using System.Globalization;
using Bdtheque.Contracts.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Search;

/// <summary>
/// The whole numbers a comparison of a number retains — a number of the data, the day of a date, a number of related records —,
/// as disjoint intervals, in order, none touching the next: two comparisons retain the same numbers if and only if their
/// regions are equal, and one implies the other if and only if its region is included in the other's
/// (<see cref="SearchOptimizer"/>).
/// </summary>
/// <remarks>
/// <see cref="long.MinValue"/> and <see cref="long.MaxValue"/> stand for no lower and no upper bound: the values compared, of
/// type <see cref="int"/>, never reach them.
/// </remarks>
internal sealed class SearchRegion : IEquatable<SearchRegion>
{
    public const long Unbounded = long.MaxValue;

    public static readonly SearchRegion Everything = new([new SearchInterval(-Unbounded, Unbounded)]);

    public static readonly SearchRegion Nothing = new([]);

    private SearchRegion(IReadOnlyList<SearchInterval> intervals) => Intervals = intervals;

    public IReadOnlyList<SearchInterval> Intervals { get; }

    public bool IsEmpty => Intervals.Count == 0;

    /// <summary>The numbers of <paramref name="intervals"/>, empty intervals ignored.</summary>
    public static SearchRegion Of(params IEnumerable<SearchInterval> intervals)
    {
        var merged = new List<SearchInterval>();
        foreach (var interval in intervals.Where(i => i.Low <= i.High).OrderBy(i => i.Low))
        {
            // Touching: no whole number between them.
            if (merged.Count > 0 && (merged[^1].High == Unbounded || interval.Low <= merged[^1].High + 1))
                merged[^1] = merged[^1] with { High = Math.Max(merged[^1].High, interval.High) };
            else
                merged.Add(interval);
        }
        return new SearchRegion(merged);
    }

    /// <summary>
    /// The numbers a comparison of numbers retains, whose values are the first (<paramref name="starts"/>) and the last
    /// (<paramref name="ends"/>) numbers they designate: the same for a number, the first and the last day of a period for a
    /// date.
    /// </summary>
    /// <returns><c>null</c> for a comparison that does not compare numbers.</returns>
    public static SearchRegion? Of(SearchComparison comparison, IReadOnlyList<long> starts, IReadOnlyList<long> ends) =>
        Tested(comparison, starts, ends) is { } intervals ? Of(intervals) : null;

    /// <summary>
    /// The intervals a comparison of numbers tests, before they are joined into its region: a number is retained if it is in
    /// one of them, a period only if it is wholly within one of them (<see cref="Of(SearchComparison, IReadOnlyList{long}, IReadOnlyList{long})"/>).
    /// </summary>
    /// <returns><c>null</c> for a comparison that does not compare numbers.</returns>
    public static IReadOnlyList<SearchInterval>? Tested(SearchComparison comparison, IReadOnlyList<long> starts, IReadOnlyList<long> ends) => comparison switch
    {
        EqualTo => [new SearchInterval(starts[0], ends[0])],
        NotEqualTo => [new SearchInterval(-Unbounded, starts[0] - 1), new SearchInterval(ends[0] + 1, Unbounded)],
        LessThan => [new SearchInterval(-Unbounded, starts[0] - 1)],
        LessThanOrEqualTo => [new SearchInterval(-Unbounded, ends[0])],
        GreaterThan => [new SearchInterval(ends[0] + 1, Unbounded)],
        GreaterThanOrEqualTo => [new SearchInterval(starts[0], Unbounded)],
        Between => [new SearchInterval(starts[0], ends[1])],
        NotBetween => [new SearchInterval(-Unbounded, starts[0] - 1), new SearchInterval(ends[1] + 1, Unbounded)],
        _ => null,
    };

    public SearchRegion Intersect(SearchRegion other) =>
        Of(from a in Intervals
           from b in other.Intervals
           select new SearchInterval(Math.Max(a.Low, b.Low), Math.Min(a.High, b.High)));

    public SearchRegion Union(SearchRegion other) => Of(Intervals.Concat(other.Intervals));

    /// <summary>Whether every number of this region is one of <paramref name="other"/>.</summary>
    public bool IsWithin(SearchRegion other) => Intersect(other).Equals(this);

    public bool Equals(SearchRegion? other) => other is not null && Intervals.SequenceEqual(other.Intervals);

    public override bool Equals(object? obj) => Equals(obj as SearchRegion);

    public override int GetHashCode() => Intervals.Aggregate(0, (hash, interval) => HashCode.Combine(hash, interval));

    public override string ToString() =>
        string.Join(" ∪ ", Intervals.Select(i => string.Create(CultureInfo.InvariantCulture, $"[{Bound(i.Low)}, {Bound(i.High)}]")));

    private static string Bound(long value) => value switch
    {
        -Unbounded => "-∞",
        Unbounded => "+∞",
        _ => value.ToString(CultureInfo.InvariantCulture),
    };
}

/// <summary>The whole numbers from <paramref name="Low"/> to <paramref name="High"/>, both included.</summary>
internal readonly record struct SearchInterval(long Low, long High);
