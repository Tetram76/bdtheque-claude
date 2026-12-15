using System.Globalization;
using System.Text;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// Says in plain words what criteria retain (fonctionnel/recherche-avancee/explication-en-clair.md): a sentence per condition, in the
/// order of the screen and in the words of the plan (decision of the user, #768), those of a group set in under the sentence that
/// heads it. It says exactly what the search retains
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

        return new ClearExplanation(texts["Lead", plural], lines);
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
        CriteriaVariables.Mark(root, variables);
        var labels = await DesignationLabels.OfAsync(api, records, entity, root);
        return Explain(root, entity, id => labels.GetValueOrDefault(id) ?? id.ToString(), askVariables);
    }

    // What the conditions of a line are about, and whether they are several (« ont »), or one (« a »).
    private sealed record Subject(EntityKind Entity, bool Plural);

    private sealed record Context(Func<Guid, string> Label, bool AskVariables);

    private static string Number(Subject subject) => subject.Plural ? PluralKey : OneKey;

    private string Missing => texts["Missing"];

    private string Separator => texts["Path.Separator"];

    // The lines of a group, its « aucune » or its being said by its opposite carried down to its conditions, which are then combined
    // by « toutes » or « au moins une » only; a nested group of the same combination, or of a single line, said among them. Each line
    // after the first begins with the conjunction of its combination, « et » or « ou », as in the plan.
    private (SearchOperator Combination, List<ClearLine> Lines) Lines(CriteriaGroup group, bool negated, Subject subject, Context context)
    {
        var (combination, childrenNegated) = (group.Mode, negated) switch
        {
            (GroupMode.All, false) => (SearchOperator.And, false),
            (GroupMode.All, true) => (SearchOperator.Or, true),
            (GroupMode.Any, false) => (SearchOperator.Or, false),
            (GroupMode.Any, true) => (SearchOperator.And, true),
            (_, false) => (SearchOperator.And, true),
            _ => (SearchOperator.Or, false),
        };
        var lines = new List<ClearLine>();
        foreach (var child in group.Children)
        {
            if (child is CriteriaGroup nested)
            {
                var (nestedCombination, nestedLines) = Lines(nested, childrenNegated, subject, context);
                if (nestedCombination == combination || nestedLines.Count == 1)
                    lines.AddRange(nestedLines.Select(line => line with { Sentence = [.. line.Sentence.SkipWhile(part => part.IsJoin)] }));
                else if (nestedLines.Count > 0)
                    lines.Add(new ClearLine([new ClearPart(texts[$"Group.{nestedCombination}"])], nestedLines));
            }
            else
            {
                lines.Add(Line((CriteriaCondition)child, childrenNegated, subject, context));
            }
        }

        string join = texts[combination == SearchOperator.And ? "Join.And" : "Join.Or"];
        return (combination, [.. lines.Select((line, index) => index == 0 ? line : line with { Sentence = [new ClearPart(join, IsJoin: true), .. line.Sentence] })]);
    }

    // A condition, its data by its path, as the plan says it (« Série › Statut est Terminée »); under its opposite, each optional
    // record of its path being absent satisfies it, said first (« Série n'est pas renseignée, ou … »).
    private ClearLine Line(CriteriaCondition condition, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var absent = new List<ClearPart>();
        for (var step = 0; step < condition.Path.Count; step++)
        {
            var link = condition.Path[step];
            if (link.IsOptional && negated)
            {
                var from = step == 0 ? subject.Entity : condition.Path[step - 1].Target;
                absent.Add(new ClearPart(string.Join(Separator, criteria.Path(subject.Entity, condition.Path.Take(step + 1))), IsData: true));
                absent.Add(new ClearPart(texts["OrAbsent", criteria.Of(from, link, LinkTest.IsNotSet, 0)]));
            }

            entity = link.Target;
        }

        var path = criteria.Path(subject.Entity, condition.Path).ToList();
        var leaf = new Subject(entity, subject.Plural);
        var line = condition switch
        {
            CriteriaRule { Field.Type: SearchDataType.Record } rule => new ClearLine(Designated(rule, negated, leaf, path, context), []),
            CriteriaRule { Other: { } other } rule => new ClearLine(ComparedToData(rule, other, negated, leaf, path), []),
            CriteriaRule rule => new ClearLine(Criterion(rule, negated, leaf, path, context), []),
            CriteriaLink { IsMultiple: true } link => Several(link, negated, leaf, path, context),
            // A condition is a criterion or a link.
            _ => new ClearLine(Single((CriteriaLink)condition, negated, leaf, path, context), []),
        };
        return absent.Count == 0 ? line : line with { Sentence = [.. absent, .. line.Sentence] };
    }

    // The data of a condition by its path, in bold as in the plan.
    private ClearPart Data(IEnumerable<string> path, string name) => new(string.Join(Separator, path.Append(name)), IsData: true);

    // « Album (la fiche elle-même) est l'un de Les Pirates, … », « n'est aucun de … »: the record itself, which always exists.
    private List<ClearPart> Designated(CriteriaRule rule, bool negated, Subject subject, List<string> path, Context context)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison)!.Value : rule.Comparison;
        List<ClearPart> parts = [Data(path, criteria.Of(entity, rule.Field))];
        if (rule.IsVariable && context.AskVariables)
            return [.. parts, new ClearPart(" " + AmongAsked(criteria.Of(entity, comparison is SearchComparison.Is or SearchComparison.IsOneOf ? SearchComparison.IsOneOf : SearchComparison.IsNoneOf, 2))), Asked(plural: true)];

        var labels = rule.Values.Select(v => Guid.TryParse(v, out var id) ? context.Label(id) : v).ToList();
        return [.. parts, new ClearPart($" {criteria.Of(entity, comparison, labels.Count)} {Values(labels)}")];
    }

    // « Titre contient exactement « pirate » », with what the absent data decides.
    private List<ClearPart> Criterion(CriteriaRule rule, bool negated, Subject subject, List<string> path, Context context)
    {
        var entity = subject.Entity;
        var field = rule.Field;
        List<ClearPart> parts = [Data(path, criteria.Of(entity, field))];
        if (rule.Comparison is SearchComparison.IsSet or SearchComparison.IsNotSet)
        {
            var set = rule.Comparison == SearchComparison.IsSet != negated;
            parts.Add(new ClearPart(" " + criteria.Of(entity, field, set ? SearchComparison.IsSet : SearchComparison.IsNotSet)));
            return parts;
        }

        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        // A negative comparison requires the data set (« Appréciation est renseignée et n'est pas Moyen »).
        if (!negated && field.IsOptional && comparison is { } positive && Negative.Contains(positive))
            parts.Add(new ClearPart(" " + texts["Set", criteria.Of(entity, field, SearchComparison.IsSet)]));
        else
            parts.Add(new ClearPart(" "));
        parts.AddRange(Compared(rule, comparison, entity, context));
        // The opposite of a comparison retains the absent data (fonctionnel/recherche-avancee/comparaisons.md). What a date known
        // less precisely satisfies is never said, a reader seeing it (decision of the user, #763).
        if (negated && field.IsOptional)
            parts.Add(new ClearPart(texts["Otherwise.Last", criteria.Of(entity, field, SearchComparison.IsNotSet)]));
        return parts;
    }

    // The comparison and its values, as the plan writes them: « contient « pirate » », « est l'une de Très bien, Bien », « est comprise
    // entre 1990 et 2010 »; for a variable condition, the value asked at the replay.
    private IEnumerable<ClearPart> Compared(CriteriaRule rule, SearchComparison? comparison, EntityKind entity, Context context)
    {
        var text = ComparisonText(entity, rule, comparison);
        if (rule.IsVariable && context.AskVariables)
        {
            return comparison switch
            {
                SearchComparison.IsOneOf or SearchComparison.IsNoneOf => [new ClearPart(AmongAsked(text)), Asked(plural: true)],
                _ => [new ClearPart(text + " "), Asked(comparison is SearchComparison.Between or SearchComparison.NotBetween)],
            };
        }

        var written = rule.Values.Select(v => Value(rule, v)).ToList();
        var values = comparison is SearchComparison.Between or SearchComparison.NotBetween
            ? string.Join(texts["Word.And"], written.DefaultIfEmpty(Missing))
            : Values(written);
        return [new ClearPart($"{text} {values}")];
    }

    // A comparison as the plan says it, agreed with its data, « exactement » for a text compared with its case and accents respected;
    // « ne commence pas par » for the opposite of « commence par », which no comparison of the screen says (Opposite).
    private string ComparisonText(EntityKind entity, CriteriaRule rule, SearchComparison? comparison)
    {
        var exact = rule.Field.Type == SearchDataType.Text && rule.MatchCaseAndAccents;
        return comparison is { } known ? criteria.Of(entity, rule.Field, known, exact) : texts[exact ? "NotStartsWith.Exact" : "NotStartsWith"];
    }

    // The values joined as in the plan, a missing one said « … ».
    private string Values(List<string> values) => values.Count == 0 ? Missing : string.Join(texts["Values.Separator"], values);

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

    // « Année d'édition est postérieure à la donnée Album › Date de première publication, à l'année, les deux étant renseignées ».
    private List<ClearPart> ComparedToData(CriteriaRule rule, CriteriaOperand other, bool negated, Subject subject, List<string> path)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        var compared = string.Join(Separator, criteria.Path(entity, other.Links).Append(criteria.Of(other.EntityAlong(other.Links).Entity, other.Field)));
        var text = new StringBuilder($" {ComparisonText(entity, rule, comparison)} {texts["Other.Lead"]} ");
        var parts = new List<ClearPart> { Data(path, criteria.Of(entity, rule.Field)), new(text.ToString()), new(compared, IsData: true) };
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
            parts.AddRange([new ClearPart(AmongAsked(criteria.Of(entity, link.Link, test, 2))), Asked(plural: true)]);
        else
        {
            var labels = link.Records.Select(context.Label).ToList();
            parts.Add(new ClearPart($"{criteria.Of(entity, link.Link, test, labels.Count)} {Values(labels)}"));
        }

        if (negated && !oneOf && link.Link.IsOptional)
            parts.Add(new ClearPart(texts["Otherwise.Last", criteria.Of(entity, link.Link, LinkTest.IsNotSet, 0)]));
        return parts;
    }

    // A condition on a link to several records, as the head of its block in the plan: « ont au moins une édition qui remplit toutes
    // les conditions suivantes : », its conditions set in; « n'ont aucune édition » under its opposite.
    private ClearLine Several(CriteriaLink link, bool negated, Subject subject, List<string> path, Context context)
    {
        var (quantity, pluralLinked) = Quantity(link, negated, subject, context);
        var lead = path.Count > 0 ? string.Join(Separator, path) + Separator : "";
        var parts = new List<ClearPart> { new(lead + quantity) };
        if (link.Conditions is not { } conditions)
            return new ClearLine(parts, []);

        var (combination, lines) = Lines(conditions, false, new Subject(link.Target.Entity, pluralLinked), context);
        if (lines.Count == 0)
            return new ClearLine(parts, []);
        parts.Add(new ClearPart(" " + texts[$"Fulfils.{combination}.{(pluralLinked ? PluralKey : OneKey)}"]));
        return new ClearLine(parts, lines);
    }

    // « ont au moins une édition », « n'ont aucun genre », « ont au moins 2 genres »; whether the linked records are then said several
    // (a number of them) or one (at least one, none).
    private (string Quantity, bool PluralLinked) Quantity(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var one = criteria.One(entity, link.Link);
        var number = link.Path.Count > 0 ? OneKey : Number(subject);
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

    // « est l'un des », « n'est aucune des », before the values asked at the replay: the comparison agreed with its data, « de »
    // contracted with the article of « valeurs ».
    private string AmongAsked(string comparison) =>
        (comparison.EndsWith(" de", StringComparison.Ordinal) ? comparison[..^3] + texts["Among"] : comparison) + " ";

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

    private static bool StartsWithVowel(string text) =>
        text.Length > 0 && "aeiouy".Contains(RemoveDiacritics(char.ToLowerInvariant(text[0])), StringComparison.Ordinal);

    private static char RemoveDiacritics(char letter) =>
        letter.ToString().Normalize(NormalizationForm.FormD)[0];

    // « titre » from « Titre », « ISBN » kept as it is.
    private static string Lowered(string name) =>
        name.Length > 1 && char.IsUpper(name[1]) ? name : CultureInfo.CurrentCulture.TextInfo.ToLower(name[0]) + name[1..];
}
