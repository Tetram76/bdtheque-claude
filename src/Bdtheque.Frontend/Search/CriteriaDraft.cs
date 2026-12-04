using System.Globalization;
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

/// <summary>A condition of the criteria being built on the screen of the advanced search: a group, or a criterion on a data.</summary>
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
    /// a comparison it does not allow, a link between entities, a comparison between two data — is left out, so that the criteria
    /// presented are those searched.
    /// </summary>
    public static CriteriaGroup From(SearchCondition? condition, SearchEntityDescription entity) =>
        condition switch
        {
            null => new CriteriaGroup(),
            SearchGroup or SearchNot => (CriteriaGroup)NodeOf(condition, entity)!,
            _ => With(GroupMode.All, NodeOf(condition, entity)),
        };

    private static CriteriaNode? NodeOf(SearchCondition condition, SearchEntityDescription entity) =>
        condition switch
        {
            SearchGroup group => With(group.Operator == SearchOperator.And ? GroupMode.All : GroupMode.Any, [.. group.Conditions.Select(c => NodeOf(c, entity))]),
            // The NOT of an OR is « none »; of anything else, « none » of that single condition.
            SearchNot { Condition: SearchGroup { Operator: SearchOperator.Or } group } => With(GroupMode.None, [.. group.Conditions.Select(c => NodeOf(c, entity))]),
            SearchNot not => With(GroupMode.None, NodeOf(not.Condition, entity)),
            SearchCriterion criterion => CriteriaRule.From(criterion, entity),
            _ => null,
        };

    private static CriteriaGroup With(GroupMode mode, params CriteriaNode?[] children)
    {
        var group = new CriteriaGroup { Mode = mode };
        group.Children.AddRange(children.OfType<CriteriaNode>());
        return group;
    }
}

/// <summary>A criterion on a data of the entity: its comparison, and its values, written as the contract writes them (<see cref="SearchCriterion"/>).</summary>
public sealed class CriteriaRule : CriteriaNode
{
    private CriteriaRule(SearchFieldDescription field) => Field = field;

    public SearchFieldDescription Field { get; private set; }

    public SearchComparison Comparison { get; private set; }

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
        rule.ChangeComparison(field.Comparisons[0]);
        return rule;
    }

    /// <summary>Another data, with its first comparison: the values of one type mean nothing to another.</summary>
    public void ChangeField(SearchFieldDescription field)
    {
        Field = field;
        Values.Clear();
        MatchCaseAndAccents = false;
        Precision = SearchDatePrecision.Year;
        ChangeComparison(field.Comparisons[0]);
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
    public override SearchCondition ToCondition() =>
        new SearchCriterion(
            Field.Key, Comparison, Values.Count == 0 ? null : [.. Values.Select(Written)], Field.Type == SearchDataType.Text && MatchCaseAndAccents);

    private string Written(string value) => Field.Type switch
    {
        SearchDataType.Number => int.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(CultureInfo.InvariantCulture)
            : "",
        SearchDataType.Date => DateValue.Written(value, Precision),
        _ => value,
    };

    /// <summary>The criterion as the screen builds it; <c>null</c> for one it does not (<see cref="CriteriaGroup.From"/>).</summary>
    internal static CriteriaRule? From(SearchCriterion criterion, SearchEntityDescription entity)
    {
        if (CriteriaFields.Of(entity).FirstOrDefault(f => f.Key == criterion.Field) is not { } field || !field.Comparisons.Contains(criterion.Comparison))
            return null;

        var rule = new CriteriaRule(field) { Comparison = criterion.Comparison, MatchCaseAndAccents = criterion.MatchCaseAndAccents };
        rule.Values.AddRange(criterion.Values ?? []);
        if (field.Type == SearchDataType.Date && rule.Values.FirstOrDefault() is { } first)
            rule.Precision = DateValue.PrecisionOf(first);
        rule.ChangeComparison(criterion.Comparison);
        return rule;
    }
}

/// <summary>The data of an entity a criterion of the screen compares.</summary>
public static class CriteriaFields
{
    /// <summary>
    /// Those of the schema but the record itself, which a criterion compares by its identity: it designates related records, which
    /// the criteria on the linked entities choose (#750).
    /// </summary>
    public static IEnumerable<SearchFieldDescription> Of(SearchEntityDescription entity) =>
        entity.Fields.Where(f => f.Type != SearchDataType.Record);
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
