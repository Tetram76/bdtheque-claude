using System.Globalization;
using System.Text.Json;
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

/// <summary>
/// A condition that is no group: on a data, or on the records of a link, of the record its group is on, or of a record reached
/// from it through links each to a single record, its path (« Série › Statut est Terminée », visuel/recherche-avancee/recherche-avancee.md).
/// The linked record being unique, two conditions on it are two lines, each written as the links of its path around its own
/// condition.
/// </summary>
public abstract class CriteriaCondition : CriteriaNode
{
    /// <summary>The links followed to the record the condition is on, each to a single record; none for the record of its group.</summary>
    public List<SearchLinkDescription> Path { get; } = [];

    /// <summary>The condition on the record at the end of <see cref="Path"/>.</summary>
    public abstract SearchCondition Own();

    /// <summary>Its own condition within the links of its path, the first outermost.</summary>
    public sealed override SearchCondition ToCondition() =>
        Enumerable.Reverse(Path).Aggregate(Own(), (inner, link) => new SearchLink(link.Key, inner));

    /// <summary>An equal condition apart from it, which the panel of a condition changes until it is validated.</summary>
    public abstract CriteriaCondition Copy();

    // The path of another condition, as the copy keeps it.
    private protected T WithPathOf<T>(T copy) where T : CriteriaCondition
    {
        copy.Path.AddRange(Path);
        return copy;
    }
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
    /// combination a group of its mode, but the numbers of a link joined by OR, a single condition on it. What the screen does not
    /// build — a criterion on a data the schema does not describe, or with a comparison it does not allow, a link it does not
    /// describe or without the quantifier of its cardinality, a comparison between two data it does not offer — is left out, so
    /// that the criteria presented are those searched. Numbers of a link whose conditions hold a variable condition, designated by
    /// <paramref name="variables"/>, are never one condition: a variable condition is the same as no other. Each condition built from
    /// one that <paramref name="variables"/> designate is variable, whatever its place in the criteria as the screen writes them.
    /// </summary>
    public static CriteriaGroup From(SearchCondition? condition, SearchSchema schema, EntityKind entity, IReadOnlyList<string>? variables = null) =>
        From(condition, schema, entity, new VariableConditions(condition, variables));

    internal static CriteriaGroup From(SearchCondition? condition, SearchSchema schema, EntityKind entity, VariableConditions variables) =>
        From(condition, new Context(schema, CriteriaFields.Searched(schema, entity), Designates: true, variables));

    // A group at the root is the group the screen wrote there, never the numbers of a link it joins by OR: the screen writes its
    // root « au moins une » of two blocks of a same link that way, each block its own condition, whose pointers the variable
    // conditions of a saved search keep (CriteriaVariables).
    private static CriteriaGroup From(SearchCondition? condition, Context context) =>
        condition switch
        {
            null => new CriteriaGroup(),
            SearchGroup group => GroupOf(group, context),
            _ => NodeOf(condition, context) as CriteriaGroup ?? With(GroupMode.All, NodeOf(condition, context)),
        };

    // The conditions on the records of a link to several: the records themselves designated there, reached through the link.
    internal static CriteriaGroup Block(
        SearchCondition? condition, SearchSchema schema, SearchLinkDescription link, SearchEntityDescription target, VariableConditions variables) =>
        From(condition, new Context(schema, target, Designates: true, variables, link));

    private static CriteriaNode? NodeOf(SearchCondition condition, Context context) =>
        condition switch
        {
            // The numbers of a link to several records, joined by OR: a single condition on that link.
            SearchGroup group when CriteriaLink.Counted(group, context.Schema, context.Entity, context.Variables) is { } counted => counted,
            SearchGroup group => GroupOf(group, context),
            // The NOT of an OR is « none »; that of a link, « n'est pas renseigné »; of anything else, « none » of that single condition.
            SearchNot { Condition: SearchGroup { Operator: SearchOperator.Or } group } => With(GroupMode.None, [.. group.Conditions.Select(c => NodeOf(c, context))]),
            SearchNot { Condition: SearchLink link } => (CriteriaNode?)CriteriaLink.NotSet(link, context.Schema, context.Entity) ?? With(GroupMode.None, NodeOf(link, context)),
            SearchNot not => With(GroupMode.None, NodeOf(not.Condition, context)),
            SearchCriterion criterion => context.Variables.Built(criterion, CriteriaRule.From(criterion, context.Entity, context.Designates)),
            SearchDataComparison comparison => CriteriaRule.From(comparison, context.Schema, context.Entity, context.Designates, context.Through),
            SearchLink link when context.Entity.Links.FirstOrDefault(l => l.Key == link.Link) is { IsMultiple: false } single => Single(link, single, context),
            SearchLink link => CriteriaLink.From(link, context.Schema, context.Entity, context.Variables),
            _ => null,
        };

    // A link to a single record: what it tests of its record, or the conditions on the data of that record, each by its path
    // (decision of the user, #768), the record itself designated by the link.
    private static CriteriaNode? Single(SearchLink link, SearchLinkDescription description, Context context)
    {
        if (CriteriaLink.Tested(link, description, context.Schema) is { } tested)
            return link.Condition is null ? tested : context.Variables.Built(link.Condition, tested);
        if (link.Condition is null || link.Quantifier is not null)
            return null;

        var within = context with { Entity = Describe(context.Schema, description.Target), Designates = false, Through = description };
        return Prefixed(NodeOf(link.Condition, within), description);
    }

