using System.Globalization;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// How a group of the advanced search combines its conditions, in the terms of the business rather than those of a query language
/// (fonctionnel/recherche-avancee/recherche-avancee.md): all of them (AND), at least one (OR), or none (NOT of their OR, which keeps
/// whatever none of them establishes, fonctionnel/recherche-avancee/combinaison-des-criteres.md).
/// </summary>
public enum GroupMode
{
    All,
    Any,
    None,
}

/// <summary>
/// A condition of the criteria being built on the screen of the advanced search: a group, a criterion on a data, or a condition on a
/// linked record.
/// </summary>
public abstract class CriteriaNode
{
    private static int _lastKey;

    /// <summary>Tells the node apart on the screen, whatever is added or removed around it.</summary>
    public int Key { get; } = Interlocked.Increment(ref _lastKey);

    /// <summary>The condition of the search the node sets.</summary>
    public abstract SearchCondition ToCondition();
}

/// <summary>A group of conditions, combined by <see cref="Mode"/>; nested at any level (fonctionnel/recherche-avancee/combinaison-des-criteres.md).</summary>
public sealed class CriteriaGroup : CriteriaNode
{
    public GroupMode Mode { get; set; }

    public List<CriteriaNode> Children { get; } = [];

    public override SearchCondition ToCondition()
    {
        var conditions = Children.Select(c => c.ToCondition()).ToList();
        return Mode switch
        {
            GroupMode.All => new SearchGroup(SearchOperator.And, conditions),
            GroupMode.Any => new SearchGroup(SearchOperator.Or, conditions),
            _ => new SearchNot(new SearchGroup(SearchOperator.Or, conditions)),
        };
    }

    /// <summary>
    /// The criteria of <paramref name="condition"/> on <paramref name="entity"/>, as the screen builds them: a group at the root, every
    /// combination a group of its mode. What the screen does not build — a criterion on a data the schema does not describe, or with
    /// a comparison it does not allow, a link it does not describe or without the quantifier of its cardinality, a comparison
    /// between two data — is left out, so that the criteria presented are those searched.
    /// </summary>
    public static CriteriaGroup From(SearchCondition? condition, SearchSchema schema, EntityKind entity) =>
        From(condition, new Context(schema, Describe(schema, entity), Designates: true));

    private static CriteriaGroup From(SearchCondition? condition, Context context) =>
        condition switch
        {
            null => new CriteriaGroup(),
            SearchGroup or SearchNot { Condition: not SearchLink } => (CriteriaGroup)NodeOf(condition, context)!,
            _ => With(GroupMode.All, NodeOf(condition, context)),
        };

    // The block of a linked record: its conditions on the data of that record, which its link designates already.
    internal static CriteriaGroup Block(SearchCondition? condition, SearchSchema schema, SearchEntityDescription target) =>
        From(condition, new Context(schema, target, Designates: false));

    private static CriteriaNode? NodeOf(SearchCondition condition, Context context) =>
        condition switch
        {
            SearchGroup group => With(group.Operator == SearchOperator.And ? GroupMode.All : GroupMode.Any, [.. group.Conditions.Select(c => NodeOf(c, context))]),
            // The NOT of an OR is « none »; that of a link, « n'est pas renseigné »; of anything else, « none » of that single condition.
            SearchNot { Condition: SearchGroup { Operator: SearchOperator.Or } group } => With(GroupMode.None, [.. group.Conditions.Select(c => NodeOf(c, context))]),
            SearchNot { Condition: SearchLink link } => (CriteriaNode?)CriteriaLink.NotSet(link, context.Schema, context.Entity) ?? With(GroupMode.None, NodeOf(link, context)),
            SearchNot not => With(GroupMode.None, NodeOf(not.Condition, context)),
            SearchCriterion criterion => CriteriaRule.From(criterion, context.Entity, context.Designates),
            SearchLink link => CriteriaLink.From(link, context.Schema, context.Entity),
            _ => null,
        };

    internal static SearchEntityDescription Describe(SearchSchema schema, EntityKind entity) => schema.Entities.Single(e => e.Entity == entity);

    private static CriteriaGroup With(GroupMode mode, params CriteriaNode?[] children)
    {
        var group = new CriteriaGroup { Mode = mode };
        group.Children.AddRange(children.OfType<CriteriaNode>());
        return group;
    }

