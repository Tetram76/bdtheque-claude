using System.Linq.Expressions;
using Bdtheque.Contracts.Search;
using Bdtheque.Domain.Common;
using Microsoft.EntityFrameworkCore.Query;

namespace Bdtheque.Api.Search;

/// <summary>
/// Translates the criteria of an advanced search into the condition of a query on its entity
/// (fonctionnel/recherche-avancee/recherche-avancee.md): EF Core runs it in the database, links included.
/// </summary>
internal static class SearchTranslator
{
    /// <summary>The condition the records of <paramref name="entity"/> must satisfy; every record without criteria.</summary>
    /// <exception cref="ArgumentException">
    /// Criteria the schema does not describe: a technical error, the client building them from it.
    /// </exception>
    public static Expression<Func<T, bool>> Translate<T>(SearchEntityDefinition entity, SearchCondition? criteria, SearchScope scope)
    {
        var record = Expression.Parameter(typeof(T), "record");
        return Expression.Lambda<Func<T, bool>>(criteria is null ? Expression.Constant(true) : BuildRoot(entity, record, criteria, scope), record);
    }

    /// <summary>
    /// Checks that <paramref name="criteria"/> are a search of <paramref name="entity"/>, as their translation
    /// would, without running anything (e.g. criteria saved to be replayed later).
    /// </summary>
    /// <exception cref="ArgumentException">Criteria the schema does not describe.</exception>
    public static void Check(SearchEntityDefinition entity, SearchCondition criteria, SearchScope scope) =>
        _ = BuildRoot(entity, Expression.Parameter(entity.ClrType, "record"), criteria, scope);

    /// <summary>Whether the criteria follow a link to or from the universes, which needs the depth of their hierarchy.</summary>
    public static bool FollowsUniverseHierarchy(SearchEntityDefinition entity, SearchCondition? criteria) => criteria switch
    {
        SearchGroup group => group.Conditions.Any(c => FollowsUniverseHierarchy(entity, c)),
        SearchNot not => FollowsUniverseHierarchy(entity, not.Condition),
        SearchLink link => entity.Link(link.Link) is var definition
                           && (definition.FollowsUniverseHierarchy
                               || FollowsUniverseHierarchy(AdvancedSearchSchema.Of(definition.Target), link.Condition)),
        _ => false,
    };

    // The root of the criteria, a group (or the NOT of one, « aucune ») that may be without condition: the query runs, on every record
    // (or none for « au moins une »), as the screen presents it before any condition.
    private static Expression BuildRoot(SearchEntityDefinition entity, Expression record, SearchCondition criteria, SearchScope scope) =>
        criteria switch
        {
            SearchGroup { Conditions.Count: 0 } group => Combine(group, []),
            SearchNot { Condition: SearchGroup { Conditions.Count: 0 } group } => Expression.Not(Combine(group, [])),
            _ => Build(entity, record, criteria, scope),
        };

    // A nested group without condition is a business error, as a value left missing (decision of the user, #763): it leaves nothing
    // to combine, and would decide its enclosing group in silence, a group « au moins une » without condition being false. The
    // conditions of a linked record left without any are a link without condition (Follow).
    private static Expression Build(SearchEntityDefinition entity, Expression record, SearchCondition condition, SearchScope scope) =>
        condition switch
        {
            SearchGroup { Conditions.Count: 0 } => throw new DomainRuleViolationException(DomainRules.AdvancedSearchGroupEmpty, "A group of the criteria has no condition."),
            SearchGroup group => Combine(group, [.. group.Conditions.Select(c => Build(entity, record, Required(c), scope))]),
            SearchNot not => Expression.Not(Build(entity, record, Required(not.Condition), scope)),
            SearchCriterion criterion => entity.Field(criterion.Field).Build(record, criterion, scope),
            SearchLink link => Follow(entity.Link(link.Link), record, link, scope),
            SearchDataComparison comparison => CompareData(entity, record, comparison, scope),
            _ => throw new ArgumentException($"Unknown condition {condition.GetType().Name}.", nameof(condition)),
        };