    // The node within a link to a single record, each condition led by the link. The record being unique, the link around « toutes »
    // or « au moins une » of conditions is « toutes » or « au moins une » of the conditions each within it; but « aucune » of them
    // within the link retains a record that has one fulfilling none of them, which « aucune » of the conditions each within the
    // link, retaining a record without one too, does not say: left out, the screen not building it. A group of a single condition
    // is that condition.
    private static CriteriaNode? Prefixed(CriteriaNode? node, SearchLinkDescription link)
    {
        switch (node)
        {
            case CriteriaCondition condition:
                condition.Path.Insert(0, link);
                return condition;
            case CriteriaGroup { Mode: not GroupMode.None, Children.Count: > 0 } group:
                var children = group.Children.Select(child => Prefixed(child, link)).ToList();
                if (children.Any(child => child is null))
                    return null;
                return children.Count == 1 ? children[0] : With(group.Mode, [.. children]);
            default:
                return null;
        }
    }

    // A group of its combination; the conditions within a link to a single record that the link gathers by the same combination
    // are lines of the group, as the screen writes them, each within the link (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md,
    // « Optimiser » gathers them).
    private static CriteriaGroup GroupOf(SearchGroup group, Context context)
    {
        var mode = group.Operator == SearchOperator.And ? GroupMode.All : GroupMode.Any;
        var children = new List<CriteriaNode?>();
        foreach (var condition in group.Conditions)
        {
            var node = NodeOf(condition, context);
            if (condition is SearchLink && node is CriteriaGroup gathered && gathered.Mode == mode)
                children.AddRange(gathered.Children);
            else
                children.Add(node);
        }

        return With(mode, [.. children]);
    }

    internal static SearchEntityDescription Describe(SearchSchema schema, EntityKind entity) => schema.Entities.Single(e => e.Entity == entity);

    private static CriteriaGroup With(GroupMode mode, params CriteriaNode?[] children)
    {
        var group = new CriteriaGroup { Mode = mode };
        group.Children.AddRange(children.OfType<CriteriaNode>());
        return group;
    }

    // What the conditions of a group are on: the schema, the entity, whether the record itself is designated there, at the level of
    // the entity searched, and the link the record is reached through, which the other data compared never lead back by.
    private sealed record Context(
        SearchSchema Schema, SearchEntityDescription Entity, bool Designates, VariableConditions Variables, SearchLinkDescription? Through = null);
}

