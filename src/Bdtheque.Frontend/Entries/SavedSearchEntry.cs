using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Frontend.Entries;

/// <summary>
/// A saved search as its side panel holds it (visuel/listes/saisie-selon-l-entite.md), changed or new: its name and its
/// description as typed, with the version it was read at; its criteria are those of the screen of the advanced search under the
/// panel. Persisted from the prerendering into the interactive circuit, which reads it once.
/// </summary>
public sealed class SavedSearchEntry
{
    /// <summary>None for a new saved search.</summary>
    public Guid? Id { get; set; }

    /// <summary>The version the search was read at, which its saving is written under.</summary>
    public uint Version { get; set; }

    public string? Name { get; set; }

    public string? Description { get; set => field = EntryText.Typed(value); }

    public static SavedSearchEntry Of(SavedSearchForm search) => new()
    {
        Id = search.Id,
        Version = search.Version,
        Name = search.Content.Name,
        Description = search.Content.Description,
    };

    public static SavedSearchEntry New() => new();

    public SavedSearchEntry Copy() => (SavedSearchEntry)MemberwiseClone();

    /// <summary>The search to save: its name and description, the criteria of the screen and their variable conditions.</summary>
    public SavedSearchContent ToContent(EntityKind entity, SearchCondition criteria, IReadOnlyList<string> variables) =>
        new(Name ?? "", Description, entity, criteria, variables);
}
