using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bdtheque.Domain.Common;
using Bdtheque.Domain.Entities.Common;
using Bdtheque.Domain.Enums;

namespace Bdtheque.Domain.Entities;

/// <summary>
/// An advanced search the administrator saved under a name, replayed in the consultation with the values
/// of its variable conditions (modele-metier/recherche-enregistree.md; fonctionnel/recherche-avancee/recherches-enregistrees.md).
/// </summary>
/// <remarks>
/// The criteria are the JSON the advanced search takes (its contract), which the API reads and checks
/// against what the search describes; the domain only sees a tree of objects. A variable condition is one of
/// them, designated by a JSON pointer (RFC 6901) into the criteria, without a name or a value: the value it was
/// built with is not kept, being of no use to the replay, which gives it its own (decision of the user).
/// </remarks>
public sealed class SavedSearch : EntityBase, IAggregateRoot
{
    private const string ValuesProperty = "values";

    // Stored as entered, read back by the API: the texts keep their own characters.
    private static readonly JsonSerializerOptions WriteOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly List<SavedSearchDesignation> _designations = [];

    public string Name { get; private set; } = null!;

    // Stored rather than computed at read time, so that the database can filter the list of the searches on it and index it
    // (choix-implementation/api/navigation-par-initiale-mise-en-oeuvre.md). Derived from the name, as sorted.
    public string NavigationEntry { get; private set; } = null!;

    /// <summary>What the search retains, described as the administrator needs; <c>null</c> without any.</summary>
    public string? Description { get; private set; }

    public EntityKind Entity { get; private set; }
    public string Criteria { get; private set; } = null!;
    public SearchVariables Variables { get; private set; } = SearchVariables.Empty;

    /// <summary>
    /// The records the constant conditions of the criteria designate: each one's deletion is refused while the
    /// search designates it (fonctionnel/regles-metier/suppression-des-entites.md).
    /// </summary>
    public IReadOnlyCollection<SavedSearchDesignation> Designations => _designations.AsReadOnly();

    // EF Core parameterless constructor
    private SavedSearch() { }

    public SavedSearch(
        string name, string? description, EntityKind entity, string criteria, IEnumerable<string> variables, IEnumerable<DesignatedRecord> designated)
    {
        SetName(name);
        SetDescription(description);
        SetSearch(entity, criteria, variables, designated);
    }

    public void SetName(string name)
    {
        Name = DomainText.Required(name, DomainRules.SavedSearchNameRequired, "A saved search must have a name.", this, nameof(Name));
        NavigationEntry = NavigationEntryCalculator.Compute(Name);
    }

    public void SetDescription(string? description) => Description = DomainText.NullIfBlank(description);

    /// <summary>
    /// Replaces what the search looks for: its variables designate conditions of its criteria, and some of
    /// these conditions designate records, so the four are written together.
    /// </summary>
    /// <param name="variables">
    /// The JSON pointers to the variable conditions, each an object of the criteria without values: which
    /// conditions take a value, only the schema of the advanced search tells, its reader.
    /// </param>
    /// <param name="designated">
    /// The records the constant conditions designate, which only the schema of the advanced search can tell:
    /// the API reads them in the criteria it checks.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Criteria that are not a JSON object, or a variable that does not designate a condition of them, one
    /// that keeps its values, or the condition of another variable: the client builds them from the criteria it
    /// sends.
    /// </exception>
    public void SetSearch(EntityKind entity, string criteria, IEnumerable<string> variables, IEnumerable<DesignatedRecord> designated)
    {
        EnumGuard.EnsureDefined(entity, nameof(entity));
        var records = designated.Distinct().ToList();
        foreach (var record in records)
        {
            EnumGuard.EnsureDefined(record.Kind, nameof(designated));
            // An intent is only the wish to acquire another record, which the search designates instead.
            if (record.Kind == EntityKind.PurchaseIntent)
                throw new DomainRuleViolationException(
                    DomainRules.SavedSearchPurchaseIntentDesignated, $"A saved search cannot designate the purchase intent {record.Id}.");
        }

        var tree = Parse(criteria);
        var checkedVariables = new List<string>();
        foreach (var location in variables)
        {
            if (checkedVariables.Contains(location))
                throw new ArgumentException($"Two variables designate the condition at {location}.", nameof(variables));
            if (ConditionAt(tree, location).ContainsKey(ValuesProperty))
                throw new ArgumentException($"The variable condition at {location} keeps values, which the replay gives.", nameof(variables));
            checkedVariables.Add(location);
        }

        Entity = entity;
        Criteria = criteria;
        Variables = new SearchVariables(checkedVariables);
        // Only the difference is written: a designation kept stays the same row.
        _designations.RemoveAll(d => !records.Contains(d.Record));
        _designations.AddRange(records.Where(r => !_designations.Exists(d => d.Record == r)).Select(r => new SavedSearchDesignation(r)));
    }