/// <summary>A criterion on a data of the entity: its comparison, and its values, written as the contract writes them (<see cref="SearchCriterion"/>).</summary>
public sealed class CriteriaRule : CriteriaCondition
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

    /// <summary>
    /// Whether its values are asked at each replay of the saved search, rather than saved (fonctionnel/recherche-avancee/recherches-enregistrees.md);
    /// only for a criterion compared to values (<see cref="TakesValues"/>).
    /// </summary>
    public bool IsVariable { get; set; }

    /// <summary>Whether the criterion is compared to values, which a variable condition leaves to its replay: not to another data, nor to none.</summary>
    public bool TakesValues => Other is null && ValueCount(Comparison).Maximum > 0;

    /// <summary>
    /// Whether the two bounds of « est compris entre » or « n'est pas compris entre » are equal: « compris entre 5 et 5 » says « égal
    /// à 5 » (decision of the user, #768). The field of the second bound is then in error, and the panel is not validated.
    /// </summary>
    public bool BoundsEqual => Bounds() is var (first, second) && Compare(first, second) == 0;

    /// <summary>
    /// The first bound, written as the contract writes it, when the second equals it: the field of the second then admits only what
    /// follows it, as the browser says; empty otherwise.
    /// </summary>
    public string EqualBound => BoundsEqual ? Bounds()!.Value.First : "";

    /// <summary>
    /// The two bounds of « est compris entre » or « n'est pas compris entre » put in order, silently, when the second comes before
    /// the first (decision of the user, #768): « entre 8 et 5 » is « entre 5 et 8 ».
    /// </summary>
    public void OrderBounds()
    {
        if (Bounds() is var (first, second) && Compare(first, second) > 0)
            (Values[0], Values[1]) = (Values[1], Values[0]);
    }

    // The two bounds as the contract writes them, when both are known.
    private (string First, string Second)? Bounds() =>
        Other is null && Comparison is SearchComparison.Between or SearchComparison.NotBetween && Values.Count == 2
        && Bound(Values[0]) is { Length: > 0 } first && Bound(Values[1]) is { Length: > 0 } second
            ? (first, second)
            : null;

    private int Compare(string first, string second) => Field.Type == SearchDataType.Number
        ? int.Parse(first, CultureInfo.InvariantCulture).CompareTo(int.Parse(second, CultureInfo.InvariantCulture))
        : string.CompareOrdinal(first, second);

    // A bound as the contract writes it: a whole number, or a date to the precision of the values, which compare in their order.
    private string Bound(string value) => Field.Type switch
    {
        SearchDataType.Number => WholeNumber.Written(value),
        SearchDataType.Date => DateValue.Written(value, Precision),
        _ => "",
    };

    /// <summary>
    /// For a date: the precision it is compared at, that of its values, or, compared to another date, that of both; each kept apart,
    /// the values and their precision found again when compared to values again.
    /// </summary>
    public SearchDatePrecision Precision => Other is null ? _valuesPrecision : _otherPrecision;

    private SearchDatePrecision _valuesPrecision = SearchDatePrecision.Year;

    private SearchDatePrecision _otherPrecision = SearchDatePrecision.Year;

    /// <summary>
    /// The other data the data is compared to, instead of values (visuel/recherche-avancee/recherche-avancee.md); <c>null</c> for
    /// values, which are kept meanwhile.
    /// </summary>
    public CriteriaOperand? Other { get; private set; }

    /// <summary>
    /// The finest precision a date is compared at, every coarser one offered too: that it is known to (a year of edition only to the
    /// year), or, compared to another date, that of the less precise of both.
    /// </summary>
    public SearchDatePrecision FinestPrecision =>
        Min(Field.DatePrecision ?? SearchDatePrecision.Day, Other?.Field.DatePrecision ?? SearchDatePrecision.Day);

    /// <summary>
    /// Whether the comparison may be to another data: one of those the type of the data allows so, all taking a single value, and
    /// some data reached from the record that it compares to (<see cref="CriteriaOperand.For"/>).
    /// </summary>
    public bool ComparesToData(SearchSchema schema, SearchEntityDescription entity, SearchLinkDescription? through) =>
        Field.DataComparisons.Contains(Comparison) && CriteriaOperand.For(Field, schema, entity, through) is not null;

    /// <summary>
    /// Compares the data to <paramref name="other"/>, or to values again for <c>null</c>; a date to another at the precision shown,
    /// brought down to one both dates are known to, its values left as they are.
    /// </summary>
    public void CompareTo(CriteriaOperand? other)
    {
        var shown = Precision;
        Other = other;
        if (other is not null)
            _otherPrecision = Min(shown, FinestPrecision);
    }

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
        _valuesPrecision = SearchDatePrecision.Year;
        Other = null;
        ChangeComparison(Comparisons[0]);
    }

    /// <summary>
    /// Another comparison, the values kept as far as it takes them, completed by empty ones; for several members, only those
    /// chosen. The other data stays compared for a comparison its type allows to another data, the values otherwise.
    /// </summary>
    public void ChangeComparison(SearchComparison comparison)
    {
        Comparison = comparison;
        if (!Field.DataComparisons.Contains(comparison))
            Other = null;
        var (minimum, maximum) = ValueCount(comparison);
        if (maximum == int.MaxValue)
            Values.RemoveAll(value => value.Length == 0);
        if (Values.Count > maximum)
            Values.RemoveRange(maximum, Values.Count - maximum);
        while (Values.Count < minimum)
            Values.Add("");
    }

    /// <summary>
    /// Another precision of a date: that of the comparison to another date, or that of the values, each cut, or completed by the
    /// first month or day, to it.
    /// </summary>
    public void ChangePrecision(SearchDatePrecision precision)
    {
        if (Other is not null)
        {
            _otherPrecision = precision;
            return;
        }

        _valuesPrecision = precision;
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
    public override SearchCondition Own()
    {
        if (Field.Type == SearchDataType.Record)
            return CriteriaRecords.Criterion(Comparison, Values, IsVariable);
        if (Other is { } other)
        {
            return new SearchDataComparison(
                Field.Key, Comparison, other.ToOperand(), Field.Type == SearchDataType.Text && MatchCaseAndAccents,
                Field.Type == SearchDataType.Date ? Precision : null);
        }

        // Two bounds the other way round are written in order, as the panel puts them (a value of a replay, which no panel validates).
        var ordered = Values.ToList();
        if (Bounds() is var (first, second) && Compare(first, second) > 0)
            (ordered[0], ordered[1]) = (ordered[1], ordered[0]);
        IReadOnlyList<string>? values = ordered.Count == 0 ? null : [.. ordered.Select(Written)];
        return new SearchCriterion(Field.Key, Comparison, values, Field.Type == SearchDataType.Text && MatchCaseAndAccents);
    }

    public override CriteriaCondition Copy()
    {
        var copy = new CriteriaRule(Field)
        {
            Comparison = Comparison,
            MatchCaseAndAccents = MatchCaseAndAccents,
            IsVariable = IsVariable,
            Other = Other?.Copy(),
            _valuesPrecision = _valuesPrecision,
            _otherPrecision = _otherPrecision,
        };
        copy.Values.AddRange(Values);
        return WithPathOf(copy);
    }

    private string Written(string value) => Field.Type switch
    {
        SearchDataType.Number => WholeNumber.Written(value),
        SearchDataType.Date => DateValue.Written(value, Precision),
        _ => value,
    };

    /// <summary>
    /// The criterion as the screen builds it; <c>null</c> for one it does not (<see cref="CriteriaGroup.From(SearchCondition?, SearchSchema, EntityKind, IReadOnlyList{string}?)"/>),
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
            rule._valuesPrecision = DateValue.PrecisionOf(first);
        rule.ChangeComparison(criterion.Comparison);
        return rule;
    }

    /// <summary>
    /// The comparison between two data as the screen builds it; <c>null</c> for one it does not: on a data it does not present, by a
    /// comparison its type does not allow so, to a data it does not reach (<see cref="CriteriaOperand.Of"/>), or with an option of
    /// another type (a precision for a text, case and accents for a date, none for a date, or one both dates are not known to).
    /// </summary>
    internal static CriteriaRule? From(
        SearchDataComparison comparison, SearchSchema schema, SearchEntityDescription entity, bool designates, SearchLinkDescription? through)
    {
        if (CriteriaFields.Of(entity, designates).FirstOrDefault(f => f.Key == comparison.Field) is not { Type: not SearchDataType.Record } field
            || !field.DataComparisons.Contains(comparison.Comparison)
            || CriteriaOperand.Of(field, schema, entity, through, comparison.Other) is not { } other
            || (comparison.MatchCaseAndAccents && field.Type != SearchDataType.Text)
            || comparison.DatePrecision is null == (field.Type == SearchDataType.Date))
            return null;

        var rule = new CriteriaRule(field) { MatchCaseAndAccents = comparison.MatchCaseAndAccents, Other = other };
        rule.ChangeComparison(comparison.Comparison);
        if (comparison.DatePrecision is { } precision)
        {
            if (precision > rule.FinestPrecision)
                return null;
            rule._otherPrecision = precision;
        }

        return rule;
    }

    private static CriteriaRule Designating(SearchFieldDescription field, (SearchComparison Comparison, List<string> Records) designated)
    {
        var rule = new CriteriaRule(field) { Comparison = designated.Comparison };
        rule.Values.AddRange(designated.Records);
        return rule;
    }

    private static SearchDatePrecision Min(SearchDatePrecision one, SearchDatePrecision other) => one < other ? one : other;
}