    private static Expression CompareData(SearchEntityDefinition entity, Expression record, SearchDataComparison comparison, SearchScope scope)
    {
        var field = entity.Field(comparison.Field);
        var other = comparison.Other ?? throw new ArgumentException("A comparison of data without its other data.", nameof(comparison));
        return Reach(entity, record, other.Links ?? [], scope, (target, targetRecord) => field.Build(record, comparison, target.Field(other.Field), targetRecord, scope));
    }

    // The condition on the record that links, each to one record, lead to from record: it must exist.
    private static Expression Reach(
        SearchEntityDefinition entity, Expression record, IReadOnlyList<string> links, SearchScope scope,
        Func<SearchEntityDefinition, Expression, Expression> condition)
    {
        if (links.Count == 0)
            return condition(entity, record);

        var definition = entity.Link(links[0]);
        if (definition.IsMultiple)
            throw new ArgumentException($"{definition.Key} leads to several records, among which no other data is chosen.", nameof(links));
        var (target, related) = Related(definition, record, scope);
        if (related.Type == target.ClrType)
            return Expression.AndAlso(
                Expression.NotEqual(related, Expression.Constant(null, related.Type)), Reach(target, related, [.. links.Skip(1)], scope, condition));
        var relatedRecord = Expression.Parameter(target.ClrType, "related");
        return Call(
            nameof(Enumerable.Any), related, target.ClrType,
            Expression.Lambda(Reach(target, relatedRecord, [.. links.Skip(1)], scope, condition), relatedRecord));
    }

    // Empty, AND holds for every record, and OR for none: the neutral element of each.
    private static Expression Combine(SearchGroup group, IReadOnlyList<Expression> conditions)
    {
        Func<Expression, Expression, Expression> combine = group.Operator switch
        {
            SearchOperator.And => Expression.AndAlso,
            SearchOperator.Or => Expression.OrElse,
            _ => throw new ArgumentOutOfRangeException(nameof(group), group.Operator, "Not an operator."),
        };
        return conditions.Count == 0 ? Expression.Constant(group.Operator == SearchOperator.And) : conditions.Aggregate(combine);
    }

    private static Expression Follow(SearchLinkDefinition definition, Expression record, SearchLink link, SearchScope scope)
    {
        var (target, related) = Related(definition, record, scope);
        var relatedRecord = Expression.Parameter(target.ClrType, "related");
        // The conditions of the linked record left without any, as the screen sends them, a link without condition: the query runs,
        // on every linked record (decision of the user, #763).
        var condition = link.Condition is null or SearchGroup { Conditions.Count: 0 }
            ? null
            : Expression.Lambda(Build(target, relatedRecord, link.Condition, scope), relatedRecord);

        if (!definition.IsMultiple)
        {
            if (link.Quantifier is not null)
                throw new ArgumentException($"{definition.Key} leads to one record, which no quantifier applies to.", nameof(link));
            // Through a navigation, the record itself; otherwise, a sequence of at most one.
            if (related.Type == target.ClrType)
                return Expression.AndAlso(
                    Expression.NotEqual(related, Expression.Constant(null, related.Type)),
                    condition is null ? Expression.Constant(true) : ReplacingExpressionVisitor.Replace(relatedRecord, related, condition.Body));
            return Call(nameof(Enumerable.Any), related, target.ClrType, condition);
        }

        var quantifier = link.Quantifier
                         ?? throw new ArgumentException($"{definition.Key} leads to several records, which a quantifier must count.", nameof(link));
        return quantifier.Kind switch
        {
            SearchQuantifierKind.Any => Call(nameof(Enumerable.Any), related, target.ClrType, condition),
            SearchQuantifierKind.Count => CompareCount(Call(nameof(Enumerable.Count), related, target.ClrType, condition), quantifier, scope),
            _ => throw new ArgumentOutOfRangeException(nameof(link), quantifier.Kind, "Not a quantifier."),
        };
    }