    // What the conditions of a group are on: the schema, the entity, and whether the record itself is designated there, at the
    // level of the entity searched.
    private sealed record Context(SearchSchema Schema, SearchEntityDescription Entity, bool Designates);
}

/// <summary>A criterion on a data of the entity: its comparison, and its values, written as the contract writes them (<see cref="SearchCriterion"/>).</summary>
public sealed class CriteriaRule : CriteriaNode
{
    private CriteriaRule(SearchFieldDescription field) => Field = field;

    public SearchFieldDescription Field { get; private set; }

    public SearchComparison Comparison { get; private set; }

    /// <summary>
    /// Those of the data; for the record itself, « est l'un de » and « n'est aucun de », written « est » and « n'est pas » for a
    /// single record (<see cref="CriteriaRecords"/>).
    /// </summary>
    public IReadOnlyList<SearchComparison> Comparisons => Field.Type == SearchDataType.Record ? CriteriaRecords.Comparisons : Field.Comparisons;

    /// <summary>As many as the comparison takes, each written as the contract writes the values of the type of the data.</summary>
    public List<string> Values { get; } = [];

    /// <summary>For a text: compared respecting case and accents (fonctionnel/recherche-avancee/comparaisons.md).</summary>
    public bool MatchCaseAndAccents { get; set; }

    /// <summary>For a date: the precision it is compared at, that of its values.</summary>
    public SearchDatePrecision Precision { get; private set; } = SearchDatePrecision.Year;

    /// <summary>A new criterion on <paramref name="field"/>, with its first comparison and no value yet.</summary>
    public static CriteriaRule On(SearchFieldDescription field)
    {
        var rule = new CriteriaRule(field);
        rule.ChangeComparison(rule.Comparisons[0]);
        return rule;
    }

    /// <summary>Another data, with its first comparison: the values of one type mean nothing to another.</summary>
    public void ChangeField(SearchFieldDescription field)
    {
        Field = field;
        Values.Clear();
        MatchCaseAndAccents = false;
        Precision = SearchDatePrecision.Year;
        ChangeComparison(Comparisons[0]);
    }

    /// <summary>
    /// Another comparison, the values kept as far as it takes them, completed by empty ones; for several members, only those
    /// chosen.
    /// </summary>
    public void ChangeComparison(SearchComparison comparison)
    {
        Comparison = comparison;
        var (minimum, maximum) = ValueCount(comparison);
        if (maximum == int.MaxValue)
            Values.RemoveAll(value => value.Length == 0);
        if (Values.Count > maximum)
            Values.RemoveRange(maximum, Values.Count - maximum);
        while (Values.Count < minimum)
            Values.Add("");
    }

    /// <summary>Another precision of a date, each value cut, or completed by the first month or day, to it.</summary>
    public void ChangePrecision(SearchDatePrecision precision)
    {
        Precision = precision;
        for (var index = 0; index < Values.Count; index++)
            Values[index] = DateValue.ToPrecision(Values[index], precision);
    }

    /// <summary>How many values <paramref name="comparison"/> takes: none, one, two, or one and more.</summary>
    public static (int Minimum, int Maximum) ValueCount(SearchComparison comparison) => comparison switch
    {
        SearchComparison.IsSet or SearchComparison.IsNotSet => (0, 0),
        SearchComparison.Between or SearchComparison.NotBetween => (2, 2),
        SearchComparison.IsOneOf or SearchComparison.IsNoneOf => (0, int.MaxValue),
        _ => (1, 1),
    };

    /// <summary>
    /// The criterion, each value written as the contract writes it: a value that is not one of its type (a number with decimals,
    /// a date not whole) is sent empty, which the search reports as a value missing, a business error the user corrects.
    /// </summary>
    public override SearchCondition ToCondition()
    {
        if (Field.Type == SearchDataType.Record)
            return CriteriaRecords.Criterion(Comparison, Values);

        IReadOnlyList<string>? values = Values.Count == 0 ? null : [.. Values.Select(Written)];
        return new SearchCriterion(Field.Key, Comparison, values, Field.Type == SearchDataType.Text && MatchCaseAndAccents);
    }

