using System.Globalization;
using System.Text;
using System.Text.Json;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Common;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Search;

/// <summary>
/// Rewrites criteria of the advanced search into a form of the same meaning that is more efficient on paper
/// (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md, optimisation des critères): a pure function
/// of the tree and of the schema, applied until nothing changes, a rewrite possibly allowing another.
/// </summary>
/// <remarks>
/// <para>
/// Each rewrite keeps the result of every record, absent data included: a comparison requires its data to be set and a NOT keeps
/// what its condition does not establish (fonctionnel/recherche-avancee/comparaisons.md), so that no comparison is ever turned into
/// its contrary under a NOT. Each removes from the query a subquery, a count or a comparison, and produces only forms the screen of
/// the search admits: never a number of related records that says « at least one » or « none ».
/// </para>
/// <para>
/// The variable conditions (<see cref="VariableConditions"/>), whose value the replay gives, are never compared, merged nor
/// removed: their reference is kept wherever a rewrite moves them, so that their pointers are found again. A condition holding one
/// is never taken for a duplicate, nor absorbed. A condition whose values are missing or invalid, while the criteria are still
/// being built, is left as it is.
/// </para>
/// </remarks>
internal sealed class SearchOptimizer
{
    // A rewrite always removes a condition or a subquery: the passes end long before; a bound guards against a loop.
    private const int MostPasses = 1_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IReadOnlySet<object> _variables;

    private SearchOptimizer(IReadOnlySet<object> variables) => _variables = variables;

    /// <summary>
    /// <paramref name="criteria"/> of <paramref name="entity"/> rewritten, <paramref name="variables"/> kept by reference; the
    /// criteria themselves when they have no other form.
    /// </summary>
    /// <exception cref="ArgumentException">A data or a link the schema does not describe: a technical error.</exception>
    public static SearchCondition Optimize(SearchEntityDefinition entity, SearchCondition criteria, IReadOnlySet<object> variables)
    {
        var optimizer = new SearchOptimizer(variables);
        for (var pass = 0; pass < MostPasses; pass++)
        {
            var rewritten = optimizer.Rewrite(entity, criteria);
            if (ReferenceEquals(rewritten, criteria))
                break;
            criteria = rewritten;
        }
        return criteria;
    }

    // The condition rewritten, itself when nothing changes in it.
    private SearchCondition Rewrite(SearchEntityDefinition entity, SearchCondition condition)
    {
        switch (condition)
        {
            case SearchGroup group:
            {
                // A condition missing from the group, which the search refuses, is left to it.
                if (group.Conditions.Any(c => c is null))
                    return group;
                var conditions = group.Conditions.Select(c => Rewrite(entity, c)).ToList();
                var changed = !conditions.SequenceEqual(group.Conditions, ReferenceEqualityComparer.Instance);
                while (Simplify(entity, group.Operator, conditions))
                    changed = true;
                return changed ? group with { Conditions = conditions } : group;
            }
            case SearchNot { Condition: not null } not:
            {
                var inner = Rewrite(entity, not.Condition);
                return ReferenceEquals(inner, not.Condition) ? not : not with { Condition = inner };
            }
            case SearchLink { Condition: not null } link:
            {
                var inner = Rewrite(AdvancedSearchSchema.Of(entity.Link(link.Link).Target), link.Condition);
                return ReferenceEquals(inner, link.Condition) ? link : link with { Condition = inner };
            }
            default:
                return condition;
        }
    }

    // A group nested that is no group: one of a single condition, replaced by it, or one of the operator of its own group, whose
    // conditions it takes. Either hides its conditions from those of the group, with which a rewrite may apply. A block of numbers
    // of the screen keeps its group, which the screen reads as that block; a group still missing a condition is left to the search.
    // A block whose numbers the rewrite reduces to one thereby becomes its link alone, as the screen writes a block of one number.
    private bool Flatten(SearchOperator op, List<SearchCondition> conditions)
    {
        for (var i = 0; i < conditions.Count; i++)
        {
            if (conditions[i] is not SearchGroup group || group.Conditions.Any(c => c is null))
                continue;
            if (group.Conditions is [var single])
            {
                conditions[i] = single;
                return true;
            }
            if (group.Operator == op && group.Conditions.Count > 0 && !IsBlockOfNumbers(group))
            {
                conditions.RemoveAt(i);
                conditions.InsertRange(i, group.Conditions);
                return true;
            }
        }
        return false;
    }