    // A variable number of criteria only checked, whose values the replay gives, is checked for its comparison alone.
    private static Expression CompareCount(Expression count, SearchQuantifier quantifier, SearchScope scope)
    {
        var comparison = quantifier.Comparison is { } c && NumberField.NumberComparisons.Contains(c)
            ? c
            : throw new ArgumentException($"A number of related records is compared as a number, not by {quantifier.Comparison}.", nameof(quantifier));
        if (scope.IsVariable(quantifier))
            return Expression.Constant(true);
        var values = SearchValues.Of(comparison, quantifier.Values);
        if (SaidAnotherWay(comparison, values) is { } rule)
            throw new DomainRuleViolationException(
                rule, $"A number {comparison} {string.Join(", ", values)} says what another condition says.");
        return NumberField.CompareNumber(count, comparison, values);
    }

    // The rule a number compared so breaks when it says what another condition says, a same thing being said one way only
    // (fonctionnel/recherche-avancee/liens-entre-entites.md): « au moins un », false on zero and true on every other number of
    // records, which the link without a number says; « aucun », true on zero and false on every other, which the NOT of that link
    // says. The very comparison the search translates is evaluated: a comparison of numbers changes only at its values, so it is
    // evaluated on 1, on each value and the numbers on either side of it, and past the greatest, the numbers between two of them
    // being compared alike. Their count follows that of the values, never their size, which no field bounds.
    private static string? SaidAnotherWay(SearchComparison comparison, IReadOnlyList<string> values)
    {
        var number = Expression.Parameter(typeof(int), "number");
        var holds = Expression.Lambda<Func<int, bool>>(SearchValues.Inlined(NumberField.CompareNumber(number, comparison, values)), number)
            .Compile(preferInterpretation: true);
        var onZero = holds(0);
        var turns = values.Select(SearchValues.ParseNumber).SelectMany(v => new[] { (long)v - 1, v, (long)v + 1 });
        if (!turns.Append(1).Where(n => n is >= 1 and <= int.MaxValue).All(n => holds((int)n) != onZero))
            return null;
        return onZero ? DomainRules.AdvancedSearchCountSaysNone : DomainRules.AdvancedSearchCountSaysAtLeastOne;
    }

    // Any, All or Count of the related records: those of Queryable on a query (the related records reached
    // without navigation), of Enumerable on a navigation.
    private static Expression Call(string method, Expression related, Type type, LambdaExpression? condition)
    {
        var isQuery = typeof(IQueryable<>).MakeGenericType(type).IsAssignableFrom(related.Type);
        var declaringType = isQuery ? typeof(Queryable) : typeof(Enumerable);
        Expression[] arguments = condition is null
            ? [related]
            : [related, isQuery ? Expression.Quote(condition) : condition];
        return Expression.Call(declaringType, method, [type], arguments);
    }

    // The entity a link leads to, and the related records of record: the record itself through a navigation,
    // a sequence otherwise.
    private static (SearchEntityDefinition Target, Expression Related) Related(SearchLinkDefinition definition, Expression record, SearchScope scope)
    {
        var lambda = definition.Related(scope);
        return (AdvancedSearchSchema.Of(definition.Target), Unwrapped(ReplacingExpressionVisitor.Replace(lambda.Parameters[0], record, lambda.Body)));
    }

    // A query declared as a sequence carries a conversion its methods do not need.
    private static Expression Unwrapped(Expression related) =>
        related is UnaryExpression { NodeType: ExpressionType.Convert } conversion && typeof(IQueryable).IsAssignableFrom(conversion.Operand.Type)
            ? conversion.Operand
            : related;

    private static SearchCondition Required(SearchCondition? condition) =>
        condition ?? throw new ArgumentException("A combination without its condition.", nameof(condition));
}