/// <summary>
/// The other data a data is compared to (visuel/recherche-avancee/recherche-avancee.md): one of the record, or one reached through
/// links each to a single record, chosen step by step: at each step, the data of the record reached that can be compared, then its
/// links to a single record that lead to some. The data compared is never compared to itself, nor the record itself to anything,
/// its records being designated.
/// </summary>
public sealed class CriteriaOperand
{
    private readonly SearchFieldDescription _compared;
    private readonly SearchSchema _schema;
    private readonly SearchEntityDescription _origin;
    private readonly SearchLinkDescription? _through;

    private CriteriaOperand(
        SearchFieldDescription compared, SearchSchema schema, SearchEntityDescription origin, SearchLinkDescription? through, SearchFieldDescription field)
    {
        _compared = compared;
        _schema = schema;
        _origin = origin;
        _through = through;
        Field = field;
    }

    /// <summary>The links followed from the record, each to a single record; none for a data of the record itself.</summary>
    public List<SearchLinkDescription> Links { get; } = [];

    /// <summary>The data compared to, of the record reached.</summary>
    public SearchFieldDescription Field { get; private set; }

    /// <summary>The entity of the record reached after <paramref name="step"/> links.</summary>
    public SearchEntityDescription EntityAt(int step) => step == 0 ? _origin : CriteriaGroup.Describe(_schema, Links[step - 1].Target);

    /// <summary>The data <paramref name="step"/> offers: those of the record reached it can be compared to.</summary>
    public IEnumerable<SearchFieldDescription> FieldsAt(int step) => Fields(_compared, EntityAt(step), step == 0);

    /// <summary>The links <paramref name="step"/> offers: those of the record reached to a single record that lead to some data.</summary>
    public IEnumerable<SearchLinkDescription> LinksAt(int step) => Leading(_compared, _schema, EntityAt(step), step == 0 ? _through : Links[step - 1]);

    /// <summary>
    /// The first data <paramref name="compared"/> may be compared to from a record of <paramref name="entity"/>, reached
    /// <paramref name="through"/> a link if any: of the record, or else through the first link leading to some; <c>null</c> when none
    /// can be reached.
    /// </summary>
    public static CriteriaOperand? For(SearchFieldDescription compared, SearchSchema schema, SearchEntityDescription entity, SearchLinkDescription? through = null)
    {
        if (compared.Type == SearchDataType.Record || compared.DataComparisons.Count == 0
            || PathFrom(compared, schema, entity, through, own: true) is not { } path)
            return null;

        var operand = new CriteriaOperand(compared, schema, entity, through, compared);
        operand.Links.AddRange(path);
        operand.Field = operand.FieldsAt(path.Count).First();
        return operand;
    }

    /// <summary>The data of the record reached after <paramref name="step"/> links: the links that follow are no longer.</summary>
    public void ChooseField(int step, SearchFieldDescription field)
    {
        Links.RemoveRange(step, Links.Count - step);
        Field = field;
    }

    /// <summary>
    /// The link <paramref name="step"/> follows, the links that followed no longer; the data then the first of the record reached, or
    /// of one reached from it through the first links that lead to some.
    /// </summary>
    public void ChooseLink(int step, SearchLinkDescription link)
    {
        Links.RemoveRange(step, Links.Count - step);
        Links.Add(link);
        Links.AddRange(PathFrom(_compared, _schema, EntityAt(Links.Count), link, own: false)!);
        Field = FieldsAt(Links.Count).First();
    }

    public SearchOperand ToOperand() => new(Field.Key, Links.Count == 0 ? null : [.. Links.Select(l => l.Key)]);

    /// <summary>The same data, compared from the same record, apart from it.</summary>
    public CriteriaOperand Copy()
    {
        var copy = new CriteriaOperand(_compared, _schema, _origin, _through, Field);
        copy.Links.AddRange(Links);
        return copy;
    }

    /// <summary>
    /// The data at the end of <paramref name="links"/> chosen in the menu (<see cref="CriteriaMenu"/>): the links that lead to it, each
    /// one the step offers, and a data it offers there; <c>false</c>, the operand unchanged, for one it does not.
    /// </summary>
    public bool Choose(IReadOnlyList<SearchLinkDescription> links, SearchFieldDescription field)
    {
        for (var step = 0; step < links.Count; step++)
        {
            if (!LinksAlong([.. links.Take(step)]).Any(l => l.Key == links[step].Key))
                return false;
        }

        if (!FieldsAlong(links).Any(f => f.Key == field.Key))
            return false;
        Links.Clear();
        Links.AddRange(links);
        Field = field;
        return true;
    }

    /// <summary>The entity reached through <paramref name="links"/> from the record of the data compared.</summary>
    public SearchEntityDescription EntityAlong(IReadOnlyList<SearchLinkDescription> links) =>
        links.Count == 0 ? _origin : CriteriaGroup.Describe(_schema, links[^1].Target);

    /// <summary>The data offered after <paramref name="links"/>: those of the record reached it can be compared to.</summary>
    public IEnumerable<SearchFieldDescription> FieldsAlong(IReadOnlyList<SearchLinkDescription> links) =>
        Fields(_compared, EntityAlong(links), links.Count == 0);

    /// <summary>The links offered after <paramref name="links"/>: those of the record reached to a single record that lead to some data.</summary>
    public IEnumerable<SearchLinkDescription> LinksAlong(IReadOnlyList<SearchLinkDescription> links) =>
        Leading(_compared, _schema, EntityAlong(links), links.Count == 0 ? _through : links[^1]);

    /// <summary>The entity of the record the data compared is on, which the operand starts from.</summary>
    public SearchEntityDescription Origin => _origin;

    /// <summary>The link the record of the data compared is reached through; <c>null</c> for the record of the search.</summary>
    public SearchLinkDescription? Through => _through;

    /// <summary>The data compared, which the operand is compared to.</summary>
    public SearchFieldDescription Compared => _compared;