    // The OR of several links « a number » of a same link, whose related records satisfy a same condition: one block of the screen.
    // A condition holding a variable condition is the same as no other (decision of the user): its links are blocks apart.
    private bool IsBlockOfNumbers(SearchCondition condition) =>
        condition is SearchGroup { Operator: SearchOperator.Or, Conditions: [SearchLink first, _, ..] } group
        && group.Conditions.All(c => c is SearchLink { Quantifier.Kind: SearchQuantifierKind.Count } link && link.Link == first.Link
            && (link.Condition is null ? first.Condition is null : first.Condition is not null && Same(link.Condition, first.Condition)));

    // One rewrite of the conditions of a group, the first that applies: whether one did.
    private bool Simplify(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions) =>
        Flatten(op, conditions)
        || RemoveDuplicate(conditions)
        || AbsorbBareLink(entity, op, conditions)
        || AbsorbNoneOfBareLink(entity, op, conditions)
        || CombinePair(entity, op, conditions)
        || MergeLinks(entity, op, conditions)
        || MergeNoneOfLinks(entity, op, conditions);

    // A condition identical to another of the group, link included, whose subquery it would repeat.
    private bool RemoveDuplicate(List<SearchCondition> conditions)
    {
        for (var i = 0; i < conditions.Count; i++)
        {
            for (var j = i + 1; j < conditions.Count; j++)
            {
                if (Same(conditions[i], conditions[j]))
                {
                    conditions.RemoveAt(j);
                    return true;
                }
            }
        }
        return false;
    }

    // A link without condition (« at least one », « is set ») is implied by a link of the same link that sets a condition or
    // counts a number admitting no zero: absorbed by it in AND, it absorbs it in OR.
    private bool AbsorbBareLink(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions)
    {
        for (var i = 0; i < conditions.Count; i++)
        {
            if (conditions[i] is not SearchLink { Condition: null } bare || !IsAtLeastOne(entity, bare))
                continue;
            for (var j = 0; j < conditions.Count; j++)
            {
                if (j == i || conditions[j] is not SearchLink link || link.Link != bare.Link || !ImpliesAtLeastOne(entity, link))
                    continue;
                if (op == SearchOperator.And)
                    conditions.RemoveAt(i);
                else if (!HoldsVariable(link))
                    conditions.RemoveAt(j);
                else
                    continue;
                return true;
            }
        }
        return false;
    }

    // In AND, « none » of a link implies « none that satisfies a condition » of the same link, which it absorbs.
    private bool AbsorbNoneOfBareLink(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions)
    {
        if (op != SearchOperator.And)
            return false;
        for (var i = 0; i < conditions.Count; i++)
        {
            if (NoneOf(entity, conditions[i]) is not { Condition: null } bare)
                continue;
            for (var j = 0; j < conditions.Count; j++)
            {
                if (j != i && NoneOf(entity, conditions[j]) is { Condition: not null } link && link.Link == bare.Link && !HoldsVariable(conditions[j]))
                {
                    conditions.RemoveAt(j);
                    return true;
                }
            }
        }
        return false;
    }

    // Two comparisons of a same data, or two numbers of records of a same link that satisfy a same condition: the one the other
    // implies removed — the wider in AND, the narrower in OR —, or both replaced by the single comparison their intersection
    // (AND) or their union (OR) is.
    private bool CombinePair(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions)
    {
        for (var i = 0; i < conditions.Count; i++)
        {
            for (var j = i + 1; j < conditions.Count; j++)
            {
                var outcome = (conditions[i], conditions[j]) switch
                {
                    (SearchCriterion a, SearchCriterion b) => PairOfCriteria(entity, op, a, b),
                    (SearchLink a, SearchLink b) => PairOfCounts(entity, op, a, b),
                    _ => Outcome.None,
                };
                switch (outcome.Kind)
                {
                    case OutcomeKind.None:
                        continue;
                    case OutcomeKind.KeepFirst:
                        conditions.RemoveAt(j);
                        break;
                    case OutcomeKind.KeepSecond:
                        conditions.RemoveAt(i);
                        break;
                    case OutcomeKind.Replace:
                        conditions[i] = outcome.Condition!;
                        conditions.RemoveAt(j);
                        break;
                }
                return true;
            }
        }
        return false;
    }

