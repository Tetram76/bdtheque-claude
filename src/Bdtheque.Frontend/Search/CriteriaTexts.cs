using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Lists;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// The terms of the business in which the screen of the advanced search presents its criteria, never those of a query language
/// (fonctionnel/recherche-avancee/recherche-avancee.md): the name of each data as the model names it, each comparison agreed with
/// its data (« est comprise entre » a date, « est compris entre » a number), and each member of an enumeration as the
/// consultation names it (<c>CriteriaTexts.resx</c>).
/// </summary>
public sealed class CriteriaTexts(IStringLocalizer<CriteriaTexts> texts, ValueLabels values, IStringLocalizer<CollectionStateTag> states)
{
    // The data every entity has, named once.
    private static readonly HashSet<string> CommonFields = ["createdAt", "modifiedAt"];

    /// <summary>Whether a data has a name: what the tests check of every data of the schema.</summary>
    public bool HasName(EntityKind entity, string field) => !Field(entity, field).ResourceNotFound;

    /// <summary>The name of a data of an entity (e.g. « Date de première publication »), its key if it has none.</summary>
    public string Of(EntityKind entity, SearchFieldDescription field) => Field(entity, field.Key) is { ResourceNotFound: false } name ? name : field.Key;

    /// <summary>
    /// A comparison as it reads after the name of its data, agreed with it: in the terms of its type when they differ (a date is
    /// before or after, a number less or greater), feminine for a data whose name is.
    /// </summary>
    public string Of(EntityKind entity, SearchFieldDescription field, SearchComparison comparison)
    {
        var feminine = !texts[$"Feminine.{FieldKey(entity, field.Key)}"].ResourceNotFound;
        string[] keys =
        [
            .. feminine ? [$"Comparison.{field.Type}.{comparison}.Feminine"] : Array.Empty<string>(),
            $"Comparison.{field.Type}.{comparison}",
            .. feminine ? [$"Comparison.{comparison}.Feminine"] : Array.Empty<string>(),
            $"Comparison.{comparison}",
        ];
        return keys.Select(key => texts[key]).First(text => !text.ResourceNotFound);
    }

    /// <summary>A member of an enumeration, or a boolean, as the consultation names it; its name if it has no label.</summary>
    public string Member(SearchFieldDescription field, string member) => field switch
    {
        { Type: SearchDataType.Boolean } => values.Of(string.Equals(member, bool.TrueString, StringComparison.OrdinalIgnoreCase)),
        // The states of possession, named as their tags (Lists/CollectionStateTag).
        { Enumeration: nameof(Contracts.Admin.AlbumCollectionState) or nameof(EditionCollectionState) } => states[member],
        _ => values.Of(field.Enumeration!, member),
    };

    /// <summary>The values a data compared by identity takes: the members of its enumeration, or a boolean.</summary>
    public static IReadOnlyList<string> Members(SearchFieldDescription field) =>
        field.Type == SearchDataType.Boolean ? ["true", "false"] : field.Members ?? [];

    // An entity names a data of its own under its name, a data every entity has under it alone.
    private static string FieldKey(EntityKind entity, string field) => CommonFields.Contains(field) ? field : $"{entity}.{field}";

    private LocalizedString Field(EntityKind entity, string field) => texts[$"Field.{FieldKey(entity, field)}"];
}