    /// <summary>The schema the operand is described by.</summary>
    public SearchSchema Schema => _schema;

    /// <summary>
    /// The other data <paramref name="operand"/> names as the screen offers it; <c>null</c> for one it does not: a link that is not
    /// to a single record or leads to no data, a data it cannot be compared to.
    /// </summary>
    internal static CriteriaOperand? Of(
        SearchFieldDescription compared, SearchSchema schema, SearchEntityDescription entity, SearchLinkDescription? through, SearchOperand? operand)
    {
        if (operand is null || For(compared, schema, entity, through) is not { } other)
            return null;

        other.Links.Clear();
        foreach (var key in operand.Links ?? [])
        {
            if (other.LinksAt(other.Links.Count).FirstOrDefault(l => l.Key == key) is not { } link)
                return null;
            other.Links.Add(link);
        }

        if (other.FieldsAt(other.Links.Count).FirstOrDefault(f => f.Key == operand.Field) is not { } field)
            return null;
        other.Field = field;
        return other;
    }

    // Whether two data compare: of the same type, of the same enumeration for an enumeration; any date to any date.
    private static bool Comparable(SearchFieldDescription one, SearchFieldDescription other) =>
        one.Type == other.Type && (one.Type != SearchDataType.Enumeration || one.Enumeration == other.Enumeration);

    // The data of a record of entity that compared compares to: never the record itself, nor, on the record of the data compared
    // itself, that very data.
    private static IEnumerable<SearchFieldDescription> Fields(SearchFieldDescription compared, SearchEntityDescription entity, bool own) =>
        CriteriaFields.Of(entity, designates: false).Where(f => Comparable(compared, f) && !(own && f.Key == compared.Key));

    // The links of entity, reached through a link, to a single record that lead to some data compared compares to, at their end or
    // further on: those the record offers (CriteriaMenu.Onward).
    private static IEnumerable<SearchLinkDescription> Leading(
        SearchFieldDescription compared, SearchSchema schema, SearchEntityDescription entity, SearchLinkDescription? through) =>
        CriteriaMenu.Onward(entity, through)
            .Where(l => !l.IsMultiple && PathFrom(compared, schema, CriteriaGroup.Describe(schema, l.Target), l, own: false) is not null);

    // The shortest path of links to a single record from a record of entity, reached through a link, to one carrying some data compared
    // compares to, through the links each record offers: none when the record carries one itself (own: the record of the data
    // compared); null when no path leads to one. Breadth first, each entity reached through each link looked at once, the links of the
    // model making cycles (a universe and its parent).
    private static List<SearchLinkDescription>? PathFrom(
        SearchFieldDescription compared, SearchSchema schema, SearchEntityDescription entity, SearchLinkDescription? through, bool own)
    {
        if (Fields(compared, entity, own).Any())
            return [];

        var seen = new HashSet<(EntityKind, string?)> { (entity.Entity, through?.Key) };
        var paths = new Queue<(SearchEntityDescription Entity, SearchLinkDescription? Through, List<SearchLinkDescription> Path)>([(entity, through, [])]);
        while (paths.TryDequeue(out var reached))
        {
            foreach (var link in CriteriaMenu.Onward(reached.Entity, reached.Through).Where(l => !l.IsMultiple))
            {
                var target = CriteriaGroup.Describe(schema, link.Target);
                List<SearchLinkDescription> path = [.. reached.Path, link];
                if (Fields(compared, target, own: false).Any())
                    return path;
                if (seen.Add((target.Entity, link.Key)))
                    paths.Enqueue((target, link, path));
            }
        }

        return null;
    }
}

/// <summary>
/// What a condition on a link to a single record tests (visuel/recherche-avancee/recherche-avancee.md): that it is one of some
/// records, or none of them; that it is set or not, for a link that may not be. Its data have conditions of their own, each by its
/// path (decision of the user, #768).
/// </summary>
public enum LinkTest
{
    IsOneOf,
    IsNoneOf,
    IsSet,
    IsNotSet,
}

/// <summary>
/// A condition on the records linked to the record its group is on, or to one reached through its path
/// (fonctionnel/recherche-avancee/liens-entre-entites.md).
/// <list type="bullet">
/// <item>To a single record: what it tests of it (<see cref="Test"/>), its records designated or whether it is set.</item>
/// <item>
/// To several records, a block: their numbers (<see cref="Counts"/>), any of which will do, and the conditions they fulfil
/// (<see cref="Conditions"/>), both optional; without a number, at least one of them fulfils the conditions.
/// </item>
/// </list>
/// </summary>
public sealed class CriteriaLink : CriteriaCondition
{
    private CriteriaLink(SearchLinkDescription link, SearchEntityDescription target, SearchSchema schema)
    {
        Link = link;
        Target = target;
        Schema = schema;
    }

    public SearchLinkDescription Link { get; }

    /// <summary>The entity of the linked records, whose data the conditions compare.</summary>
    public SearchEntityDescription Target { get; }

    /// <summary>The schema, for the links of the linked records, which a condition follows in turn.</summary>
    public SearchSchema Schema { get; }

    public bool IsMultiple => Link.IsMultiple;

    /// <summary>For a link to a single record: what the condition tests of it.</summary>
    public LinkTest Test { get; private set; }

    // The variable conditions of the criteria read back, which its blocks keep apart and mark (CriteriaGroup.From).
    private VariableConditions _variables = VariableConditions.None;

    /// <summary>For « est l'un de » and « n'est aucun de »: the identifiers of the records designated.</summary>
    public List<Guid> Records { get; } = [];

    /// <summary>For « est l'un de » and « n'est aucun de »: whether the records are asked at each replay of the saved search, rather than saved.</summary>
    public bool IsVariable { get; set; }