    private Outcome PairOfCriteria(SearchEntityDefinition entity, SearchOperator op, SearchCriterion a, SearchCriterion b)
    {
        if (a.Field != b.Field || a.MatchCaseAndAccents != b.MatchCaseAndAccents || HoldsVariable(a) || HoldsVariable(b))
            return Outcome.None;
        var field = entity.Field(a.Field);
        if (Meaning.Of(field, a) is not { } first || Meaning.Of(field, b) is not { } second)
            return Outcome.None;
        if (first.Implies(second))
            return op == SearchOperator.And ? Outcome.KeepFirst : Outcome.KeepSecond;
        if (second.Implies(first))
            return op == SearchOperator.And ? Outcome.KeepSecond : Outcome.KeepFirst;
        return first.Combine(second, op) is { } combined ? Outcome.Replace(combined) : Outcome.None;
    }

    // Two links of a same link to several records whose related records satisfy a same condition: « at least one » is the number
    // of them from one on. The single number their intersection or union is replaces them, « at least one » being said by the
    // link without number and « none » by its NOT, the only forms the screen admits.
    private Outcome PairOfCounts(SearchEntityDefinition entity, SearchOperator op, SearchLink a, SearchLink b)
    {
        if (!CountsOfOneLink(entity, a, b) || CountOf(a) is not { } first || CountOf(b) is not { } second)
            return Outcome.None;
        if (first.IsWithin(second))
            return op == SearchOperator.And ? Outcome.KeepFirst : Outcome.KeepSecond;
        if (second.IsWithin(first))
            return op == SearchOperator.And ? Outcome.KeepSecond : Outcome.KeepFirst;
        return Counted(a, op == SearchOperator.And ? first.Intersect(second) : first.Union(second));
    }

    // Two links of a same link to several records, neither variable, whose related records satisfy a same condition, or none.
    private bool CountsOfOneLink(SearchEntityDefinition entity, SearchLink a, SearchLink b) =>
        a.Link == b.Link && entity.Link(a.Link).IsMultiple && !HoldsVariable(a) && !HoldsVariable(b)
        && (a.Condition is null ? b.Condition is null : b.Condition is not null && Same(a.Condition, b.Condition));

    // The link counting the numbers of records of region, in the only forms the screen admits; none when no single number says it.
    private static Outcome Counted(SearchLink a, SearchRegion region)
    {
        if (region.Equals(AtLeastOne))
            return Outcome.Replace(a with { Quantifier = new SearchQuantifier(SearchQuantifierKind.Any) });
        if (region.Equals(SearchRegion.Of(new SearchInterval(0, 0))))
            return Outcome.Replace(new SearchNot(a with { Quantifier = new SearchQuantifier(SearchQuantifierKind.Any) }));
        // Zero is the least number of records: a comparison bounded below by it is not.
        var unbounded = SearchRegion.Of(region.Intervals.Select(i => i.Low == 0 ? i with { Low = -SearchRegion.Unbounded } : i));
        return region.IsEmpty || NumberWriting.Instance.Write(unbounded) is not { } written || written.Comparison == IsSet
            ? Outcome.None
            : Outcome.Replace(a with { Quantifier = new SearchQuantifier(SearchQuantifierKind.Count, written.Comparison, written.Values) });
    }

    // Several conditions on a same link: in OR, those of the links « at least one » of a link to several records, the related
    // record satisfying either; in AND or OR, those of a link to one record, the related record being unique. A single subquery
    // instead of one per link. A link to one record whose condition designates the related record itself is left as it is, which
    // the screen presents as the choice of that record.
    private bool MergeLinks(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions)
    {
        bool Mergeable(SearchCondition condition, out string key)
        {
            key = "";
            if (condition is not SearchLink { Condition: not null } link)
                return false;
            key = link.Link;
            return entity.Link(link.Link).IsMultiple
                ? op == SearchOperator.Or && link.Quantifier is { Kind: SearchQuantifierKind.Any }
                : link.Quantifier is null && !DesignatesRecord(entity, link);
        }

        return MergeBy(conditions, Mergeable, (first, others) =>
        {
            var link = (SearchLink)first;
            return link with { Condition = Combined(op, [link.Condition!, .. others.Select(o => ((SearchLink)o).Condition!)]) };
        });
    }

