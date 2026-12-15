using System.Globalization;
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
    public string Of(EntityKind entity, SearchFieldDescription field) => field switch
    {
        { Type: SearchDataType.Record } => texts["Record", Entity(entity)],
        _ => Field(entity, field.Key) is { ResourceNotFound: false } name ? name : field.Key,
    };

    /// <summary>A linked record itself, named after the link that leads to it (« Collection (la fiche elle-même) »).</summary>
    public string Itself(string link) => texts["Record", link];

    /// <summary>A link, named as the linked records (« Série », « Éditions », « Genres propres à l'album »), its key if it has none.</summary>
    public string Of(EntityKind entity, SearchLinkDescription link) => texts[LinkKey(entity, link)] is { ResourceNotFound: false } name ? name : link.Key;

    /// <summary>
    /// What a condition on a link to a single record tests, agreed with the name of the link; for records designated, « est » and
    /// « n'est pas » for a single one.
    /// </summary>
    public string Of(EntityKind entity, SearchLinkDescription link, LinkTest test, int records) => test switch
    {
        LinkTest.IsOneOf =>Designating(SearchComparison.IsOneOf, IsFeminine(LinkKey(entity, link)), records),
        LinkTest.IsNoneOf => Designating(SearchComparison.IsNoneOf, IsFeminine(LinkKey(entity, link)), records),
        LinkTest.IsSet => Agreed($"Comparison.{SearchComparison.IsSet}", IsFeminine(LinkKey(entity, link))),
        _ => Agreed($"Comparison.{SearchComparison.IsNotSet}", IsFeminine(LinkKey(entity, link))),
    };

    /// <summary>
    /// A comparison of the record itself, « est l'une de » or « n'est aucune de », agreed with its entity, « est » and « n'est
    /// pas » for a single record.
    /// </summary>
    public string Of(EntityKind entity, SearchComparison comparison, int records) =>
        Designating(comparison, IsFeminine($"Entity.{entity}"), records);

    /// <summary>
    /// A comparison as it reads after the name of its data, agreed with it: in the terms of its type when they differ (a date is
    /// before or after, a number less or greater), feminine for a data whose name is; <paramref name="exact"/>, a text compared with
    /// its case and accents respected, which « exactement » says in the comparison itself (« contient exactement »).
    /// </summary>
    public string Of(EntityKind entity, SearchFieldDescription field, SearchComparison comparison, bool exact = false)
    {
        var feminine = IsFeminine(FieldKey(entity, field.Key));
        string[] keys =
        [
            .. exact && feminine ? [$"Comparison.Exact.{comparison}.Feminine"] : Array.Empty<string>(),
            .. exact ? [$"Comparison.Exact.{comparison}"] : Array.Empty<string>(),
            .. feminine ? [$"Comparison.{field.Type}.{comparison}.Feminine"] : Array.Empty<string>(),
            $"Comparison.{field.Type}.{comparison}",
            .. feminine ? [$"Comparison.{comparison}.Feminine"] : Array.Empty<string>(),
            $"Comparison.{comparison}",
        ];
        return keys.Select(key => texts[key]).First(text => !text.ResourceNotFound);
    }

    /// <summary>Whether the name of a data is feminine, which the words that agree with it follow (« la date »).</summary>
    public bool IsFeminine(EntityKind entity, SearchFieldDescription field) => IsFeminine(FieldKey(entity, field.Key));

    /// <summary>Whether the name of a link is feminine (« la série », « une édition »).</summary>
    public bool IsFeminine(EntityKind entity, SearchLinkDescription link) => IsFeminine(LinkKey(entity, link));

    /// <summary>
    /// The names of the links of a path from a record of <paramref name="entity"/>, each named from the record it leaves
    /// (« Série », « Collection », « Éditeur »).
    /// </summary>
    public IEnumerable<string> Path(EntityKind entity, IEnumerable<SearchLinkDescription> links)
    {
        foreach (var link in links)
        {
            yield return Of(entity, link);
            entity = link.Target;
        }
    }

    /// <summary>
    /// One of the records of a link to several, in the singular, without article (« édition », « genre propre à l'album »); the
    /// name of its entity where the link has none of its own.
    /// </summary>
    public string One(EntityKind entity, SearchLinkDescription link) =>
        texts[$"One.{entity}.{link.Key}"] is { ResourceNotFound: false } singular ? singular.Value : Lowered(Entity(link.Target));

    /// <summary>The records of a link to several, in the plural, without article (« éditions », « genres propres à l'album »).</summary>
    public string Several(EntityKind entity, SearchLinkDescription link) => Lowered(Of(entity, link));

    // « titre » from « Titre », « ISBN » kept as it is.
    private static string Lowered(string name) =>
        name.Length > 1 && char.IsUpper(name[1]) ? name : CultureInfo.CurrentCulture.TextInfo.ToLower(name[0]) + name[1..];

    /// <summary>The names of the menu, those of the screen.</summary>
    public MenuNames Names => new((entity, data) => Of(entity, data), (entity, link) => Of(entity, link));

    /// <summary>An entity, in the singular, as a step of the path of a linked record names it (« Album »).</summary>
    public string Entity(EntityKind entity) => texts[$"Entity.{entity}"];

    /// <summary>How a number of linked records is compared, after « Nombre » (« supérieur ou égal à »).</summary>
    public string Count(SearchComparison comparison) => texts[$"Count.{comparison}"];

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

    // « est l'un de », « n'est aucun de », « est » and « n'est pas » for a single record.
    private string Designating(SearchComparison comparison, bool feminine, int records) =>
        Agreed($"Comparison.{CriteriaRecords.Written(comparison, records)}", feminine);
}
