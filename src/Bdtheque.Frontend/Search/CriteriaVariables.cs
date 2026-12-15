using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bdtheque.Contracts.Search;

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

    /// <summary>
    /// The criteria of a saved search, each variable condition given its values, by its pointer, as the API replays it
    /// (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md, Rejeu): the model of a new search
    /// (fonctionnel/recherche-avancee/recherches-enregistrees.md). A pointer that designates no condition is left out.
    /// </summary>
    public static SearchCondition Fill(SearchCondition criteria, IReadOnlyDictionary<string, IReadOnlyList<string>>? values)
    {
        if (values is null || values.Count == 0)
            return criteria;

        var tree = JsonSerializer.SerializeToNode(criteria, JsonSerializerOptions.Web)!;
        foreach (var (pointer, given) in values)
        {
            if (At(tree, pointer) is JsonObject condition)
                condition["values"] = new JsonArray([.. given.Select(v => (JsonNode?)JsonValue.Create(v))]);
        }

        return tree.Deserialize<SearchCondition>(JsonSerializerOptions.Web)!;
    }

    /// <summary>
    /// The values of the conditions of <paramref name="criteria"/> that <paramref name="pointers"/> designate, as the replay of a
    /// saved search sends them: none for a pointer that designates no condition.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ValuesAt(SearchCondition criteria, IEnumerable<string> pointers)
    {
        var tree = JsonSerializer.SerializeToNode(criteria, JsonSerializerOptions.Web)!;
        var values = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var pointer in pointers)
        {
            values[pointer] = At(tree, pointer) is JsonObject { } condition && condition["values"] is JsonArray array
                ? [.. array.Select(v => v?.GetValue<string>() ?? string.Empty)]
                : [];
        }

        return values;
    }

    /// <summary>
    /// The conditions of <paramref name="criteria"/> that <paramref name="pointers"/> designate, by reference: two variable
    /// conditions are never the same, their values unknown (decision of the user, fonctionnel/recherche-avancee/recherches-enregistrees.md),
    /// even when written alike.
    /// </summary>
    public static IReadOnlySet<object> Designated(SearchCondition? criteria, IEnumerable<string>? pointers)
    {
        var wanted = (pointers ?? []).ToHashSet(StringComparer.Ordinal);
        var designated = new HashSet<object>(ReferenceEqualityComparer.Instance);

        void Visit(object? node, string pointer)
        {
            if (node is null)
                return;
            if (wanted.Contains(pointer))
                designated.Add(node);
            switch (node)
            {
                case SearchGroup group:
                    for (var index = 0; index < group.Conditions.Count; index++)
                        Visit(group.Conditions[index], $"{pointer}/conditions/{Index(index)}");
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

        if (wanted.Count > 0)
            Visit(criteria, "");
        return designated;
    }

    /// <summary>Whether <paramref name="condition"/> is, or holds, one of <paramref name="variables"/>.</summary>
    public static bool Holds(SearchCondition? condition, IReadOnlySet<object> variables) => condition switch
    {
        null => false,
        _ when variables.Contains(condition) => true,
        SearchGroup group => group.Conditions.Any(c => Holds(c, variables)),
        SearchNot not => Holds(not.Condition, variables),
        SearchLink link => link.Quantifier is not null && variables.Contains(link.Quantifier) || Holds(link.Condition, variables),
        _ => false,
    };

    // The node a JSON pointer designates (RFC 6901), none when a token finds nothing.
    private static JsonNode? At(JsonNode tree, string pointer)
    {
        if (!pointer.StartsWith('/'))
            return null;

        JsonNode? node = tree;
        foreach (var token in pointer[1..].Split('/').Select(t => t.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)))
        {
            node = node switch
            {
                JsonObject obj => obj[token],
                JsonArray array when int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < array.Count => array[index],
                _ => null,
            };
        }

        return node;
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
                yield return (Within(rule, pointer), rule);
                break;
            case CriteriaLink { IsMultiple: true } link:
                foreach (var place in Counted(link, Within(link, pointer)))
                    yield return place;
                break;
            case CriteriaLink { TakesValues: true } link:
                yield return ($"{Within(link, pointer)}/condition", link);
                break;
        }
    }

    // The pointer of the own condition of a condition, within the links of its path (CriteriaCondition.ToCondition).
    private static string Within(CriteriaCondition condition, string pointer) =>
        pointer + string.Concat(Enumerable.Repeat("/condition", condition.Path.Count));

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