    // In AND, several « none » of a same link to several records: a single « none », whose link satisfies the OR of their
    // conditions (« no edition that satisfies A, nor any that satisfies B » is « no edition that satisfies A or B »): a single
    // anti-join instead of one per link.
    private bool MergeNoneOfLinks(SearchEntityDefinition entity, SearchOperator op, List<SearchCondition> conditions)
    {
        if (op != SearchOperator.And)
            return false;

        bool Mergeable(SearchCondition condition, out string key)
        {
            var link = NoneOf(entity, condition);
            key = link?.Link ?? "";
            return link is { Condition: not null } && !DesignatesRecord(entity, link);
        }

        return MergeBy(conditions, Mergeable, (first, others) =>
        {
            var link = NoneOf(entity, first)!;
            var merged = link with { Condition = Combined(SearchOperator.Or, [link.Condition!, .. others.Select(o => NoneOf(entity, o)!.Condition!)]) };
            return Rewrapped((SearchNot)first, merged);
        });
    }

    private delegate bool MergeableCondition(SearchCondition condition, out string key);

    // The conditions of a same key, at least two, replaced by the merge of them, at the place of the first.
    private static bool MergeBy(
        List<SearchCondition> conditions, MergeableCondition mergeable, Func<SearchCondition, IReadOnlyList<SearchCondition>, SearchCondition> merge)
    {
        for (var i = 0; i < conditions.Count; i++)
        {
            if (!mergeable(conditions[i], out var key))
                continue;
            var others = Enumerable.Range(i + 1, conditions.Count - i - 1)
                .Where(j => mergeable(conditions[j], out var otherKey) && otherKey == key)
                .ToList();
            if (others.Count == 0)
                continue;
            conditions[i] = merge(conditions[i], [.. others.Select(j => conditions[j])]);
            foreach (var j in Enumerable.Reverse(others))
                conditions.RemoveAt(j);
            return true;
        }
        return false;
    }

    // The conditions combined by op, a group of the same operator spliced: the same group as the screen builds.
    private static SearchGroup Combined(SearchOperator op, IEnumerable<SearchCondition> conditions) =>
        new(op, [.. conditions.SelectMany(c => c is SearchGroup group && group.Operator == op ? group.Conditions : new[] { c })]);

    // The link « at least one » a NOT says « none » of, directly or as the single condition of a group, as the screen writes it.
    private static SearchLink? NoneOf(SearchEntityDefinition entity, SearchCondition condition) =>
        condition is SearchNot { Condition: var inner } && Unwrapped(inner) is SearchLink link && IsAtLeastOne(entity, link) ? link : null;

    private static SearchCondition? Unwrapped(SearchCondition? condition) =>
        condition is SearchGroup { Conditions: [var single] } ? Unwrapped(single) : condition;

    private static SearchNot Rewrapped(SearchNot not, SearchLink link)
    {
        SearchCondition Replace(SearchCondition condition) =>
            condition is SearchGroup { Conditions: [var single] } group ? group with { Conditions = [Replace(single)] } : link;
        return not with { Condition = Replace(not.Condition) };
    }

    // A link to one record whose condition designates that record, which the screen presents as the choice of the record on the
    // line of the link, never among conditions on its data.
    private static bool DesignatesRecord(SearchEntityDefinition entity, SearchLink link) =>
        !entity.Link(link.Link).IsMultiple && link.Condition is SearchCriterion { Field: DesignatedRecord };

    // « At least one » related record (the link to one record: it exists), whatever its condition.
    private static bool IsAtLeastOne(SearchEntityDefinition entity, SearchLink link) =>
        entity.Link(link.Link).IsMultiple ? link.Quantifier is { Kind: SearchQuantifierKind.Any } : link.Quantifier is null;

    // Whether the link implies that the record has at least one related record.
    private bool ImpliesAtLeastOne(SearchEntityDefinition entity, SearchLink link)
    {
        if (!entity.Link(link.Link).IsMultiple)
            return link is { Quantifier: null, Condition: not null };
        return link.Quantifier switch
        {
            { Kind: SearchQuantifierKind.Any } => link.Condition is not null,
            { Kind: SearchQuantifierKind.Count } quantifier => !_variables.Contains(quantifier) && CountOf(link) is { } count && count.IsWithin(AtLeastOne),
            _ => false,
        };
    }

    private static readonly SearchRegion AtLeastOne = SearchRegion.Of(new SearchInterval(1, SearchRegion.Unbounded));

    private static readonly SearchRegion Counts = SearchRegion.Of(new SearchInterval(0, SearchRegion.Unbounded));