    /// <summary>Whether the condition designates records, which a variable condition leaves to its replay.</summary>
    public bool TakesValues => !IsMultiple && Test is LinkTest.IsOneOf or LinkTest.IsNoneOf;

    /// <summary>For a link to several records: the numbers of those that fulfil the conditions, any of which will do; none for « au moins un ».</summary>
    public List<LinkCount> Counts { get; } = [];

    /// <summary>For a link to several records: the conditions its records fulfil, on their data; <c>null</c> without any.</summary>
    public CriteriaGroup? Conditions { get; private set; }

    /// <summary>
    /// What a condition on a link to a single record may test: its records designated, for a record chosen by its name; whether
    /// it is set, for a link that may not be; none for a link always set to a record chosen by no name (a visual's edition),
    /// which only leads to the data of its record.
    /// </summary>
    public static IReadOnlyList<LinkTest> Tests(SearchLinkDescription link) =>
    [
        .. CriteriaRecords.AreDesignated(link.Target) ? [LinkTest.IsOneOf, LinkTest.IsNoneOf] : Array.Empty<LinkTest>(),
        .. link.IsOptional ? [LinkTest.IsSet, LinkTest.IsNotSet] : Array.Empty<LinkTest>(),
    ];

    /// <summary>
    /// A new condition on <paramref name="link"/>: to a single record, its first test; to several, neither number nor condition,
    /// nothing being added that the user did not choose (decision of the user, #750).
    /// </summary>
    public static CriteriaLink On(SearchLinkDescription link, SearchSchema schema)
    {
        var node = new CriteriaLink(link, CriteriaGroup.Describe(schema, link.Target), schema);
        if (!link.IsMultiple)
            node.Test = Tests(link)[0];
        return node;
    }

    /// <summary>Another test of a link to a single record.</summary>
    public void ChangeTest(LinkTest test) => Test = test;

    /// <summary>A number more, « égal à » nothing yet.</summary>
    public void AddCount() => Counts.Add(new LinkCount());

    /// <summary>The conditions on the records of a link to several, created with the first one added among them.</summary>
    public CriteriaGroup EnsureConditions() => Conditions ??= new CriteriaGroup();

    /// <summary>
    /// The link followed. To a single record, as its test says. To several, the link « au moins un » without a number, otherwise
    /// one link « un nombre » per number, joined by OR, each with the conditions, or none without them.
    /// </summary>
    public override SearchCondition Own()
    {
        if (IsMultiple)
        {
            var condition = Conditions is { Children.Count: > 0 } conditions ? conditions.ToCondition() : null;
            if (Counts.Count == 0)
                return new SearchLink(Link.Key, condition, new SearchQuantifier(SearchQuantifierKind.Any));
            var links = Counts.Select(count => (SearchCondition)new SearchLink(Link.Key, condition, count.ToQuantifier())).ToList();
            return links.Count == 1 ? links[0] : new SearchGroup(SearchOperator.Or, links);
        }

        return Test switch
        {
            LinkTest.IsSet => new SearchLink(Link.Key),
            LinkTest.IsNotSet => new SearchNot(new SearchLink(Link.Key)),
            _ => new SearchLink(
                Link.Key,
                CriteriaRecords.Criterion(Test == LinkTest.IsOneOf ? SearchComparison.IsOneOf : SearchComparison.IsNoneOf, [.. Records.Select(r => r.ToString())], IsVariable)),
        };
    }

    /// <summary>
    /// A copy that the panel of a condition changes: its test, its records and its numbers apart; the conditions on the records of
    /// a link to several, which the panel does not change, the same.
    /// </summary>
    public override CriteriaCondition Copy()
    {
        var copy = new CriteriaLink(Link, Target, Schema) { Test = Test, IsVariable = IsVariable, Conditions = Conditions, _variables = _variables };
        copy.Records.AddRange(Records);
        copy.Counts.AddRange(Counts.Select(count => count.Copy()));
        return WithPathOf(copy);
    }

    /// <summary>
    /// The condition on <paramref name="condition"/>'s link to several records as the screen builds it; <c>null</c> for a link
    /// <paramref name="entity"/> does not have to several records, with a quantifier it does not set, or whose conditions it all
    /// leaves out.
    /// </summary>
    internal static CriteriaLink? From(SearchLink condition, SearchSchema schema, SearchEntityDescription entity, VariableConditions? variables = null)
    {
        if (entity.Links.FirstOrDefault(l => l.Key == condition.Link) is not { IsMultiple: true } link)
            return null;

        var node = new CriteriaLink(link, CriteriaGroup.Describe(schema, link.Target), schema) { _variables = variables ?? VariableConditions.None };
        switch (condition.Quantifier)
        {
            case { Kind: SearchQuantifierKind.Any }:
                break;
            case { Kind: SearchQuantifierKind.Count } quantifier when LinkCount.From(quantifier) is { } count:
                node.Counts.Add(node._variables.Built(quantifier, count));
                break;
            default:
                return null;
        }

        return node.Fulfils(condition.Condition) ? node : null;
    }

    /// <summary>
    /// What <paramref name="condition"/> on its link to a single record tests, as the screen builds it: its records designated, for a
    /// record chosen by its name, or that it is set, for a link that may not be; <c>null</c> for any other condition.
    /// </summary>
    internal static CriteriaLink? Tested(SearchLink condition, SearchLinkDescription link, SearchSchema schema)
    {
        if (link.IsMultiple || condition.Quantifier is not null)
            return null;

        var tests = Tests(link);
        var node = new CriteriaLink(link, CriteriaGroup.Describe(schema, link.Target), schema);
        switch (condition.Condition)
        {
            case null when tests.Contains(LinkTest.IsSet):
                node.Test = LinkTest.IsSet;
                return node;
            case SearchCriterion criterion when tests.Contains(LinkTest.IsOneOf) && CriteriaRecords.From(criterion) is { } designated:
                node.Test = designated.Comparison == SearchComparison.IsOneOf ? LinkTest.IsOneOf : LinkTest.IsNoneOf;
                node.Records.AddRange(designated.Records.Select(Guid.Parse));
                return node;
            default:
                return null;
        }
    }

