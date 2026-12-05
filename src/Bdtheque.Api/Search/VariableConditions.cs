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
        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pointer in pointers)
        {
            if (!wanted.Add(pointer))
                throw new ArgumentException($"Two variables designate the condition at {pointer}.", nameof(pointers));
        }

        var variables = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var found = new HashSet<string>(StringComparer.Ordinal);

        T Designate<T>(T variable, string pointer) where T : class
        {
            found.Add(pointer);
            variables.Add(variable);
            return variable;
        }

        SearchQuantifier? Quantifier(SearchQuantifier? quantifier, string pointer) =>
            quantifier is null || !wanted.Contains(pointer)
                ? quantifier
                : quantifier.Kind == SearchQuantifierKind.Count
                    ? Designate(withoutValues ? quantifier with { Values = null } : quantifier, pointer)
                    : throw new ArgumentException($"The link at {pointer} counts no records, which no value could be given to.", nameof(pointers));

        SearchCondition Rebuild(SearchCondition condition, string pointer)
        {
            if (wanted.Contains(pointer) && condition is not SearchCriterion)
                throw new ArgumentException($"{(pointer.Length == 0 ? "The criteria" : pointer)} designates no condition taking a value.", nameof(pointers));

            return condition switch
            {
                SearchGroup group => group with { Conditions = [.. group.Conditions.Select((c, i) => Rebuild(c, $"{pointer}/conditions/{i}"))] },
                SearchNot not => not with { Condition = Rebuild(not.Condition, $"{pointer}/condition") },
                SearchLink link => link with
                {
                    Condition = link.Condition is null ? null : Rebuild(link.Condition, $"{pointer}/condition"),
                    Quantifier = Quantifier(link.Quantifier, $"{pointer}/quantifier"),
                },
                SearchCriterion criterion when wanted.Contains(pointer) => criterion.Comparison is SearchComparison.IsSet or SearchComparison.IsNotSet
                    ? throw new ArgumentException($"The criterion at {pointer} takes no value.", nameof(pointers))
                    : Designate(withoutValues ? criterion with { Values = null } : criterion, pointer),
                _ => condition,
            };
        }

        var rebuilt = Rebuild(criteria, "");
        if (wanted.Except(found).FirstOrDefault() is { } missing)
            throw new ArgumentException($"Nothing of the criteria at {missing} takes a value.", nameof(pointers));
        return (rebuilt, variables);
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