    // The numbers of related records a link to several records retains; null for a quantifier still without its values.
    private static SearchRegion? CountOf(SearchLink link)
    {
        switch (link.Quantifier)
        {
            case { Kind: SearchQuantifierKind.Any }:
                return AtLeastOne;
            case { Kind: SearchQuantifierKind.Count, Comparison: { } comparison } quantifier when NumberField.NumberComparisons.Contains(comparison):
                try
                {
                    var values = SearchValues.Of(comparison, quantifier.Values).Select(v => (long)SearchValues.ParseNumber(v)).ToList();
                    return SearchRegion.Of(comparison, values, values)?.Intersect(Counts);
                }
                catch (Exception exception) when (exception is DomainRuleViolationException or ArgumentException or FormatException or OverflowException)
                {
                    return null;
                }
            default:
                return null;
        }
    }

    // Identical conditions, neither holding a variable, whose value the replay gives and which no other equals.
    private bool Same(SearchCondition a, SearchCondition b) =>
        !HoldsVariable(a) && !HoldsVariable(b)
        && JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json);

    private bool HoldsVariable(SearchCondition? condition) => condition switch
    {
        null => false,
        _ when _variables.Contains(condition) => true,
        SearchGroup group => group.Conditions.Any(HoldsVariable),
        SearchNot not => HoldsVariable(not.Condition),
        SearchLink link => link.Quantifier is not null && _variables.Contains(link.Quantifier) || HoldsVariable(link.Condition),
        _ => false,
    };

    /// <summary>The data of a record that designates the record itself, common to every entity.</summary>
    private const string DesignatedRecord = "record";

    private enum OutcomeKind
    {
        None,
        KeepFirst,
        KeepSecond,
        Replace,
    }

    private readonly record struct Outcome(OutcomeKind Kind, SearchCondition? Condition = null)
    {
        public static readonly Outcome None = new(OutcomeKind.None);
        public static readonly Outcome KeepFirst = new(OutcomeKind.KeepFirst);
        public static readonly Outcome KeepSecond = new(OutcomeKind.KeepSecond);

        public static Outcome Replace(SearchCondition condition) => new(OutcomeKind.Replace, condition);
    }

    /// <summary>
    /// What a criterion retains of the values of its data, set: what tells whether one implies another, and the single criterion
    /// two of them may be.
    /// </summary>
    private abstract class Meaning(SearchField data, SearchCriterion criterion)
    {
        protected SearchField Field => data;

        protected SearchCriterion Criterion => criterion;

        /// <summary>
        /// The meaning of <paramref name="criterion"/>; null for one left as it is (no value yet, a value invalid, or a meaning no
        /// meaning here says).
        /// </summary>
        public static Meaning? Of(SearchField field, SearchCriterion criterion)
        {
            if (!field.Comparisons.Contains(criterion.Comparison) || criterion.Comparison == IsNotSet)
                return null;
            if (criterion.Comparison == IsSet)
                return new IsSetMeaning(field, criterion);
            try
            {
                var values = SearchValues.Of(criterion.Comparison, criterion.Values);
                return field switch
                {
                    NumberField => RegionMeaning.OfNumbers(field, criterion, values),
                    DateField date => RegionMeaning.OfDates(date, criterion, values),
                    TextField text => new TextMeaning(text, criterion, values[0]),
                    IdentityField identity => new IdentityMeaning(identity, criterion, values),
                    _ => null,
                };
            }
            catch (Exception exception) when (exception is DomainRuleViolationException or ArgumentException or FormatException or OverflowException)
            {
                return null;
            }
        }

        /// <summary>Whether every data this criterion retains, <paramref name="other"/> retains it.</summary>
        public abstract bool Implies(Meaning other);

        /// <summary>The single criterion retaining what both retain (AND) or what either retains (OR); null if there is none.</summary>
        public virtual SearchCriterion? Combine(Meaning other, SearchOperator op) => null;

        protected SearchCriterion Written(SearchComparison comparison, IReadOnlyList<string>? values) =>
            new(data.Key, comparison, values, criterion.MatchCaseAndAccents);
    }

    // « Is set », which every other comparison implies, a comparison requiring its data to be set.
    private sealed class IsSetMeaning(SearchField field, SearchCriterion criterion) : Meaning(field, criterion)
    {
        public override bool Implies(Meaning other) => other is IsSetMeaning;
    }

    /// <summary>
    /// A number, or a date, whose data is a period that a comparison retains if the period is wholly within the region of days
    /// the comparison designates (<see cref="DateField"/>): what retains a region retains every region that contains it, and
    /// two regions both retain a period if and only if their intersection does. Their union retains a period that either retains
    /// for a data that is a single unit of the region (a number, a day, a year), never for a longer period which neither would
    /// retain whole.
    /// </summary>
    private sealed class RegionMeaning(SearchField field, SearchCriterion criterion, SearchRegion region, bool isPoint, IRegionWriting writing)
        : Meaning(field, criterion)
    {
        public static RegionMeaning OfNumbers(SearchField field, SearchCriterion criterion, IReadOnlyList<string> values)
        {
            var numbers = values.Select(v => (long)SearchValues.ParseNumber(v)).ToList();
            return new RegionMeaning(field, criterion, SearchRegion.Of(criterion.Comparison, numbers, numbers)!, isPoint: true, NumberWriting.Instance);
        }

        // A date known to the year only covers a whole year: it is within an interval tested if and only if that year is, so that
        // the years wholly within each interval say all it retains, as single units. A date that may be a longer period is
        // retained only if it is wholly within one interval tested: two that join (« not between » bounds the wrong way round)
        // form a region holding periods across their join that neither holds, which no region says; null, the criterion left
        // as it is.
        public static RegionMeaning? OfDates(DateField field, SearchCriterion criterion, IReadOnlyList<string> values)
        {
            var dates = values.Select(SearchValues.ParseDate).ToList();
            IEnumerable<SearchInterval> tested = SearchRegion.Tested(
                criterion.Comparison, [.. dates.Select(d => (long)d.First.DayNumber)], [.. dates.Select(d => (long)d.Last.DayNumber)])!;
            if (field.IsPoint && field.Precision == SearchDatePrecision.Year)
                tested = tested.Select(DateWriting.WholeYears);
            var intervals = tested.Where(i => i.Low <= i.High).ToList();
            var region = SearchRegion.Of(intervals);
            if (!field.IsPoint && region.Intervals.Count < intervals.Count)
                return null;
            return new RegionMeaning(field, criterion, region, field.IsPoint, DateWriting.Instance);
        }

        public override bool Implies(Meaning other) =>
            other is IsSetMeaning || other is RegionMeaning meaning && region.IsWithin(meaning.Region);

        public override SearchCriterion? Combine(Meaning other, SearchOperator op)
        {
            if (other is not RegionMeaning meaning || op == SearchOperator.Or && !isPoint)
                return null;
            var combined = op == SearchOperator.And ? region.Intersect(meaning.Region) : region.Union(meaning.Region);
            if (combined.IsEmpty || writing.Write(combined) is not { } written || !Field.Comparisons.Contains(written.Comparison))
                return null;
            return Written(written.Comparison, written.Comparison == IsSet ? null : written.Values);
        }

        private SearchRegion Region => region;
    }

    /// <summary>
    /// A text, whose comparisons imply one another by containing their values: « contains pirates » implies « contains pirate ».
    /// </summary>
    /// <remarks>
    /// Ignoring case and accents, the values are compared folded, each character to its lower-case letter without its accents:
    /// two values folded alike are equal under the collation of the comparison, so that one containing the other is contained in
    /// every text containing the other. That holds unless a boundary of the value contained falls between two letters that one
    /// character of the text may stand for (<c>œ</c> for <c>oe</c>): such a value is left as it is.
    /// </remarks>
    private sealed class TextMeaning : Meaning
    {
        // The pairs of letters a single character stands for, ignoring case and accents (ligatures and ß).
        private static readonly HashSet<string> Expansions = ["ae", "oe", "ss", "ij", "dz", "lj", "nj", "ff", "fi", "fl", "st"];

        private readonly string _value;

        public TextMeaning(TextField field, SearchCriterion criterion, string value) : base(field, criterion)
        {
            var normalized = field.Normalized(value);
            _value = criterion.MatchCaseAndAccents ? normalized : Folded(normalized);
        }

        public override bool Implies(Meaning other)
        {
            if (other is IsSetMeaning)
                return true;
            if (other is not TextMeaning text)
                return false;
            var (value, otherValue) = (_value, text._value);
            return (Criterion.Comparison, text.Criterion.Comparison) switch
            {
                (EqualTo, EqualTo) or (NotEqualTo, NotEqualTo) => value == otherValue,
                (EqualTo or StartsWith or Contains, Contains) => Within(value, otherValue),
                (EqualTo or StartsWith, StartsWith) => Prefix(value, otherValue),
                // Not containing a value, nor any text containing it.
                (DoesNotContain, DoesNotContain) => Within(otherValue, value),
                (DoesNotContain, NotEqualTo) => Within(otherValue, value),
                _ => false,
            };
        }

        // Whether every text containing text contains part, under the collation of the comparison.
        private bool Within(string text, string part)
        {
            for (var start = text.IndexOf(part, StringComparison.Ordinal); start >= 0; start = text.IndexOf(part, start + 1, StringComparison.Ordinal))
            {
                if (Criterion.MatchCaseAndAccents || !SplitsExpansion(text, start) && !SplitsExpansion(text, start + part.Length))
                    return true;
            }
            return false;
        }

        private bool Prefix(string text, string prefix) =>
            text.StartsWith(prefix, StringComparison.Ordinal) && (Criterion.MatchCaseAndAccents || !SplitsExpansion(text, prefix.Length));

        private static bool SplitsExpansion(string text, int boundary) =>
            boundary > 0 && boundary < text.Length && Expansions.Contains(text.Substring(boundary - 1, 2));

        private static string Folded(string value)
        {
            var folded = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                var letters = character.ToString().Normalize(NormalizationForm.FormD)
                    .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    .ToList();
                // One character for one, so that the positions of the folded value are those of the value.
                folded.Append(char.ToLowerInvariant(letters is [var letter] ? letter : character));
            }
            return folded.ToString();
        }
    }

    /// <summary>
    /// A data compared by identity: the values it is one of, or the values it is none of. In OR, « is » and « is one of » join
    /// into a single « is one of »; in AND, « is not » and « is none of » into a single « is none of »: a single comparison to an
    /// array parameter, the same query whatever the number of values.
    /// </summary>
    private sealed class IdentityMeaning : Meaning
    {
        private readonly bool _isOneOf;
        private readonly IReadOnlyList<(object Value, string Written)> _values;

        public IdentityMeaning(IdentityField field, SearchCriterion criterion, IReadOnlyList<string> values) : base(field, criterion)
        {
            _isOneOf = criterion.Comparison is Is or IsOneOf;
            _values = [.. values.Select(v => (field.ValueOf(v), v)).DistinctBy(v => v.Item1)];
        }

        private IEnumerable<object> Values => _values.Select(v => v.Value);

        public override bool Implies(Meaning other) => other switch
        {
            IsSetMeaning => true,
            IdentityMeaning { _isOneOf: true } identity => _isOneOf && Values.All(identity.Values.Contains),
            IdentityMeaning identity => _isOneOf ? !Values.Any(identity.Values.Contains) : identity.Values.All(Values.Contains),
            _ => false,
        };

        public override SearchCriterion? Combine(Meaning other, SearchOperator op)
        {
            if (other is not IdentityMeaning identity || identity._isOneOf != _isOneOf || _isOneOf != (op == SearchOperator.Or))
                return null;
            var values = _values.Concat(identity._values).DistinctBy(v => v.Value).Select(v => v.Written).ToList();
            var comparison = (_isOneOf, values.Count) switch
            {
                (true, 1) => Is,
                (true, _) => IsOneOf,
                (false, 1) => IsNot,
                (false, _) => IsNoneOf,
            };
            return Field.Comparisons.Contains(comparison) ? Written(comparison, values) : null;
        }
    }
}