    private string Written(string value) => Field.Type switch
    {
        SearchDataType.Number => WholeNumber.Written(value),
        SearchDataType.Date => DateValue.Written(value, Precision),
        _ => value,
    };

    /// <summary>
    /// The criterion as the screen builds it; <c>null</c> for one it does not (<see cref="CriteriaGroup.From(SearchCondition?, SearchSchema, EntityKind)"/>),
    /// the record itself included where it is not <paramref name="designates"/>d.
    /// </summary>
    internal static CriteriaRule? From(SearchCriterion criterion, SearchEntityDescription entity, bool designates)
    {
        if (CriteriaFields.Of(entity, designates).FirstOrDefault(f => f.Key == criterion.Field) is not { } field)
            return null;
        if (field.Type == SearchDataType.Record)
            return CriteriaRecords.From(criterion) is { } designated ? Designating(field, designated) : null;
        if (!field.Comparisons.Contains(criterion.Comparison))
            return null;

        var rule = new CriteriaRule(field) { Comparison = criterion.Comparison, MatchCaseAndAccents = criterion.MatchCaseAndAccents };
        rule.Values.AddRange(criterion.Values ?? []);
        if (field.Type == SearchDataType.Date && rule.Values.FirstOrDefault() is { } first)
            rule.Precision = DateValue.PrecisionOf(first);
        rule.ChangeComparison(criterion.Comparison);
        return rule;
    }

    private static CriteriaRule Designating(SearchFieldDescription field, (SearchComparison Comparison, List<string> Records) designated)
    {
        var rule = new CriteriaRule(field) { Comparison = designated.Comparison };
        rule.Values.AddRange(designated.Records);
        return rule;
    }
}

/// <summary>
/// What a condition on a linked record tests (visuel/recherche-avancee/recherche-avancee.md): that it is one of some records, or
/// none of them; that it is set or not, for a link to a single record that may not be; or that it fulfils all, at least one or none
/// of conditions on its data, gathered in a block.
/// </summary>
public enum LinkTest
{
    IsOneOf,
    IsNoneOf,
    IsSet,
    IsNotSet,
    All,
    Any,
    None,
}

/// <summary>
/// A condition on a record linked to the entity of its group (fonctionnel/recherche-avancee/liens-entre-entites.md): the link, for
/// a link to several records the quantifier of those that must satisfy it, then what it tests of them; its block holds conditions
/// on their data, among which conditions on their own linked records, each step of the path chosen in its block.
/// </summary>
public sealed class CriteriaLink : CriteriaNode
{
    private CriteriaLink(SearchLinkDescription link, SearchEntityDescription target, SearchSchema schema)
    {
        Link = link;
        Target = target;
        Schema = schema;
        Quantifier = link.IsMultiple ? SearchQuantifierKind.Any : null;
    }

    public SearchLinkDescription Link { get; }

    /// <summary>The entity of the linked records, whose data the conditions of the block compare.</summary>
    public SearchEntityDescription Target { get; }

    /// <summary>The schema, for the links of the linked records, which a condition of the block follows in turn.</summary>
    public SearchSchema Schema { get; }

    /// <summary>For a link to several records: « au moins un », « aucun », « tous » or « un nombre » of them; none for a single record.</summary>
    public SearchQuantifierKind? Quantifier { get; private set; }

    /// <summary>For « un nombre »: how it is compared, as any number.</summary>
    public SearchComparison CountComparison { get; private set; } = SearchComparison.GreaterThanOrEqualTo;

    /// <summary>For « un nombre »: the number, or the two bounds, it is compared to.</summary>
    public List<string> CountValues { get; } = [""];

    public LinkTest Test { get; private set; }

    /// <summary>For « est l'un de » and « n'est aucun de »: the identifiers of the records designated.</summary>
    public List<Guid> Records { get; } = [];

    /// <summary>The conditions on the data of the linked record, combined by the mode of the test.</summary>
    public CriteriaGroup Block { get; private set; } = new();

    public bool IsBlock => Test is LinkTest.All or LinkTest.Any or LinkTest.None;

    /// <summary>How a number of linked records is compared, as any number.</summary>
    public static readonly IReadOnlyList<SearchComparison> CountComparisons =
    [
        SearchComparison.EqualTo, SearchComparison.NotEqualTo, SearchComparison.LessThan, SearchComparison.LessThanOrEqualTo,
        SearchComparison.GreaterThan, SearchComparison.GreaterThanOrEqualTo, SearchComparison.Between, SearchComparison.NotBetween,
    ];

