using System.Globalization;
using System.Text;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// Says in plain words what criteria retain (fonctionnel/recherche-avancee/explication-en-clair.md): a sentence per condition, in the
/// order of the screen, those of a group set in under the sentence that heads it. It says exactly what the search retains
/// (fonctionnel/recherche-avancee/comparaisons.md): a group « aucune » is never said, each of its conditions being said by its exact
/// opposite, which the absent data satisfy, and a date known less precisely than compared; a negative comparison says that its data
/// must be set; a comparison to another data, that both must be.
/// </summary>
public sealed class CriteriaExplanation(
    IStringLocalizer<CriteriaExplanation> texts, CriteriaTexts criteria, ValueLabels values, DisplayFormatter format)
{
    // The texts of a sentence whose subject is several records, or one.
    private const string PluralKey = "Plural";
    private const string OneKey = "One";

    // The comparisons that say what the data is not: they require it set, which their opposite does not.
    private static readonly HashSet<SearchComparison> Negative = [SearchComparison.DoesNotContain, SearchComparison.NotEqualTo, SearchComparison.IsNot, SearchComparison.IsNoneOf, SearchComparison.NotBetween];

    /// <summary>
    /// The explanation of the criteria of <paramref name="root"/> on <paramref name="entity"/>, the records they designate named by
    /// <paramref name="label"/>; a variable condition reads « valeur demandée au rejeu » when <paramref name="askVariables"/>, with its
    /// values otherwise (those given at the replay).
    /// </summary>
    public ClearExplanation Explain(CriteriaGroup root, EntityKind entity, Func<Guid, string> label, bool askVariables)
    {
        var context = new Context(label, askVariables);
        var (combination, lines) = Lines(root, false, new Subject(entity, Plural: true), context);
        var plural = Lowered(values.Of(entity));
        if (lines.Count == 0)
            return new ClearExplanation(combination == SearchOperator.And ? texts["Lead.Every", plural] : texts["Lead.None"], []);

        // The conditions of the root joined by their combination, « et » or « ou », as the sentence goes on.
        string join = texts[combination == SearchOperator.And ? "Join.And" : "Join.Or"];
        var joined = lines.Select((line, index) => index == 0 ? line : line with { Sentence = [new ClearPart(join), .. line.Sentence] }).ToList();
        // As the plan heads the criteria: « Cette recherche retient les albums qui remplissent toutes les conditions suivantes : ».
        return new ClearExplanation(texts["Lead", plural, texts[$"Group.{combination}"]], Punctuated(joined, last: true));
    }

    /// <summary>
    /// The explanation of saved criteria, where no screen built them: read as the screen builds them, from the schema of the search,
    /// the records they designate labelled as the screen labels them.
    /// </summary>
    /// <exception cref="Api.ApiProblemException">The API could not answer.</exception>
    public async Task<ClearExplanation> ExplainAsync(
        Api.ApiClient api, RecordLabels records, EntityKind entity, SearchCondition? saved, IReadOnlyList<string>? variables, bool askVariables) =>
        await ExplainAsync(api, records, await api.GetAsync<SearchSchema>("/catalog/search/schema"), entity, saved, variables, askVariables);

    /// <inheritdoc cref="ExplainAsync(Api.ApiClient, RecordLabels, EntityKind, SearchCondition?, IReadOnlyList{string}?, bool)"/>
    /// <param name="schema">The schema of the search, already read.</param>
    public async Task<ClearExplanation> ExplainAsync(
        Api.ApiClient api, RecordLabels records, SearchSchema schema, EntityKind entity, SearchCondition? saved, IReadOnlyList<string>? variables,
        bool askVariables)
    {
        var root = CriteriaGroup.From(saved, schema, entity, variables);
        var labels = await DesignationLabels.OfAsync(api, records, entity, root);
        return Explain(root, entity, id => labels.GetValueOrDefault(id) ?? id.ToString(), askVariables);
    }

    // What the conditions of a line are about, and whether they are several (« qui ont »), or one (« qui a »).
    private sealed record Subject(EntityKind Entity, bool Plural);

    private sealed record Context(Func<Guid, string> Label, bool AskVariables);

    private static string Number(Subject subject) => subject.Plural ? PluralKey : OneKey;

    private string Missing => texts["Missing"];

    // The lines of a group, its « aucune » or its being said by its opposite carried down to its conditions, which are then combined
    // by « toutes » or « au moins une » only; a nested group of the same combination, or of a single line, said among them.
    private (SearchOperator Combination, List<ClearLine> Lines) Lines(CriteriaGroup group, bool negated, Subject subject, Context context)
    {
        var (combination, childrenNegated) = Carried(group.Mode, negated);
        var lines = new List<ClearLine>();
        foreach (var child in group.Children)
        {
            if (child is CriteriaGroup nested)
            {
                var (nestedCombination, nestedLines) = Lines(nested, childrenNegated, subject, context);
                if (nestedCombination == combination || nestedLines.Count == 1)
                    lines.AddRange(nestedLines);
                else if (nestedLines.Count > 0)
                    lines.Add(new ClearLine([new ClearPart(texts[$"Group.{nestedCombination}"])], nestedLines));
            }
            else
            {
                lines.Add(Line(child, childrenNegated, subject, context));
            }
        }

        return (combination, lines);
    }

    // How a group, said by its opposite or not, combines its conditions, and whether each is then said by its opposite: « aucune »
    // is « toutes » of the opposites, the opposite of « toutes » « au moins une » of them.
    private static (SearchOperator Combination, bool ChildrenNegated) Carried(GroupMode mode, bool negated) => (mode, negated) switch
    {
        (GroupMode.All, false) => (SearchOperator.And, false),
        (GroupMode.All, true) => (SearchOperator.Or, true),
        (GroupMode.Any, false) => (SearchOperator.Or, false),
        (GroupMode.Any, true) => (SearchOperator.And, true),
        (_, false) => (SearchOperator.And, true),
        _ => (SearchOperator.Or, false),
    };

    // « qui remplissent toutes les conditions suivantes : », « qui remplit au moins une des conditions suivantes : », after the number
    // of the records of a linked list, as the plan says it.
    private string Fulfils(SearchOperator combination, Subject subject) =>
        texts[$"Fulfils.{combination}.{Number(subject)}"];

    private ClearLine Line(CriteriaNode node, bool negated, Subject subject, Context context) =>
        node is CriteriaCondition condition ? Led(condition, negated, subject, context) : Own(node, negated, subject, [], context);

    private ClearLine Own(CriteriaNode node, bool negated, Subject subject, List<string> path, Context context) => node switch
    {
        CriteriaRule { Field.Type: SearchDataType.Record } rule => new ClearLine(RecordItself(rule, negated, subject, context), []),
        CriteriaRule { Other: { } other } rule => new ClearLine(ComparedToData(rule, other, negated, subject, path), []),
        CriteriaRule rule => new ClearLine(Criterion(rule, negated, subject, path, context), []),
        CriteriaLink { IsMultiple: true } link => Several(link, negated, subject, context),
        // A condition is a criterion or a link.
        _ => new ClearLine(Single((CriteriaLink)node, negated, subject, path, context), []),
    };

    // A condition by its path, from its step on, organised as ever: « Série remplit cette condition : », the condition on the record
    // reached set in, each said in the words of the plan (decision of the user, #768); under its opposite, the record being absent
    // satisfies it, said first (« Série n'est pas renseignée, ou remplit cette condition : »).
    private ClearLine Led(CriteriaCondition condition, bool negated, Subject subject, Context context) => Led(condition, 0, negated, subject, context);

    private ClearLine Led(CriteriaCondition condition, int step, bool negated, Subject subject, Context context)
    {
        if (step == condition.Path.Count)
            return Own(condition, negated, subject, [], context);

        var link = condition.Path[step];
        var line = Led(condition, step + 1, negated, new Subject(link.Target, Plural: false), context);
        List<ClearPart> head = [new ClearPart(criteria.Of(subject.Entity, link), IsData: true)];
        if (negated && link.IsOptional)
            head.Add(new ClearPart(texts["OrAbsent", criteria.Of(subject.Entity, link, LinkTest.IsNotSet, 0)]));
        head.Add(new ClearPart(texts["Block.This"]));
        return new ClearLine(head, [line]);
    }

    private string Separator => texts["Path.Separator"];

    // The data of a condition by its path, in bold, as the plan says it.
    private static ClearPart Data(IEnumerable<string> path, string name) => new(string.Join(" › ", path.Append(name)), IsData: true);

    // « qui est Science-fiction », « qui n'est ni … ni … », going on the sentence of a linked list: its records themselves.
    private List<ClearPart> Designated(CriteriaRule rule, bool negated, Subject subject, Context context)
    {
        var oneOf = rule.Comparison == SearchComparison.IsOneOf != negated;
        var number = Number(subject);
        if (rule.IsVariable && context.AskVariables)
            return [new ClearPart(texts[$"Record.{(oneOf ? "Among" : "NotAmong")}.{number}"]), Asked(plural: true)];

        var labels = Quoted(rule.Values.Select(v => Guid.TryParse(v, out var id) ? context.Label(id) : v));
        var key = (oneOf, labels.Count) switch
        {
            (true, _) => "Is",
            (false, 1) => "IsNot",
            _ => "Neither",
        };
        return [new ClearPart(texts[$"Record.{key}.{number}", oneOf ? Or(labels) : Neither(labels)])];
    }

    // « est « Point zéro (Ωmega - T. 1) » »: the record itself, which always exists, said by its comparison and the records it
    // designates only, quoted (decision of the user, #768).
    private List<ClearPart> RecordItself(CriteriaRule rule, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison)!.Value : rule.Comparison;
        if (rule.IsVariable && context.AskVariables)
        {
            var among = comparison is SearchComparison.Is or SearchComparison.IsOneOf ? SearchComparison.IsOneOf : SearchComparison.IsNoneOf;
            return [new ClearPart(AmongAsked(criteria.Of(entity, among, 2))), Asked(plural: true)];
        }

        var labels = Quoted(rule.Values.Select(v => Guid.TryParse(v, out var id) ? context.Label(id) : v));
        return [new ClearPart($"{criteria.Of(entity, comparison, labels.Count)} {Values(labels)}")];
    }

    // Records designated, by their labels quoted (decision of the user, #768).
    private List<string> Quoted(IEnumerable<string> labels) => [.. labels.Select(label => texts["Quoted", label].Value)];

    // « Titre contient « pirate » », as the plan says it, with what the absent data and the precision of a date decide.
    private List<ClearPart> Criterion(CriteriaRule rule, bool negated, Subject subject, List<string> path, Context context)
    {
        var entity = subject.Entity;
        var field = rule.Field;
        var parts = new List<ClearPart> { Data(path, criteria.Of(entity, field)) };
        if (rule.Comparison is SearchComparison.IsSet or SearchComparison.IsNotSet)
        {
            var set = rule.Comparison == SearchComparison.IsSet != negated;
            parts.Add(new ClearPart(" " + criteria.Of(entity, field, set ? SearchComparison.IsSet : SearchComparison.IsNotSet)));
            return parts;
        }

        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        if (!negated && field.IsOptional && comparison is { } positive && Negative.Contains(positive))
            parts.Add(new ClearPart(" " + texts["Set", criteria.Of(entity, field, SearchComparison.IsSet)]));
        else
            parts.Add(new ClearPart(" "));
        parts.AddRange(Compared(rule, comparison, entity, context));
        parts.AddRange(Undetermined(rule, negated, entity));
        return parts;
    }

    // What the absent data decides: the opposite of a comparison retains it (fonctionnel/recherche-avancee/comparaisons.md). What a
    // date known less precisely satisfies is never said, a reader seeing it (decision of the user, #763).
    private IEnumerable<ClearPart> Undetermined(CriteriaRule rule, bool negated, EntityKind entity) =>
        negated && rule.Field.IsOptional ? [new ClearPart(texts["Otherwise.Last", criteria.Of(entity, rule.Field, SearchComparison.IsNotSet)])] : [];

    // The comparison and its values, as the plan writes them: « contient « pirate » », « est l'une de Très bien, Bien », « est
    // comprise entre 1990 et 2010 »; for a variable condition, the value asked at the replay.
    private IEnumerable<ClearPart> Compared(CriteriaRule rule, SearchComparison? comparison, EntityKind entity, Context context)
    {
        var text = ComparisonText(entity, rule, comparison);
        if (rule.IsVariable && context.AskVariables)
        {
            return comparison is SearchComparison.IsOneOf or SearchComparison.IsNoneOf
                ? [new ClearPart(AmongAsked(text)), Asked(plural: true)]
                : [new ClearPart(text + " "), Asked(comparison is SearchComparison.Between or SearchComparison.NotBetween)];
        }

        var written = rule.Values.Select(v => Value(rule, v)).ToList();
        var joined = comparison is SearchComparison.Between or SearchComparison.NotBetween
            ? string.Join(texts["Word.And"], written.DefaultIfEmpty(Missing))
            : Values(written);
        return [new ClearPart($"{text} {joined}")];
    }

    // A comparison as the plan says it, agreed with its data, « exactement » for a text compared with its case and accents respected;
    // « ne commence pas par » for the opposite of « commence par », which no comparison of the screen says (Opposite).
    private string ComparisonText(EntityKind entity, CriteriaRule rule, SearchComparison? comparison)
    {
        var exact = rule.Field.Type == SearchDataType.Text && rule.MatchCaseAndAccents;
        if (comparison is { } known)
            return criteria.Of(entity, rule.Field, known, exact);

        return texts[exact ? "NotStartsWith.Exact" : "NotStartsWith"];
    }

    // The values joined as in the plan, a missing one said « … ».
    private string Values(List<string> written) => written.Count == 0 ? Missing : string.Join(texts["Values.Separator"], written);

    // « est l'un des », « n'est aucune des », before the values asked at the replay: the comparison agreed with its data, « de »
    // contracted with the article of « valeurs ».
    private string AmongAsked(string comparison) =>
        (comparison.EndsWith(" de", StringComparison.Ordinal) ? comparison[..^3] + texts["Among"] : comparison) + " ";

    // A value as the screen presents it: a text quoted, a date at its precision, a member by its name.
    private string Value(CriteriaRule rule, string value)
    {
        if (value.Length == 0)
            return Missing;
        return rule.Field.Type switch
        {
            SearchDataType.Text => texts["Quoted", value],
            SearchDataType.Date => DateOf(value),
            SearchDataType.Enumeration or SearchDataType.Boolean => criteria.Member(rule.Field, value),
            _ => value,
        };
    }

    // A date at its precision; a value that is not a whole date yet (a year 0, a month 13), which the search reports as a value
    // missing, is said missing (DateValue.Written).
    private string DateOf(string value)
    {
        var precision = DateValue.PrecisionOf(value);
        var written = DateValue.Written(value, precision);
        if (written.Length == 0)
            return Missing;
        var (year, month, _) = DateValue.Parts(written);
        var y = int.Parse(year, CultureInfo.InvariantCulture);
        return precision switch
        {
            SearchDatePrecision.Year => format.PartialDate(y, null),
            SearchDatePrecision.Month => format.PartialDate(y, int.Parse(month, CultureInfo.InvariantCulture)),
            _ => format.Date(DateOnly.ParseExact(written, "yyyy-MM-dd", CultureInfo.InvariantCulture)),
        };
    }

    // « Année d'édition est postérieure à la donnée Album › Date de première publication, à l'année, les deux étant renseignées »,
    // as the plan says it.
    private List<ClearPart> ComparedToData(CriteriaRule rule, CriteriaOperand other, bool negated, Subject subject, List<string> path)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        var compared = string.Join(Separator, criteria.Path(entity, other.Links).Append(criteria.Of(other.EntityAlong(other.Links).Entity, other.Field)));
        var parts = new List<ClearPart>
        {
            Data(path, criteria.Of(entity, rule.Field)),
            new($" {ComparisonText(entity, rule, comparison)} {texts["Other.Lead"]} "),
            new(compared, IsData: true),
        };
        var tail = new StringBuilder();
        // Two dates compared at the year or the month, as the plan says it.
        if (rule.Field.Type == SearchDataType.Date && rule.FinestPrecision != SearchDatePrecision.Year)
            tail.Append(texts["Mark.Separator"]).Append(texts[$"Precision.{rule.Precision}"]);
        var feminine = criteria.IsFeminine(entity, rule.Field);
        // The other data is absent with the record of an optional link that leads to it (the search reaches each linked record first).
        if (rule.Field.IsOptional || other.Field.IsOptional || other.Links.Any(link => link.IsOptional))
            tail.Append(texts[(negated ? "EitherNotSet" : "BothSet") + (feminine ? ".Feminine" : "")]);
        if (tail.Length > 0)
            parts.Add(new ClearPart(tail.ToString()));
        return parts;
    }

    // A condition on a link to a single record, as the plan says it: whether it is set, or the records it designates, its record
    // being absent satisfying the opposite of each.
    private List<ClearPart> Single(CriteriaLink link, bool negated, Subject subject, List<string> path, Context context)
    {
        var entity = subject.Entity;
        List<ClearPart> parts = [Data(path, criteria.Of(entity, link.Link))];
        if (link.Test is LinkTest.IsSet or LinkTest.IsNotSet)
            return [.. parts, new ClearPart(" " + criteria.Of(entity, link.Link, link.Test == LinkTest.IsSet != negated ? LinkTest.IsSet : LinkTest.IsNotSet, 0))];

        var oneOf = link.Test == LinkTest.IsOneOf != negated;
        var test = oneOf ? LinkTest.IsOneOf : LinkTest.IsNoneOf;
        // « n'est aucune de » requires the record, which only its opposite does not.
        parts.Add(new ClearPart(" " + (!oneOf && !negated && link.Link.IsOptional ? texts["Set", criteria.Of(entity, link.Link, LinkTest.IsSet, 0)] : "")));
        if (link.IsVariable && context.AskVariables)
        {
            parts.AddRange([new ClearPart(AmongAsked(criteria.Of(entity, link.Link, test, 2))), Asked(plural: true)]);
        }
        else
        {
            var labels = Quoted(link.Records.Select(context.Label));
            parts.Add(new ClearPart($"{criteria.Of(entity, link.Link, test, labels.Count)} {Values(labels)}"));
        }

        // The opposite of a designation retains a record without one, whichever it designates (fonctionnel/recherche-avancee/explication-en-clair.md).
        if (negated && link.Link.IsOptional)
            parts.Add(new ClearPart(texts["Otherwise.Last", criteria.Of(entity, link.Link, LinkTest.IsNotSet, 0)]));
        return parts;
    }

    // A condition on a link to several records: at least one, none, or a number of them, in the state its conditions say.
    private ClearLine Several(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var (quantity, pluralLinked) = Quantity(link, negated, subject, context);
        var parts = new List<ClearPart> { new(quantity) };
        if (link.Conditions is not { } conditions)
            return new ClearLine(parts, []);

        var (combination, lines) = Lines(conditions, false, new Subject(link.Target.Entity, pluralLinked), context);
        if (lines.Count == 0)
            return new ClearLine(parts, []);
        // A single condition goes on in the sentence, as ever: a designation of the linked records themselves (« ont au moins un genre
        // qui est « Science-fiction » »), any other one in the words of the plan (« ont au moins une édition dont Année d'édition est
        // égale à 2000 »).
        if (lines is [{ Lines.Count: 0 } only])
        {
            return conditions.Children is [CriteriaRule { Field.Type: SearchDataType.Record } designation]
                ? new ClearLine([.. parts, new ClearPart(" "), .. Designated(designation, Carried(conditions.Mode, false).ChildrenNegated, new Subject(link.Target.Entity, pluralLinked), context)], [])
                : new ClearLine([.. parts, new ClearPart(texts["Whose"]), .. only.Sentence], []);
        }
        parts.Add(new ClearPart(" " + Fulfils(combination, new Subject(link.Target.Entity, pluralLinked))));
        return new ClearLine(parts, lines);
    }

    // « qui ont au moins une édition », « qui n'ont aucun genre », « qui ont au moins 2 genres »; whether the linked records are then
    // said several (a number of them) or one (at least one, none).
    private (string Quantity, bool PluralLinked) Quantity(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var one = criteria.One(entity, link.Link);
        var number = Number(subject);
        if (link.Counts.Count > 0)
        {
            // The opposite of « l'un ou l'autre » of the numbers, each the opposite number, a number of linked records being always known.
            var several = Lowered(criteria.Of(entity, link.Link));
            var counts = link.Counts.Select(count => Counted(count, negated, one, several, context));
            return (texts[$"Has.{number}", string.Join(texts[negated ? "Word.And" : "Word.Or"], counts)], true);
        }

        var feminine = criteria.IsFeminine(entity, link.Link);
        if (negated)
            return (texts[$"HasNone.{number}", texts[feminine ? "None.Feminine" : "None", one]], false);
        return (texts[$"Has.{number}", texts[feminine ? "AtLeastOne.Feminine" : "AtLeastOne", one]], false);
    }

    // « au moins 3 visuels », « exactement 1 édition », « entre 2 et 4 genres »; the number asked at the replay for a variable one.
    private string Counted(LinkCount count, bool negated, string one, string several, Context context)
    {
        // A number of linked records being always known, the opposite of each comparison of numbers is one of them.
        var comparison = negated ? Opposite(count.Comparison)!.Value : count.Comparison;
        var asked = count.IsVariable && context.AskVariables;
        var numbers = count.Values.Select(value => CountValue(value, asked)).ToList();
        var noun = numbers is ["1"] ? one : several;
        return comparison switch
        {
            SearchComparison.Between or SearchComparison.NotBetween => texts[$"Count.{comparison}", numbers[0], numbers.ElementAtOrDefault(1) ?? Missing, several],
            SearchComparison.NotEqualTo => texts["Count.NotEqualTo", numbers[0], Partitive(several)],
            _ => texts[$"Count.{comparison}", numbers[0], noun],
        };
    }

    private string CountValue(string value, bool asked)
    {
        if (asked)
            return texts["Asked"];
        return value.Length == 0 ? Missing : value;
    }

    private ClearPart Asked(bool plural) => new(texts[plural ? "Asked.Plural" : "Asked"], IsAsked: true);

    // The exact opposite of a comparison: what the data does not satisfy, among the data known; null for « ne commence pas par », which
    // no comparison of the screen says. « est renseigné » and its opposite are said before any comparison (Criterion).
    private static SearchComparison? Opposite(SearchComparison comparison) => comparison switch
    {
        SearchComparison.Contains => SearchComparison.DoesNotContain,
        SearchComparison.DoesNotContain => SearchComparison.Contains,
        SearchComparison.EqualTo => SearchComparison.NotEqualTo,
        SearchComparison.NotEqualTo => SearchComparison.EqualTo,
        SearchComparison.LessThan => SearchComparison.GreaterThanOrEqualTo,
        SearchComparison.GreaterThanOrEqualTo => SearchComparison.LessThan,
        SearchComparison.LessThanOrEqualTo => SearchComparison.GreaterThan,
        SearchComparison.GreaterThan => SearchComparison.LessThanOrEqualTo,
        SearchComparison.Between => SearchComparison.NotBetween,
        SearchComparison.NotBetween => SearchComparison.Between,
        SearchComparison.Is => SearchComparison.IsNot,
        SearchComparison.IsNot => SearchComparison.Is,
        SearchComparison.IsOneOf => SearchComparison.IsNoneOf,
        SearchComparison.IsNoneOf => SearchComparison.IsOneOf,
        _ => null,
    };

    // « de série », « d'éditeur ».
    private string Partitive(string name)
    {
        var lowered = Lowered(name);
        return (StartsWithVowel(lowered) ? texts["Partitive.Elided"] : texts["Partitive"]) + lowered;
    }

    // « A, B ou C ».
    private string Or(List<string> items)
    {
        if (items.Count == 0)
            return Missing;
        if (items.Count == 1)
            return items[0];
        return string.Join(", ", items.GetRange(0, items.Count - 1)) + texts["Word.Or"] + items[^1];
    }

    // « A ni B ».
    private string Neither(List<string> items) => string.Join(texts["Word.Neither"], items);

    // The last leaf of the explanation ends it, every other one ends its part of the sentence, a line that heads others ends by its colon.
    // Their punctuation is a text of the language, its spacing with it (« ; » after a narrow no-break space in French).
    private List<ClearLine> Punctuated(IReadOnlyList<ClearLine> lines, bool last)
    {
        var punctuated = new List<ClearLine>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var isLast = last && index == lines.Count - 1;
            if (line.Lines.Count > 0)
                punctuated.Add(line with { Lines = Punctuated(line.Lines, isLast) });
            else
                punctuated.Add(line with { Sentence = [.. line.Sentence, new ClearPart(texts[isLast ? "End.Last" : "End.Part"])] });
        }

        return punctuated;
    }

    private static bool StartsWithVowel(string text) =>
        text.Length > 0 && "aeiouy".Contains(RemoveDiacritics(char.ToLowerInvariant(text[0])), StringComparison.Ordinal);

    private static char RemoveDiacritics(char letter) =>
        letter.ToString().Normalize(NormalizationForm.FormD)[0];

    // « titre » from « Titre », « ISBN » kept as it is.
    private static string Lowered(string name) =>
        name.Length > 1 && char.IsUpper(name[1]) ? name : CultureInfo.CurrentCulture.TextInfo.ToLower(name[0]) + name[1..];
}