/// <summary>The single comparison that retains a region, with its values; none if no comparison retains it alone.</summary>
internal interface IRegionWriting
{
    (SearchComparison Comparison, IReadOnlyList<string> Values)? Write(SearchRegion region);
}

/// <summary>
/// The shapes of a region a single comparison retains: everything (« is set »), an interval, bounded on one side or both, or
/// everything but an interval.
/// </summary>
internal abstract class RegionWriting : IRegionWriting
{
    public (SearchComparison Comparison, IReadOnlyList<string> Values)? Write(SearchRegion region)
    {
        const long unbounded = SearchRegion.Unbounded;
        return region.Intervals switch
        {
            [(-unbounded, unbounded)] => (IsSet, []),
            [(-unbounded, var high)] => End(high) is { } end ? (LessThanOrEqualTo, [end]) : null,
            [(var low, unbounded)] => Start(low) is { } start ? (GreaterThanOrEqualTo, [start]) : null,
            [(var low, var high)] => Within(low, high, EqualTo, Between),
            [(-unbounded, var before), (var after, unbounded)] => Within(before + 1, after - 1, NotEqualTo, NotBetween),
            _ => null,
        };
    }

    // The numbers from first to last, or all others, as a single value when they are one (a period), else as their two bounds.
    private (SearchComparison Comparison, IReadOnlyList<string> Values)? Within(
        long first, long last, SearchComparison toPeriod, SearchComparison toBounds)
    {
        if (Period(first, last) is { } period)
            return (toPeriod, [period]);
        return Bounds(first, last) is { } bounds ? (toBounds, [bounds.Start, bounds.End]) : null;
    }