    /// <summary>
    /// What a condition on <paramref name="link"/> may test: its records designated, for a record chosen by its name; whether it is
    /// set, for a link to a single record that may not be; and conditions on its data.
    /// </summary>
    public static IReadOnlyList<LinkTest> Tests(SearchLinkDescription link) =>
    [
        .. CriteriaRecords.AreDesignated(link.Target) ? [LinkTest.IsOneOf, LinkTest.IsNoneOf] : Array.Empty<LinkTest>(),
        .. !link.IsMultiple && link.IsOptional ? [LinkTest.IsSet, LinkTest.IsNotSet] : Array.Empty<LinkTest>(),
        LinkTest.All,
        LinkTest.Any,
        LinkTest.None,
    ];

    /// <summary>A new condition on <paramref name="link"/>: « au moins un » of its records, and its first test.</summary>
    public static CriteriaLink On(SearchLinkDescription link, SearchSchema schema)
    {
        var node = new CriteriaLink(link, CriteriaGroup.Describe(schema, link.Target), schema);
        node.ChangeTest(Tests(link)[0]);
        return node;
    }

    public void ChangeQuantifier(SearchQuantifierKind quantifier) => Quantifier = Link.IsMultiple ? quantifier : null;

    /// <summary>
    /// The least number the field at <paramref name="position"/> admits: a smaller one would say « au moins un » or « aucun », which
    /// those quantifiers say (fonctionnel/recherche-avancee/liens-entre-entites.md), e.g. « supérieur ou égal à 1 », « égal à 0 ». Of
    /// « compris entre » and « non compris entre », only the second bound: 0 and 0 say « aucun » and « au moins un ».
    /// </summary>
    public int CountMinimum(int position) => (CountComparison, position) switch
    {
        (SearchComparison.GreaterThanOrEqualTo or SearchComparison.LessThan, _) => 2,
        (SearchComparison.Between or SearchComparison.NotBetween, 0) => 0,
        _ => 1,
    };

    /// <summary>Whether the number at <paramref name="position"/> is below <see cref="CountMinimum"/>, which the field shows in error.</summary>
    public bool IsCountTooSmall(int position) =>
        WholeNumber.Written(CountValues[position]) is { Length: > 0 } written
        && int.Parse(written, CultureInfo.InvariantCulture) < CountMinimum(position);

    /// <summary>Another comparison of the number, its values kept as far as it takes them.</summary>
    public void ChangeCountComparison(SearchComparison comparison)
    {
        CountComparison = comparison;
        var count = CriteriaRule.ValueCount(comparison).Minimum;
        if (CountValues.Count > count)
            CountValues.RemoveRange(count, CountValues.Count - count);
        while (CountValues.Count < count)
            CountValues.Add("");
    }

    /// <summary>Another test; a block begins with a condition to fill, on the first data of the linked record.</summary>
    public void ChangeTest(LinkTest test)
    {
        Test = test;
        if (!IsBlock)
            return;

        Block.Mode = test switch
        {
            LinkTest.All => GroupMode.All,
            LinkTest.Any => GroupMode.Any,
            _ => GroupMode.None,
        };
        if (Block.Children.Count == 0)
            Block.Children.Add(CriteriaRule.On(CriteriaFields.Of(Target, designates: false).First()));
    }

    /// <summary>
    /// The link followed, a block without condition being satisfied by whatever linked record (« Éditions aucune remplit toutes les
    /// conditions », an album without edition).
    /// </summary>
    public override SearchCondition ToCondition()
    {
        SearchQuantifier? quantifier = Quantifier switch
        {
            null => null,
            SearchQuantifierKind.Count => new SearchQuantifier(SearchQuantifierKind.Count, CountComparison, [.. CountValues.Select(WholeNumber.Written)]),
            { } kind => new SearchQuantifier(kind),
        };
        return Test switch
        {
            LinkTest.IsSet => new SearchLink(Link.Key),
            LinkTest.IsNotSet => new SearchNot(new SearchLink(Link.Key)),
            LinkTest.IsOneOf or LinkTest.IsNoneOf => new SearchLink(
                Link.Key,
                CriteriaRecords.Criterion(Test == LinkTest.IsOneOf ? SearchComparison.IsOneOf : SearchComparison.IsNoneOf, [.. Records.Select(r => r.ToString())]),
                quantifier),
            _ => new SearchLink(Link.Key, Block.Children.Count == 0 ? null : Block.ToCondition(), quantifier),
        };
    }