    /// <summary>
    /// The links « un nombre » joined by <paramref name="group"/>, all on the same link with the same conditions, as a single
    /// condition with their numbers, as the screen builds them; <c>null</c> for any other group. Conditions that hold one of
    /// <paramref name="variables"/> are the same as no other: each link stays its own block, with its own values.
    /// </summary>
    internal static CriteriaLink? Counted(SearchGroup group, SearchSchema schema, SearchEntityDescription entity, VariableConditions variables)
    {
        if (group is not { Operator: SearchOperator.Or, Conditions.Count: > 1 }
            || group.Conditions.Any(c => c is not SearchLink { Quantifier.Kind: SearchQuantifierKind.Count }))
            return null;

        var links = group.Conditions.Cast<SearchLink>().ToList();
        var first = links[0];
        if (links.Any(l => l.Link != first.Link || variables.Hold(l.Condition) || !SameCondition(l.Condition, first.Condition))
            || From(first, schema, entity, variables) is not { } node)
            return null;

        foreach (var quantifier in links.Skip(1).Select(link => link.Quantifier!))
        {
            if (LinkCount.From(quantifier) is not { } count)
                return null;
            node.Counts.Add(variables.Built(quantifier, count));
        }

        return node;
    }

    private static bool SameCondition(SearchCondition? one, SearchCondition? other) =>
        JsonSerializer.Serialize(one, JsonSerializerOptions.Web) == JsonSerializer.Serialize(other, JsonSerializerOptions.Web);

    // The conditions on the records of a link to several, as the screen builds them, the records themselves designated there;
    // false for conditions it all leaves out.
    private bool Fulfils(SearchCondition? condition)
    {
        if (condition is null)
            return true;

        Conditions = CriteriaGroup.Block(condition, Schema, Link, Target, _variables);
        return Conditions.Children.Count > 0;
    }

    /// <summary>« n'est pas renseigné », the NOT of <paramref name="condition"/>; <c>null</c> for a link the screen does not test so.</summary>
    internal static CriteriaLink? NotSet(SearchLink condition, SearchSchema schema, SearchEntityDescription entity) =>
        condition is { Condition: null, Quantifier: null } && entity.Links.FirstOrDefault(l => l.Key == condition.Link) is { } link
            && Tested(condition, link, schema) is { Test: LinkTest.IsSet } node
            ? node.With(LinkTest.IsNotSet)
            : null;

    private CriteriaLink With(LinkTest test)
    {
        Test = test;
        return this;
    }
}

/// <summary>
/// A number of the records of a link to several that fulfil its conditions (fonctionnel/recherche-avancee/liens-entre-entites.md),
/// compared as any number, but never so that it says « au moins un », which the link without a number says, nor « aucun », which
/// the group « aucune des conditions suivantes » around the link says.
/// </summary>
public sealed class LinkCount
{
    private static int _lastKey;

    /// <summary>Tells the number apart on the screen, whatever is added or removed around it.</summary>
    public int Key { get; } = Interlocked.Increment(ref _lastKey);

    public SearchComparison Comparison { get; private set; } = SearchComparison.EqualTo;

    /// <summary>The number, or the two bounds, it is compared to.</summary>
    public List<string> Values { get; } = [""];

    /// <summary>Whether the number is asked at each replay of the saved search, rather than saved.</summary>
    public bool IsVariable { get; set; }

    /// <summary>How a number of linked records is compared, as any number.</summary>
    public static readonly IReadOnlyList<SearchComparison> Comparisons =
    [
        SearchComparison.EqualTo, SearchComparison.NotEqualTo, SearchComparison.LessThan, SearchComparison.LessThanOrEqualTo,
        SearchComparison.GreaterThan, SearchComparison.GreaterThanOrEqualTo, SearchComparison.Between, SearchComparison.NotBetween,
    ];

    /// <summary>
    /// The least number the field at <paramref name="position"/> admits: a smaller one would say « au moins un », which the link
    /// without a number says (« supérieur ou égal à 1 », « supérieur à 0 », « différent de 0 », « non compris entre 0 et 0 »), or
    /// « aucun », which its NOT says (« égal à 0 », « inférieur à 1 », « inférieur ou égal à 0 », « compris entre 0 et 0 »). The second
    /// bound of « compris entre » and « non compris entre » equal to the first is refused too, as « égal à » (decision of the user, #768).
    /// </summary>
    public int Minimum(int position) => (Comparison, position) switch
    {
        (SearchComparison.GreaterThanOrEqualTo or SearchComparison.LessThan, _) => 2,
        (SearchComparison.Between or SearchComparison.NotBetween, 0) => 0,
        (SearchComparison.Between or SearchComparison.NotBetween, 1) when Bounds() is var (first, second) && first == second => Math.Max(1, first + 1),
        _ => 1,
    };

    /// <summary>Whether the number at <paramref name="position"/> is below <see cref="Minimum"/>, which the field shows in error.</summary>
    public bool IsTooSmall(int position) =>
        WholeNumber.Written(Values[position]) is { Length: > 0 } written
        && int.Parse(written, CultureInfo.InvariantCulture) < Minimum(position);

    /// <summary>Another comparison, its values kept as far as it takes them.</summary>
    public void ChangeComparison(SearchComparison comparison)
    {
        Comparison = comparison;
        var count = CriteriaRule.ValueCount(comparison).Minimum;
        if (Values.Count > count)
            Values.RemoveRange(count, Values.Count - count);
        while (Values.Count < count)
            Values.Add("");
    }

