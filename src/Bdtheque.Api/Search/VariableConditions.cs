using Bdtheque.Contracts.Search;

namespace Bdtheque.Api.Search;

/// <summary>
/// The variable conditions of criteria (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md): each
/// designated by a JSON pointer (RFC 6901) into the criteria as their contract writes them, a criterion that takes a value or the
/// quantifier of a link that counts its records, whose values the replay gives.
/// </summary>
/// <remarks>
/// The conditions are records, compared by value: two identical conditions at two places of the criteria are told apart by
/// their reference, which a rewrite keeps for a condition it moves.
/// </remarks>
internal static class VariableConditions
{
    /// <summary>
    /// The criteria with the variable conditions <paramref name="pointers"/> designate left without values, and these
    /// conditions, by reference.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A pointer designating nothing, or no condition that takes a value, or the condition of another one: a technical error,
    /// the client building the pointers from the criteria it sends.
    /// </exception>
    public static (SearchCondition Criteria, IReadOnlySet<object> Variables) WithoutValues(SearchCondition criteria, IReadOnlyList<string> pointers) =>
        Designated(criteria, pointers, withoutValues: true);

    /// <summary>
    /// The variable conditions <paramref name="pointers"/> designate in <paramref name="criteria"/>, by reference, their values
    /// kept: criteria still being built (e.g. those the advanced search optimizes, <see cref="SearchOptimizer"/>).
    /// </summary>
    /// <exception cref="ArgumentException">As <see cref="WithoutValues"/>.</exception>
    public static IReadOnlySet<object> Of(SearchCondition criteria, IReadOnlyList<string> pointers) =>
        Designated(criteria, pointers, withoutValues: false).Variables;

    private static (SearchCondition Criteria, IReadOnlySet<object> Variables) Designated(
        SearchCondition criteria, IReadOnlyList<string> pointers, bool withoutValues)
    {
        if (pointers.CountBy(pointer => pointer, StringComparer.Ordinal).FirstOrDefault(count => count.Value > 1) is { Key: { } twice })
            throw new ArgumentException($"Two variables designate the condition at {twice}.", nameof(pointers));

        var designation = new Designation(pointers, withoutValues);
        var rebuilt = designation.Rebuild(criteria, "");
        if (designation.Refusal is { } refusal)
            throw new ArgumentException(refusal, nameof(pointers));
        return (rebuilt, designation.Variables);
    }

    /// <summary>
    /// The criteria rebuilt, each condition a pointer designates made variable. A pointer that designates no condition taking a
    /// value is refused, and the refusal reported by the caller, whose pointers are wrong.
    /// </summary>
    private sealed class Designation(IReadOnlyList<string> pointers, bool withoutValues)
    {
        private readonly HashSet<string> _wanted = new(pointers, StringComparer.Ordinal);
        private readonly HashSet<string> _found = new(StringComparer.Ordinal);
        private readonly List<string> _refusals = [];

        public HashSet<object> Variables { get; } = new(ReferenceEqualityComparer.Instance);

        /// <summary>The first pointer refused, in the order of the criteria, then the first that designates nothing; none if all hold.</summary>
        public string? Refusal =>
            _refusals.FirstOrDefault()
            ?? (_wanted.Except(_found).FirstOrDefault() is { } missing ? $"Nothing of the criteria at {missing} takes a value." : null);

        public SearchCondition Rebuild(SearchCondition condition, string pointer)
        {
            if (_wanted.Contains(pointer))
            {
                if (condition is SearchCriterion criterion)
                    return Criterion(criterion, pointer);
                var designated = pointer.Length == 0 ? "The criteria" : pointer;
                return Refuse(condition, $"{designated} designates no condition taking a value.");
            }

            return condition switch
            {
                SearchGroup group => group with { Conditions = [.. group.Conditions.Select((c, i) => Rebuild(c, $"{pointer}/conditions/{i}"))] },
                SearchNot not => not with { Condition = Rebuild(not.Condition, $"{pointer}/condition") },
                SearchLink link => link with
                {
                    Condition = link.Condition is null ? null : Rebuild(link.Condition, $"{pointer}/condition"),
                    Quantifier = link.Quantifier is null ? null : Quantifier(link.Quantifier, $"{pointer}/quantifier"),
                },
                _ => condition,
            };
        }

        private SearchCriterion Criterion(SearchCriterion criterion, string pointer)
        {
            if (criterion.Comparison is SearchComparison.IsSet or SearchComparison.IsNotSet)
                return Refuse(criterion, $"The criterion at {pointer} takes no value.");
            return Designate(withoutValues ? criterion with { Values = null } : criterion, pointer);
        }

        private SearchQuantifier Quantifier(SearchQuantifier quantifier, string pointer)
        {
            if (!_wanted.Contains(pointer))
                return quantifier;
            if (quantifier.Kind != SearchQuantifierKind.Count)
                return Refuse(quantifier, $"The link at {pointer} counts no records, which no value could be given to.");
            return Designate(withoutValues ? quantifier with { Values = null } : quantifier, pointer);
        }

        private T Designate<T>(T variable, string pointer) where T : class
        {
            _found.Add(pointer);
            Variables.Add(variable);
            return variable;
        }

        private T Refuse<T>(T condition, string reason)
        {
            _refusals.Add(reason);
            return condition;
        }
    }

    /// <summary>The pointers to <paramref name="variables"/> in <paramref name="criteria"/>, in the order of the criteria.</summary>
    public static IReadOnlyList<string> PointersOf(SearchCondition criteria, IReadOnlySet<object> variables)
    {
        var pointers = new List<string>();

        void Visit(object? node, string pointer)
        {
            if (node is not null && variables.Contains(node))
                pointers.Add(pointer);
            switch (node)
            {
                case SearchGroup group:
                    for (var index = 0; index < group.Conditions.Count; index++)
                        Visit(group.Conditions[index], $"{pointer}/conditions/{index}");
                    break;
                case SearchNot not:
                    Visit(not.Condition, $"{pointer}/condition");
                    break;
                case SearchLink link:
                    Visit(link.Condition, $"{pointer}/condition");
                    Visit(link.Quantifier, $"{pointer}/quantifier");
                    break;
            }
        }

        Visit(criteria, "");
        return pointers;
    }
}