    /// <summary>The two values whose first and last numbers are <paramref name="first"/> and <paramref name="last"/>.</summary>
    protected virtual (string Start, string End)? Bounds(long first, long last) =>
        Start(first) is { } start && End(last) is { } end ? (start, end) : null;

    /// <summary>The value whose first number is <paramref name="number"/>.</summary>
    protected abstract string? Start(long number);

    /// <summary>The value whose last number is <paramref name="number"/>.</summary>
    protected abstract string? End(long number);

    /// <summary>The value whose numbers are those from <paramref name="first"/> to <paramref name="last"/>.</summary>
    protected abstract string? Period(long first, long last);
}

/// <summary>A number, written in decimal digits.</summary>
internal sealed class NumberWriting : RegionWriting
{
    public static readonly NumberWriting Instance = new();

    protected override string? Start(long number) => number is >= int.MinValue and <= int.MaxValue ? number.ToString(CultureInfo.InvariantCulture) : null;

    protected override string? End(long number) => Start(number);

    protected override string? Period(long first, long last) => first == last ? Start(first) : null;
}

/// <summary>A date, as days, written at the coarsest precision whose period starts or ends on the day.</summary>
internal sealed class DateWriting : RegionWriting
{
    public static readonly DateWriting Instance = new();

    /// <summary>The whole years of <paramref name="interval"/>, from their first day to their last; empty if there is none.</summary>
    public static SearchInterval WholeYears(SearchInterval interval) => new(
        interval.Low == -SearchRegion.Unbounded || Day(interval.Low) is { DayOfYear: 1 } ? interval.Low : new DateOnly(Day(interval.Low).Year + 1, 1, 1).DayNumber,
        interval.High == SearchRegion.Unbounded || Day(interval.High) is { Month: 12, Day: 31 } ? interval.High : new DateOnly(Day(interval.High).Year - 1, 12, 31).DayNumber);