    /// <summary>
    /// The condition on <paramref name="condition"/>'s link as the screen builds it; <c>null</c> for a link <paramref name="entity"/>
    /// does not have, or without the quantifier of its cardinality.
    /// </summary>
    internal static CriteriaLink? From(SearchLink condition, SearchSchema schema, SearchEntityDescription entity)
    {
        if (entity.Links.FirstOrDefault(l => l.Key == condition.Link) is not { } link || link.IsMultiple != condition.Quantifier is not null)
            return null;

        var node = new CriteriaLink(link, CriteriaGroup.Describe(schema, link.Target), schema);
        return node.Quantifies(condition.Quantifier) && node.Tests(condition.Condition) ? node : null;
    }

    // How many linked records the condition counts, as the screen builds it; false for a number compared in a way it does not.
    private bool Quantifies(SearchQuantifier? quantifier)
    {
        if (quantifier is null)
            return true;

        Quantifier = quantifier.Kind;
        if (quantifier.Kind != SearchQuantifierKind.Count)
            return true;
        if (quantifier.Comparison is not { } comparison || !CountComparisons.Contains(comparison))
            return false;

        CountValues.Clear();
        CountValues.AddRange(quantifier.Values ?? []);
        ChangeCountComparison(comparison);
        return true;
    }

    // What the condition tests of the linked records, as the screen builds it; false for a block whose conditions it all leaves out.
    private bool Tests(SearchCondition? condition)
    {
        var tests = Tests(Link);
        switch (condition)
        {
            // Whatever linked record: « est renseigné » for a single record that may not be; a block without condition otherwise.
            case null when tests.Contains(LinkTest.IsSet):
                Test = LinkTest.IsSet;
                return true;
            case null:
                Test = LinkTest.All;
                return true;
            case SearchCriterion criterion when tests.Contains(LinkTest.IsOneOf) && CriteriaRecords.From(criterion) is { } designated:
                Test = designated.Comparison == SearchComparison.IsOneOf ? LinkTest.IsOneOf : LinkTest.IsNoneOf;
                Records.AddRange(designated.Records.Select(Guid.Parse));
                return true;
            default:
                Block = CriteriaGroup.Block(condition, Schema, Target);
                Test = Block.Mode switch
                {
                    GroupMode.All => LinkTest.All,
                    GroupMode.Any => LinkTest.Any,
                    _ => LinkTest.None,
                };
                // Conditions all left out: the link left out with them, rather than satisfied by whatever linked record.
                return Block.Children.Count > 0;
        }
    }

    /// <summary>« n'est pas renseigné », the NOT of <paramref name="condition"/>; <c>null</c> for a link the screen does not test so.</summary>
    internal static CriteriaLink? NotSet(SearchLink condition, SearchSchema schema, SearchEntityDescription entity) =>
        condition is { Condition: null, Quantifier: null } && From(condition, schema, entity) is { Test: LinkTest.IsSet } node
            ? node.With(LinkTest.IsNotSet)
            : null;

    private CriteriaLink With(LinkTest test)
    {
        Test = test;
        return this;
    }
}

/// <summary>
/// Records designated by their identifiers, « la fiche elle-même » of the entity searched or the records of a link: only those chosen by
/// their name (visuel/recherche-avancee/recherche-avancee.md), never an edition, a visual, a contribution or a purchase intent.
/// </summary>
public static class CriteriaRecords
{
    /// <summary>« est l'un de » and « n'est aucun de », which read « est » and « n'est pas » for a single record.</summary>
    public static readonly IReadOnlyList<SearchComparison> Comparisons = [SearchComparison.IsOneOf, SearchComparison.IsNoneOf];

    private static readonly HashSet<EntityKind> Designated =
    [
        EntityKind.Album, EntityKind.Series, EntityKind.Author, EntityKind.Publisher, EntityKind.PublisherCollection, EntityKind.Genre,
        EntityKind.Universe,
    ];

