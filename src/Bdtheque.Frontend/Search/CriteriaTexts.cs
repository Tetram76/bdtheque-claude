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

    /// <summary>Whether a link has a name: what the tests check of every link of the schema.</summary>
    public bool HasName(EntityKind entity, SearchLinkDescription link) => !texts[LinkKey(entity, link)].ResourceNotFound;

    /// <summary>
    /// The name of a data of an entity (e.g. « Date de première publication »), its key if it has none; the record itself, named
    /// after its entity (« Album (la fiche elle-même) »).
    /// </summary>
    public string Of(EntityKind entity, SearchFieldDescription field) =>
        field.Type == SearchDataType.Record ? texts["Record", Entity(entity)]
        : Field(entity, field.Key) is { ResourceNotFound: false } name ? name : field.Key;

    /// <summary>An entity, in the singular, as a step of the path of a linked record names it (« Album »).</summary>
    public string Entity(EntityKind entity) => texts[$"Entity.{entity}"];

    /// <summary>A link, named as the linked records (« Série », « Éditions », « Genres propres à l'album »), its key if it has none.</summary>
    public string Of(EntityKind entity, SearchLinkDescription link) => texts[LinkKey(entity, link)] is { ResourceNotFound: false } name ? name : link.Key;

    /// <summary>How many records of a link must satisfy its condition, agreed with their name (« au moins une » édition).</summary>
    public string Of(EntityKind entity, SearchLinkDescription link, SearchQuantifierKind quantifier) =>
        Agreed($"Quantifier.{quantifier}", IsFeminine(LinkKey(entity, link)));

    /// <summary>How a number of linked records is compared, after « un nombre » (« supérieur ou égal à »).</summary>
    public string Count(SearchComparison comparison) => texts[$"Count.{comparison}"];

    /// <summary>
    /// What a condition on a link tests, agreed with the name of the link, and with its quantifier: in the plural after « tous »
    /// and « un nombre » (« remplissent toutes les conditions »); for records designated, « est » and « n'est pas » for a
    /// single one.
    /// </summary>
    public string Of(EntityKind entity, SearchLinkDescription link, SearchQuantifierKind? quantifier, LinkTest test, int records)
    {
        var plural = quantifier is SearchQuantifierKind.All or SearchQuantifierKind.Count;
        return test switch
        {
            LinkTest.All or LinkTest.Any or LinkTest.None => texts[plural ? $"Test.{test}.Plural" : $"Test.{test}"],
            LinkTest.IsOneOf => Designating(SearchComparison.IsOneOf, IsFeminine(LinkKey(entity, link)), plural, records),
            LinkTest.IsNoneOf => Designating(SearchComparison.IsNoneOf, IsFeminine(LinkKey(entity, link)), plural, records),
            LinkTest.IsSet => Agreed($"Comparison.{SearchComparison.IsSet}", IsFeminine(LinkKey(entity, link))),
            _ => Agreed($"Comparison.{SearchComparison.IsNotSet}", IsFeminine(LinkKey(entity, link))),
        };
    }

    /// <summary>
    /// A comparison of the record itself, « est l'une de » or « n'est aucune de », agreed with its entity, « est » and « n'est
    /// pas » for a single record.
    /// </summary>
    public string Of(EntityKind entity, SearchComparison comparison, int records) =>
        Designating(comparison, IsFeminine($"Entity.{entity}"), plural: false, records);

    /// <summary>
    /// A comparison as it reads after the name of its data, agreed with it: in the terms of its type when they differ (a date is
    /// before or after, a number less or greater), feminine for a data whose name is.
    /// </summary>
    public string Of(EntityKind entity, SearchFieldDescription field, SearchComparison comparison)
    {
        var feminine = IsFeminine(FieldKey(entity, field.Key));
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

    private static string LinkKey(EntityKind entity, SearchLinkDescription link) => $"Link.{entity}.{link.Key}";

    // A name is feminine when it is marked so (« Feminine.{its key} »).
    private bool IsFeminine(string key) => !texts[$"Feminine.{key}"].ResourceNotFound;

    // The text of a key, feminine where the name it follows is and the text has a feminine.
    private string Agreed(string key, bool feminine) =>
        feminine && texts[$"{key}.Feminine"] is { ResourceNotFound: false } text ? text : texts[key];

    // « est l'un de », « n'est aucun de », « est » and « n'est pas » for a single record; in the plural, « sont parmi »…
    private string Designating(SearchComparison comparison, bool feminine, bool plural, int records)
    {
        var written = records == 1
            ? comparison == SearchComparison.IsOneOf ? SearchComparison.Is : SearchComparison.IsNot
            : comparison;
        return plural ? texts[$"Comparison.Plural.{written}"] : Agreed($"Comparison.{written}", feminine);
    }
}