    protected override string? Start(long number)
    {
        if (!IsDay(number))
            return null;
        var day = Day(number);
        return day switch
        {
            { Month: 1, Day: 1 } => Year(day),
            { Day: 1 } => Month(day),
            _ => Full(day),
        };
    }

    protected override string? End(long number)
    {
        if (!IsDay(number))
            return null;
        var day = Day(number);
        return day switch
        {
            { Month: 12, Day: 31 } => Year(day),
            _ when day.Day == DateTime.DaysInMonth(day.Year, day.Month) => Month(day),
            _ => Full(day),
        };
    }

    // Both at the same precision, as the screen writes them (one precision for the values of a comparison): the finer of the two.
    protected override (string Start, string End)? Bounds(long first, long last)
    {
        if (Start(first) is not { } start || End(last) is not { } end)
            return null;
        var precision = Math.Max(start.Length, end.Length);
        return (Written(Day(first), precision), Written(Day(last), precision));
    }

    // At the precision a writing of that length has: yyyy, yyyy-MM or yyyy-MM-dd.
    private static string Written(DateOnly day, int length) => length switch
    {
        4 => Year(day),
        7 => Month(day),
        _ => Full(day),
    };

    protected override string? Period(long first, long last)
    {
        if (!IsDay(first) || !IsDay(last))
            return null;
        var (start, end) = (Day(first), Day(last));
        if (start == end)
            return Full(start);
        if (start is { Month: 1, Day: 1 } && end == new DateOnly(start.Year, 12, 31))
            return Year(start);
        return start.Day == 1 && end == start.AddMonths(1).AddDays(-1) ? Month(start) : null;
    }

    // Four digits for the year, as the values are written.
    private static bool IsDay(long number) =>
        number >= new DateOnly(1000, 1, 1).DayNumber && number <= new DateOnly(9999, 12, 31).DayNumber;

    private static DateOnly Day(long number) => DateOnly.FromDayNumber((int)number);

    private static string Year(DateOnly day) => day.ToString("yyyy", CultureInfo.InvariantCulture);

    private static string Month(DateOnly day) => day.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private static string Full(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
