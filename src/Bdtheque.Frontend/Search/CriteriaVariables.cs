using System.Globalization;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// The variable conditions of the criteria built on the screen (fonctionnel/recherche-avancee/recherches-enregistrees.md), which
/// the screen marks on the conditions themselves, and the API designates by their JSON pointers (RFC 6901) into the criteria as
/// the screen writes them (<see cref="CriteriaNode.ToCondition"/>; choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md):
/// a criterion compared to values, the records a link to a single record designates, or a number of the records of a link.
/// </summary>
public static class CriteriaVariables
{
    /// <summary>The pointers of the variable conditions of <paramref name="root"/>, in the order of the criteria.</summary>
    public static IReadOnlyList<string> Pointers(CriteriaGroup root) =>
        [.. Places(root, "").Where(p => IsVariable(p.Condition)).Select(p => p.Pointer).Distinct()];

    /// <summary>
    /// Marks variable the conditions of <paramref name="root"/> that <paramref name="pointers"/> designate, the others constant: a
    /// pointer that designates no condition taking values designates none.
    /// </summary>
    public static void Mark(CriteriaGroup root, IEnumerable<string>? pointers)
    {
        var designated = (pointers ?? []).ToHashSet(StringComparer.Ordinal);
        foreach (var place in Places(root, ""))
            SetVariable(place.Condition, false);
        foreach (var place in Places(root, "").Where(p => designated.Contains(p.Pointer)))
            SetVariable(place.Condition, true);
    }

    private static bool IsVariable(object condition) => condition switch
    {
        CriteriaRule rule => rule.IsVariable,
        CriteriaLink link => link.IsVariable,
        LinkCount count => count.IsVariable,
        _ => false,
    };

    private static void SetVariable(object condition, bool variable)
    {
        switch (condition)
        {
            case CriteriaRule rule:
                rule.IsVariable = variable;
                break;
            case CriteriaLink link:
                link.IsVariable = variable;
                break;
            case LinkCount count:
                count.IsVariable = variable;
                break;
        }
    }

    // Each condition that may be variable, at the pointer of what it writes. The conditions on the records of a link counted
    // several times are written once per number, each link carrying them: one condition at as many pointers.
    private static IEnumerable<(string Pointer, object Condition)> Places(CriteriaNode node, string pointer)
    {
        switch (node)
        {
            case CriteriaGroup group:
                // « aucune » is the NOT of the OR of its conditions.
                var conditions = group.Mode == GroupMode.None ? $"{pointer}/condition/conditions" : $"{pointer}/conditions";
                for (var index = 0; index < group.Children.Count; index++)
                {
                    foreach (var place in Places(group.Children[index], $"{conditions}/{Index(index)}"))
                        yield return place;
                }
                break;
            case CriteriaRule rule when rule.TakesValues:
                yield return (pointer, rule);
                break;
            case CriteriaLink { IsMultiple: true } link:
                foreach (var place in Counted(link, pointer))
                    yield return place;
                break;
            case CriteriaLink { TakesValues: true } link:
                yield return ($"{pointer}/condition", link);
                break;
            case CriteriaLink { IsBlock: true, Block.Children.Count: > 0 } link:
                foreach (var place in Places(link.Block, $"{pointer}/condition"))
                    yield return place;
                break;
        }
    }

    // A link to several records: one link without number; one link per number, joined by OR when there are several.
    private static IEnumerable<(string Pointer, object Condition)> Counted(CriteriaLink link, string pointer)
    {
        var links = link.Counts.Count > 1
            ? link.Counts.Select((count, index) => ((LinkCount?)count, $"{pointer}/conditions/{Index(index)}"))
            : [(link.Counts.FirstOrDefault(), pointer)];
        foreach (var (count, at) in links)
        {
            if (count is not null)
                yield return ($"{at}/quantifier", count);
            if (link.Conditions is { Children.Count: > 0 } conditions)
            {
                foreach (var place in Places(conditions, $"{at}/condition"))
                    yield return place;
            }
        }
    }

    private static string Index(int index) => index.ToString(CultureInfo.InvariantCulture);
}