    public static bool AreDesignated(EntityKind entity) => Designated.Contains(entity);

    /// <summary>The criterion on the record itself, written « est » or « n'est pas » for a single record.</summary>
    public static SearchCriterion Criterion(SearchComparison comparison, IReadOnlyList<string> records) =>
        new(CriteriaFields.Record, Written(comparison, records.Count), records.Count == 0 ? null : records);

    /// <summary>
    /// « est l'un de » or « n'est aucun de » as written for a number of records, by the criterion as by the screen: « est » or
    /// « n'est pas » for a single one.
    /// </summary>
    public static SearchComparison Written(SearchComparison comparison, int records) => (comparison, records) switch
    {
        (SearchComparison.IsOneOf, 1) => SearchComparison.Is,
        (_, 1) => SearchComparison.IsNot,
        (SearchComparison.IsOneOf, _) => SearchComparison.IsOneOf,
        _ => SearchComparison.IsNoneOf,
    };

    /// <summary>
    /// The records a criterion on the record itself designates, with « est l'un de » or « n'est aucun de »; <c>null</c> for any
    /// other criterion, or a value that is no identifier.
    /// </summary>
    public static (SearchComparison Comparison, List<string> Records)? From(SearchCriterion criterion)
    {
        SearchComparison? comparison = criterion.Comparison switch
        {
            SearchComparison.Is or SearchComparison.IsOneOf => SearchComparison.IsOneOf,
            SearchComparison.IsNot or SearchComparison.IsNoneOf => SearchComparison.IsNoneOf,
            _ => null,
        };
        var records = criterion.Values ?? [];
        return criterion.Field == CriteriaFields.Record && comparison is { } c && records.All(r => Guid.TryParse(r, out _))
            ? (c, [.. records])
            : null;
    }
}

/// <summary>
/// The records criteria being built designate, which the screen presents by their labels, the criteria carrying only their
/// identifiers.
/// </summary>
public static class CriteriaDesignations
{
    /// <summary>
    /// The conditions of <paramref name="node"/> that designate records, each at the place of the links leading to it: what the
    /// labels of those records are asked with, whatever else the criteria hold, a value still missing included; <c>null</c> when
    /// none does.
    /// </summary>
    public static SearchCondition? Of(CriteriaNode node) => node switch
    {
        CriteriaGroup group => group.Children.Select(Of).OfType<SearchCondition>().ToList() is { Count: > 0 } conditions
            ? new SearchGroup(SearchOperator.And, conditions)
            : null,
        CriteriaRule { Field.Type: SearchDataType.Record, Values.Count: > 0 } rule => rule.ToCondition(),
        CriteriaLink link => Within(link) is { } condition ? Following(link, condition) : null,
        _ => null,
    };

    // The link to what designates records, « au moins un » of them for a link to several: each labelled.
    private static SearchLink Following(CriteriaLink link, SearchCondition condition) =>
        new(link.Link.Key, condition, link.Link.IsMultiple ? new SearchQuantifier(SearchQuantifierKind.Any) : null);

    /// <summary>Removes from <paramref name="node"/> the records designated that are not <paramref name="known"/>: those that no longer exist.</summary>
    public static void Keep(CriteriaNode node, Func<Guid, bool> known)
    {
        switch (node)
        {
            case CriteriaGroup group:
                group.Children.ForEach(child => Keep(child, known));
                break;
            case CriteriaRule { Field.Type: SearchDataType.Record } rule:
                rule.Values.RemoveAll(value => !Guid.TryParse(value, out var id) || !known(id));
                break;
            case CriteriaLink link:
                link.Records.RemoveAll(id => !known(id));
                Keep(link.Block, known);
                break;
        }
    }

    // What the records of a link designated, or the conditions of its block, designate.
    private static SearchCondition? Within(CriteriaLink link) => link.Test switch
    {
        LinkTest.IsOneOf or LinkTest.IsNoneOf when link.Records.Count > 0 =>
            CriteriaRecords.Criterion(SearchComparison.IsOneOf, [.. link.Records.Select(r => r.ToString())]),
        _ when link.IsBlock => Of(link.Block),
        _ => null,
    };
}

