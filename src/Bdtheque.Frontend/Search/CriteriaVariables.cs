using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bdtheque.Contracts.Enums;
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
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ValuesAt(SearchCondition criteria, IEnumerable<string> pointers)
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
    /// The criteria of a saved search as the screen builds them, each condition built from a variable one variable, and, by each
    /// pointer of <paramref name="pointers"/>, the condition built from the one it designates: the screen may write it elsewhere
    /// than the saved search (a condition within a link to a single record said by its path, #768), so that only this condition,
    /// never the pointer, finds it in what the screen writes (<see cref="ValuesOf"/>).
    /// </summary>
    public static (CriteriaGroup Root, IReadOnlyDictionary<string, object> Variables) Read(
        SearchCondition? criteria, SearchSchema schema, EntityKind entity, IReadOnlyList<string>? pointers)
    {
        var variables = new VariableConditions(criteria, pointers);
        var root = CriteriaGroup.From(criteria, schema, entity, variables);
        return (root, variables.ByPointer());
    }

    /// <summary>
    /// The values of the variable conditions of <paramref name="root"/>, by the pointer the saved search keeps for each
    /// (<see cref="Read"/>), as its replay sends them: none for a condition the screen does not build.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ValuesOf(CriteriaGroup root, IReadOnlyDictionary<string, object> variables)
    {
        var written = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        foreach (var (pointer, condition) in Places(root, ""))
            written.TryAdd(condition, pointer);
        var at = ValuesAt(root.ToCondition(), written.Values);
        return variables.ToDictionary(
            variable => variable.Key,
            variable => written.TryGetValue(variable.Value, out var pointer) ? at[pointer] : (IReadOnlyList<string>)[],
            StringComparer.Ordinal);
    }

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

    internal static void SetVariable(object condition, bool variable)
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

    internal static string Index(int index) => index.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The variable conditions of criteria read back, designated by the pointers a saved search keeps into them, by reference: two
/// variable conditions are never the same, their values unknown (decision of the user, fonctionnel/recherche-avancee/recherches-enregistrees.md),
/// even when written alike. Each condition the screen builds from one of them is variable (<see cref="Built{T}"/>).
/// </summary>
internal sealed class VariableConditions
{
    private readonly Dictionary<object, string> _designated = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object> _built = new(ReferenceEqualityComparer.Instance);

    /// <summary>No variable condition.</summary>
    public static VariableConditions None => new(null, null);

    public VariableConditions(SearchCondition? criteria, IEnumerable<string>? pointers)
    {
        var wanted = (pointers ?? []).ToHashSet(StringComparer.Ordinal);
        if (wanted.Count > 0)
            Visit(criteria, "", wanted);
    }

    /// <summary>
    /// <paramref name="node"/>, built from <paramref name="origin"/>, variable when <paramref name="origin"/> is; the screen may
    /// write it elsewhere, but it stays the condition of its pointer.
    /// </summary>
    [return: NotNullIfNotNull(nameof(node))]
    public T? Built<T>(object origin, T? node) where T : class
    {
        if (node is not null && _designated.ContainsKey(origin))
        {
            CriteriaVariables.SetVariable(node, true);
            _built[origin] = node;
        }

        return node;
    }

    /// <summary>Whether <paramref name="condition"/> is, or holds, a variable condition.</summary>
    public bool Hold(SearchCondition? condition) => condition switch
    {
        null => false,
        _ when _designated.ContainsKey(condition) => true,
        SearchGroup group => group.Conditions.Any(Hold),
        SearchNot not => Hold(not.Condition),
        SearchLink link => link.Quantifier is not null && _designated.ContainsKey(link.Quantifier) || Hold(link.Condition),
        _ => false,
    };

    /// <summary>The condition built from the one each pointer designates, for the pointers that designate one the screen builds.</summary>
    public IReadOnlyDictionary<string, object> ByPointer() =>
        _built.ToDictionary(built => _designated[built.Key], built => built.Value, StringComparer.Ordinal);

    private void Visit(object? node, string pointer, HashSet<string> wanted)
    {
        if (node is null)
            return;
        if (wanted.Contains(pointer))
            _designated.TryAdd(node, pointer);
        switch (node)
        {
            case SearchGroup group:
                for (var index = 0; index < group.Conditions.Count; index++)
                    Visit(group.Conditions[index], $"{pointer}/conditions/{CriteriaVariables.Index(index)}", wanted);
                break;
            case SearchNot not:
                Visit(not.Condition, $"{pointer}/condition", wanted);
                break;
            case SearchLink link:
                Visit(link.Condition, $"{pointer}/condition", wanted);
                Visit(link.Quantifier, $"{pointer}/quantifier", wanted);
                break;
        }
    }
}
