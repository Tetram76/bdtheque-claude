using System.Text.Json;
using System.Text.Json.Serialization;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Search;

namespace Bdtheque.Frontend.Entries;

/// <summary>
/// A saved search as its side panel holds it (visuel/listes/saisie-selon-l-entite.md), changed or new: its name and its
/// description as typed, with the version it was read at and the dates of the record; its criteria, those of the screen of the
/// advanced search under the panel, a datum like the others, offered again once the search is reloaded after it was modified
/// meanwhile (#779). Persisted from the prerendering into the interactive circuit, which reads it once.
/// </summary>
public sealed class SavedSearchEntry
{
    /// <summary>None for a new saved search.</summary>
    public Guid? Id { get; set; }

    /// <summary>The version the search was read at, which its saving is written under.</summary>
    public uint Version { get; set; }

    public string? Name { get; set; }

    public string? Description { get; set => field = EntryText.Typed(value); }

    /// <summary>The criteria, as the screen builds them: those of the screen, or, for the search as read, those it saved.</summary>
    public SavedSearchCriteria? Search { get; set; }

    public DateTimeOffset? CreatedAt { get; set; }

    public DateTimeOffset? ModifiedAt { get; set; }

    public static SavedSearchEntry Of(SavedSearchForm search) => new()
    {
        Id = search.Id,
        Version = search.Version,
        Name = search.Content.Name,
        Description = search.Content.Description,
        CreatedAt = search.CreatedAt,
        ModifiedAt = search.ModifiedAt,
    };

    public static SavedSearchEntry New() => new();

    public SavedSearchEntry Copy() => (SavedSearchEntry)MemberwiseClone();

    /// <summary>The search to save: its name and description, the criteria of the screen and their variable conditions.</summary>
    public SavedSearchContent ToContent(EntityKind entity, SearchCondition criteria, IReadOnlyList<string> variables) =>
        new(Name ?? "", Description, entity, criteria, variables);
}

/// <summary>
/// The criteria of a saved search, with the entity they search and their variable conditions, as the screen of the advanced
/// search builds them: two criteria saying the same thing are written the same way, and compared by <see cref="Key"/>.
/// </summary>
public sealed record SavedSearchCriteria(EntityKind Entity, SearchCondition Criteria, IReadOnlyList<string> Variables)
{
    /// <summary>What tells two criteria apart; not persisted with them, which it derives from.</summary>
    [JsonIgnore]
    public string Key => JsonSerializer.Serialize(new { Entity, Criteria, Variables }, JsonSerializerOptions.Web);

    /// <summary>
    /// Saved criteria, as the screen builds them once it presents them (Search/CriteriaDraft.cs): what it does not build left out,
    /// the variable conditions designated by the pointers it writes.
    /// </summary>
    public static SavedSearchCriteria Built(SavedSearchContent saved, SearchSchema schema)
    {
        var root = CriteriaGroup.From(saved.Criteria, schema, saved.Entity, saved.Variables);
        CriteriaVariables.Mark(root, saved.Variables);
        return new(saved.Entity, root.ToCondition(), CriteriaVariables.Pointers(root));
    }
}