    /// <summary>The two bounds put in order, silently, when the second comes before the first (decision of the user, #768).</summary>
    public void OrderBounds()
    {
        if (Bounds() is var (first, second) && first > second)
            (Values[0], Values[1]) = (Values[1], Values[0]);
    }

    // The two bounds of « compris entre » or « non compris entre », when both are whole numbers.
    private (int First, int Second)? Bounds() =>
        Comparison is SearchComparison.Between or SearchComparison.NotBetween && Values.Count == 2
        && WholeNumber.Written(Values[0]) is { Length: > 0 } first && WholeNumber.Written(Values[1]) is { Length: > 0 } second
            ? (int.Parse(first, CultureInfo.InvariantCulture), int.Parse(second, CultureInfo.InvariantCulture))
            : null;

    public SearchQuantifier ToQuantifier()
    {
        // Two bounds the other way round are written in order, as the panel puts them (a number of a replay).
        var written = Values.Select(WholeNumber.Written).ToList();
        if (Bounds() is var (first, second) && first > second)
            (written[0], written[1]) = (written[1], written[0]);
        return new(SearchQuantifierKind.Count, Comparison, written);
    }

    /// <summary>The same number apart, which the panel of its link changes until it is validated.</summary>
    public LinkCount Copy()
    {
        var copy = new LinkCount { Comparison = Comparison, IsVariable = IsVariable };
        copy.Values.Clear();
        copy.Values.AddRange(Values);
        return copy;
    }

    /// <summary>The number of <paramref name="quantifier"/>; <c>null</c> for one compared in a way the screen does not.</summary>
    internal static LinkCount? From(SearchQuantifier quantifier)
    {
        if (quantifier is not { Kind: SearchQuantifierKind.Count, Comparison: { } comparison } || !Comparisons.Contains(comparison))
            return null;

        var count = new LinkCount();
        count.Values.Clear();
        count.Values.AddRange(quantifier.Values ?? []);
        count.ChangeComparison(comparison);
        return count;
    }
}

/// <summary>
/// Records designated by their identifiers, « la fiche elle-même » or the record of a link to a single one: only those chosen by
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

    /// <summary>
    /// The criterion on the record itself, written « est » or « n'est pas » for a single record. A variable one stays « est l'un
    /// de » or « n'est aucun de », whatever the records it was built with: they are not saved, and its replay designates as many as
    /// it chooses (fonctionnel/recherche-avancee/recherches-enregistrees.md, Conditions variables).
    /// </summary>
    public static SearchCriterion Criterion(SearchComparison comparison, IReadOnlyList<string> records, bool variable = false) =>
        new(CriteriaFields.Record, variable ? comparison : Written(comparison, records.Count), records.Count == 0 ? null : records);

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
        CriteriaLink link => Within(link) is { } condition ? Led(link, Following(link, condition)) : null,
        _ => null,
    };

    // The link to what designates records, « au moins un » of them for a link to several: each labelled.
    private static SearchLink Following(CriteriaLink link, SearchCondition condition) =>
        new(link.Link.Key, condition, link.Link.IsMultiple ? new SearchQuantifier(SearchQuantifierKind.Any) : null);

    // A condition within the links of the path of a condition, the first outermost.
    private static SearchCondition Led(CriteriaCondition at, SearchCondition condition) =>
        Enumerable.Reverse(at.Path).Aggregate(condition, (inner, link) => new SearchLink(link.Key, inner));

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
                if (link.Conditions is { } conditions)
                    Keep(conditions, known);
                break;
        }
    }

    // What the records of a link designated, or the conditions on its records, designate.
    private static SearchCondition? Within(CriteriaLink link) => link.Test switch
    {
        _ when link.IsMultiple => link.Conditions is { } conditions ? Of(conditions) : null,
        LinkTest.IsOneOf or LinkTest.IsNoneOf when link.Records.Count > 0 =>
            CriteriaRecords.Criterion(SearchComparison.IsOneOf, [.. link.Records.Select(r => r.ToString())]),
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
    /// The entity searched, as the criteria at its level query it: an edition searched is one in the collection
    /// (fonctionnel/recherche-avancee/entites-recherchees.md), whose possession, and the purchase intent that would target it, then
    /// say nothing, and are not offered, a choice that does nothing having no place on the screen
    /// (visuel/charte-graphique/convivialite-et-efficacite.md); within a linked record, they remain.
    /// </summary>
    public static SearchEntityDescription Searched(SearchSchema schema, EntityKind entity)
    {
        var description = CriteriaGroup.Describe(schema, entity);
        return entity != EntityKind.Edition
            ? description
            : description with
            {
                Fields = [.. description.Fields.Where(f => f.Key != "possession")],
                Links = [.. description.Links.Where(l => l.Key != "purchaseIntent")],
            };
    }

    /// <summary>
    /// Those of the schema, those every entity has last; first, the record itself, where it is <paramref name="designates"/>d: for
    /// the entity searched and the records of a link to several, a record at the end of a link to a single one being designated by
    /// its link (visuel/recherche-avancee/recherche-avancee.md), and for a record chosen by its name.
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
/// The pattern of a year field, of four digits, that admits only the years from <c>least</c> on: what a field that is not a number
/// can say of its least value, the browser checking it as it checks a <c>min</c> (the second bound of « compris entre »).
/// </summary>
public static class YearPattern
{
    public static string From(int least)
    {
        if (least > 9999)
            return "(?!)";
        if (least < 1)
            least = 1;
        var digits = least.ToString("0000", CultureInfo.InvariantCulture);
        var alternatives = new List<string> { digits };
        for (var position = 0; position < 4; position++)
        {
            var digit = digits[position];
            if (digit == '9')
                continue;
            var rest = 3 - position;
            alternatives.Add($"{digits[..position]}[{(char)(digit + 1)}-9]{(rest > 0 ? $"[0-9]{{{rest}}}" : "")}");
        }

        return string.Join('|', alternatives);
    }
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