/// <summary>The data of an entity a criterion of the screen compares.</summary>
public static class CriteriaFields
{
    /// <summary>The key of the record itself.</summary>
    public const string Record = "record";

    // The data every entity has, after its own.
    private static readonly HashSet<string> Common = ["createdAt", "modifiedAt"];

    /// <summary>
    /// Those of the schema, those every entity has last; first, the record itself, where it is <paramref name="designates"/>d: for
    /// the entity searched only, a linked record being designated by its link (visuel/recherche-avancee/recherche-avancee.md), and
    /// for a record chosen by its name.
    /// </summary>
    public static IEnumerable<SearchFieldDescription> Of(SearchEntityDescription entity, bool designates) =>
        entity.Fields
            .Where(f => f.Type != SearchDataType.Record || (designates && CriteriaRecords.AreDesignated(entity.Entity)))
            .OrderBy(Rank);

    // The record itself first, the data every entity has last.
    private static int Rank(SearchFieldDescription field) => field switch
    {
        { Type: SearchDataType.Record } => 0,
        _ when Common.Contains(field.Key) => 2,
        _ => 1,
    };
}

/// <summary>A whole number as the contract writes a value.</summary>
public static class WholeNumber
{
    /// <summary>The number, or empty for one that is not whole, which the search reports as a value missing.</summary>
    public static string Written(string value) =>
        int.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(CultureInfo.InvariantCulture)
            : "";
}

/// <summary>
/// A date as the contract writes a value: <c>yyyy</c>, <c>yyyy-MM</c> or <c>yyyy-MM-dd</c>, its precision being its number of
/// parts. On the screen, a part may still be missing or wrong while the user enters it (a month chosen before its year): the value
/// keeps its parts as entered, and is written only once whole (<see cref="Written"/>).
/// </summary>
public static class DateValue
{
    public static SearchDatePrecision PrecisionOf(string value) => value.Count(c => c == '-') switch
    {
        0 => SearchDatePrecision.Year,
        1 => SearchDatePrecision.Month,
        _ => SearchDatePrecision.Day,
    };

    /// <summary>The year, the month and the day of a value, each as entered, empty when missing.</summary>
    public static (string Year, string Month, string Day) Parts(string value)
    {
        var parts = value.Split('-');
        return (parts[0], parts.ElementAtOrDefault(1) ?? "", parts.ElementAtOrDefault(2) ?? "");
    }

    /// <summary>A value to the month, from its year and its month as entered.</summary>
    public static string Of(string year, string month) => $"{year}-{month}";

    /// <summary>
    /// <paramref name="value"/> cut, or completed by the first month or day, to <paramref name="precision"/>; a value to the day,
    /// which a single control enters, only once its year and month are known.
    /// </summary>
    public static string ToPrecision(string value, SearchDatePrecision precision)
    {
        var (year, month, day) = Parts(value);
        var known = Written(year, SearchDatePrecision.Year).Length > 0;
        static string OrFirst(string part) => part.Length == 0 ? "01" : part;
        return precision switch
        {
            SearchDatePrecision.Year => year,
            SearchDatePrecision.Month => Of(year, known ? OrFirst(month) : month),
            _ when known => Written($"{year}-{OrFirst(month)}-{OrFirst(day)}", SearchDatePrecision.Day),
            _ => "",
        };
    }

    /// <summary>
    /// The value as the contract writes it at <paramref name="precision"/>, a year of fewer than four digits completed; empty if
    /// it is not a whole date, which the search reports as a value missing.
    /// </summary>
    public static string Written(string value, SearchDatePrecision precision)
    {
        var (year, month, day) = Parts(value.Trim());
        if (!int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y) || y is < 1 or > 9999)
            return "";
        if (precision == SearchDatePrecision.Year)
            return y.ToString("0000", CultureInfo.InvariantCulture);
        if (!int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out var m) || m is < 1 or > 12)
            return "";
        if (precision == SearchDatePrecision.Month)
            return $"{y.ToString("0000", CultureInfo.InvariantCulture)}-{m.ToString("00", CultureInfo.InvariantCulture)}";
        return int.TryParse(day, NumberStyles.None, CultureInfo.InvariantCulture, out var d) && d >= 1 && d <= DateTime.DaysInMonth(y, m)
            ? new DateOnly(y, m, d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : "";
    }
}