    /// <summary>The criteria to replay: each variable condition given its values, by its pointer.</summary>
    /// <remarks>
    /// A variable left without values stays so, which the advanced search reports as a value missing, a business
    /// error: every variable condition receives one.
    /// </remarks>
    /// <exception cref="ArgumentException">Values for a condition that is not one of the variables.</exception>
    public string CriteriaWith(IReadOnlyDictionary<string, IReadOnlyList<string>> values)
    {
        var tree = Parse(Criteria);
        foreach (var (location, given) in values)
        {
            if (!Variables.Contains(location))
                throw new ArgumentException($"The search has no variable condition at {location}.", nameof(values));
            ConditionAt(tree, location)[ValuesProperty] = new JsonArray([.. given.Select(v => (JsonNode)JsonValue.Create(v))]);
        }

        return tree.ToJsonString(WriteOptions);
    }

    private static JsonObject Parse(string criteria)
    {
        try
        {
            return JsonNode.Parse(criteria) as JsonObject
                   ?? throw new ArgumentException("The criteria of a search are a JSON object.", nameof(criteria));
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("The criteria of a search are a JSON object.", nameof(criteria), exception);
        }
    }

    // The condition a JSON pointer designates: an object of the criteria, the whole of them for the empty pointer.
    private static JsonObject ConditionAt(JsonObject tree, string location)
    {
        if (location.Length > 0 && location[0] != '/')
            throw new ArgumentException($"'{location}' is not a JSON pointer into the criteria.", nameof(location));

        var tokens = location.Length == 0
            ? []
            : location[1..].Split('/').Select(t => t.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal));
        // A token that finds nothing leaves no node, which every following token keeps so.
        JsonNode? node = tree;
        foreach (var token in tokens)
        {
            node = node switch
            {
                JsonObject obj => obj[token],
                JsonArray array when IsIndex(token, out var i) && i < array.Count => array[i],
                _ => null,
            };
        }

        return node as JsonObject
               ?? throw new ArgumentException($"{location} designates no condition of the criteria.", nameof(location));
    }

    // An index of an array, in decimal, without a leading zero (RFC 6901): parsed without any sign, space or separator,
    // only ASCII digits are read, an empty token being none.
    private static bool IsIndex(string token, out int index)
    {
        index = 0;
        return (token == "0" || !token.StartsWith('0'))
               && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }
}

/// <summary>A record, of any entity, by its identifier.</summary>
public sealed record DesignatedRecord(EntityKind Kind, Guid Id);

/// <summary>
/// A record a saved search designates, by a constant condition: a reference, whose deletion is refused while the
/// search designates it (fonctionnel/regles-metier/suppression-des-entites.md).
/// </summary>
public sealed class SavedSearchDesignation
{
    // EF Core parameterless constructor
    private SavedSearchDesignation() { }

    internal SavedSearchDesignation(DesignatedRecord record)
    {
        Kind = record.Kind;
        RecordId = record.Id;
    }

    public EntityKind Kind { get; private set; }
    public Guid RecordId { get; private set; }

    internal DesignatedRecord Record => new(Kind, RecordId);
}

/// <summary>
/// The variable conditions of a saved search, each by its JSON pointer (RFC 6901) into the criteria, in their order,
/// compared by value.
/// </summary>
public sealed class SearchVariables(IEnumerable<string> locations) : IReadOnlyList<string>, IEquatable<SearchVariables>
{
    private readonly string[] _locations = [.. locations];

    public static SearchVariables Empty { get; } = new([]);

    public int Count => _locations.Length;

    public string this[int index] => _locations[index];

    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)_locations).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(SearchVariables? other) => other is not null && _locations.SequenceEqual(other._locations);

    public override bool Equals(object? obj) => Equals(obj as SearchVariables);

    public override int GetHashCode() => _locations.Aggregate(0, (hash, location) => HashCode.Combine(hash, location));
}
