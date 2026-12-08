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
        var joined = lines.Select((line, index) => index == 0 ? line
            : line with { Sentence = [new ClearPart(texts[combination == SearchOperator.And ? "Join.And" : "Join.Or"]), .. line.Sentence] }).ToList();
        return new ClearExplanation(texts["Lead", plural], Punctuated(joined, last: true));
    }

    /// <summary>
    /// The explanation of saved criteria, where no screen built them: read as the screen builds them, from the schema of the search,
    /// the records they designate labelled as the screen labels them.
    /// </summary>
    /// <exception cref="Api.ApiProblemException">The API could not answer.</exception>
    public async Task<ClearExplanation> ExplainAsync(
        Api.ApiClient api, RecordLabels records, EntityKind entity, SearchCondition? saved, IReadOnlyList<string>? variables, bool askVariables)
    {
        var schema = await api.GetAsync<SearchSchema>("/catalog/search/schema");
        var root = CriteriaGroup.From(saved, schema, entity, variables);
        CriteriaVariables.Mark(root, variables);
        var labels = await DesignationLabels.OfAsync(api, records, entity, root);
        return Explain(root, entity, id => labels.GetValueOrDefault(id) ?? id.ToString(), askVariables);
    }

    // What the conditions of a line are about, and whether they are several (« qui ont »), or one (« qui a »).
    private sealed record Subject(EntityKind Entity, bool Plural);

    private sealed record Context(Func<Guid, string> Label, bool AskVariables);

    // The lines of a group, its « aucune » or its being said by its opposite carried down to its conditions, which are then combined
    // by « toutes » or « au moins une » only; a nested group of the same combination, or of a single line, said among them.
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
                    lines.AddRange(nestedLines);
                else if (nestedLines.Count > 0)
                    lines.Add(new ClearLine([new ClearPart(Fulfils(nestedCombination, subject))], nestedLines));
            }
            else
            {
                lines.Add(Line(child, childrenNegated, subject, context));
            }
        }

        return (combination, lines);
    }

    // « qui remplissent toutes ces conditions : », « qui remplit au moins l'une de ces conditions : ».
    private string Fulfils(SearchOperator combination, Subject subject) =>
        texts[$"Fulfils.{combination}.{(subject.Plural ? "Plural" : "One")}"];

    private ClearLine Line(CriteriaNode node, bool negated, Subject subject, Context context) => node switch
    {
        CriteriaRule { Field.Type: SearchDataType.Record } rule => new ClearLine(Designated(rule, negated, subject, context), []),
        CriteriaRule { Other: { } other } rule => new ClearLine(Compared(rule, other, negated, subject), []),
        CriteriaRule rule => new ClearLine(Criterion(rule, negated, subject, context), []),
        CriteriaLink { IsMultiple: true } link => Several(link, negated, subject, context),
        CriteriaLink link => Single(link, negated, subject, context),
        _ => throw new ArgumentOutOfRangeException(nameof(node), node, "A condition is a criterion or a link."),
    };

    // « qui sont Les Pirates ou … », « qui ne sont ni … ni … »: the record itself, which always exists.
    private List<ClearPart> Designated(CriteriaRule rule, bool negated, Subject subject, Context context)
    {
        var oneOf = rule.Comparison == SearchComparison.IsOneOf != negated;
        var number = subject.Plural ? "Plural" : "One";
        if (rule.IsVariable && context.AskVariables)
            return [new ClearPart(texts[$"Record.{(oneOf ? "Among" : "NotAmong")}.{number}"]), Asked(plural: true)];

        var labels = rule.Values.Select(v => Guid.TryParse(v, out var id) ? context.Label(id) : v).ToList();
        var key = (oneOf, labels.Count) switch
        {
            (true, _) => "Is",
            (false, 1) => "IsNot",
            _ => "Neither",
        };
        return [new ClearPart(texts[$"Record.{key}.{number}", oneOf ? Or(labels) : Neither(labels)])];
    }

    // « dont le titre contient « pirate » », with what the absent data and the precision of a date decide.
    private List<ClearPart> Criterion(CriteriaRule rule, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var field = rule.Field;
        var parts = new List<ClearPart> { new(texts["Whose", Named(entity, field)]) };
        if (rule.Comparison is SearchComparison.IsSet or SearchComparison.IsNotSet)
        {
            var set = rule.Comparison == SearchComparison.IsSet != negated;
            parts.Add(new ClearPart(criteria.Of(entity, field, set ? SearchComparison.IsSet : SearchComparison.IsNotSet)));
            return parts;
        }

        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        var optional = field.IsOptional;
        // A date known to the year only satisfies no comparison to the month (fonctionnel/recherche-avancee/comparaisons.md).
        var imprecise = field is { Type: SearchDataType.Date, DatePrecision: SearchDatePrecision.Month } && rule.Precision == SearchDatePrecision.Month;
        if (!negated && optional && comparison is { } positive && Negative.Contains(positive))
            parts.Add(new ClearPart(texts["Set", criteria.Of(entity, field, SearchComparison.IsSet)]));
        parts.AddRange(Compared(rule, comparison, entity, context));
        if (rule.Field.Type == SearchDataType.Text && rule.MatchCaseAndAccents)
            parts.Add(new ClearPart(texts["MatchCaseAndAccents"]));

        var feminine = criteria.IsFeminine(entity, field);
        if (!negated)
        {
            if (imprecise)
                parts.Add(new ClearPart(texts[feminine ? "Precise.Feminine" : "Precise"]));
            return parts;
        }

        // What the criterion does not establish: also a date known less precisely, and the data absent.
        List<string> otherwise = [];
        if (imprecise)
            otherwise.Add(texts[feminine ? "Imprecise.Feminine" : "Imprecise"]);
        if (optional)
            otherwise.Add(criteria.Of(entity, field, SearchComparison.IsNotSet));
        for (var index = 0; index < otherwise.Count; index++)
            parts.Add(new ClearPart(index == otherwise.Count - 1 ? texts["Otherwise.Last", otherwise[index]] : texts["Otherwise", otherwise[index]]));
        return parts;
    }

    // The comparison and its values: « contient « pirate » », « est Très bien ou Bien », « n'est ni … ni … », « est comprise entre
    // 1990 et 2010 »; for a variable condition, the value asked at the replay.
    private IEnumerable<ClearPart> Compared(CriteriaRule rule, SearchComparison? comparison, EntityKind entity, Context context)
    {
        if (rule.IsVariable && context.AskVariables)
        {
            return comparison switch
            {
                SearchComparison.IsOneOf => [new ClearPart(texts["Asked.OneOf"]), Asked(plural: true)],
                SearchComparison.IsNoneOf => [new ClearPart(texts["Asked.NoneOf"]), Asked(plural: true)],
                _ => [new ClearPart(ComparisonText(entity, rule.Field, comparison) + " "), Asked(comparison is SearchComparison.Between or SearchComparison.NotBetween)],
            };
        }

        var written = rule.Values.Select(v => Value(rule, v)).ToList();
        var text = (comparison, written.Count) switch
        {
            (SearchComparison.IsOneOf, _) => $"{criteria.Of(entity, rule.Field, SearchComparison.Is)} {Or(written)}",
            (SearchComparison.IsNoneOf, > 1) => texts["Neither", Neither(written)],
            (SearchComparison.IsNoneOf, _) => $"{criteria.Of(entity, rule.Field, SearchComparison.IsNot)} {Or(written)}",
            (SearchComparison.Between or SearchComparison.NotBetween, _) =>
                $"{ComparisonText(entity, rule.Field, comparison)} {string.Join(texts["Word.And"], written.DefaultIfEmpty(texts["Missing"]))}",
            // An equality reads as what the data is (« dont l'année d'édition est 2000 », « n'est pas mars 2020 »).
            (SearchComparison.EqualTo or SearchComparison.NotEqualTo, _) =>
                $"{criteria.Of(entity, rule.Field, comparison == SearchComparison.EqualTo ? SearchComparison.Is : SearchComparison.IsNot)} {written.FirstOrDefault() ?? texts["Missing"]}",
            _ => $"{ComparisonText(entity, rule.Field, comparison)} {written.FirstOrDefault() ?? texts["Missing"]}",
        };
        return [new ClearPart(text)];
    }

    // A comparison agreed with its data; « ne commence pas par » for the opposite of « commence par », which no comparison of the
    // screen says (Opposite).
    private string ComparisonText(EntityKind entity, SearchFieldDescription field, SearchComparison? comparison) =>
        comparison is { } known ? criteria.Of(entity, field, known) : texts["NotStartsWith"];

    // A value as the screen presents it: a text quoted, a date at its precision, a member by its name.
    private string Value(CriteriaRule rule, string value)
    {
        if (value.Length == 0)
            return texts["Missing"];
        return rule.Field.Type switch
        {
            SearchDataType.Text => texts["Quoted", value],
            SearchDataType.Date => DateOf(value),
            SearchDataType.Enumeration or SearchDataType.Boolean => criteria.Member(rule.Field, value),
            _ => value,
        };
    }

    private string DateOf(string value)
    {
        var (year, month, day) = DateValue.Parts(value);
        if (!int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y))
            return value;
        if (!int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out var m))
            return format.PartialDate(y, null);
        return int.TryParse(day, NumberStyles.None, CultureInfo.InvariantCulture, out var d) && DateValue.Written(value, SearchDatePrecision.Day).Length > 0
            ? format.Date(new DateOnly(y, m, d))
            : format.PartialDate(y, m);
    }

    // « dont l'année d'édition est postérieure à la date de première publication de son album (à l'année), les deux étant renseignées ».
    private List<ClearPart> Compared(CriteriaRule rule, CriteriaOperand other, bool negated, Subject subject)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        var otherEntity = other.EntityAt(other.Links.Count).Entity;
        var compared = other.Links.Count == 0
            ? Possessed(criteria.Of(otherEntity, other.Field), criteria.IsFeminine(otherEntity, other.Field), subject)
            : Named(otherEntity, other.Field);
        for (var step = other.Links.Count - 1; step >= 0; step--)
        {
            var link = other.Links[step];
            var from = other.EntityAt(step).Entity;
            compared += step == 0
                ? " " + texts["Of", Possessed(criteria.Of(from, link), criteria.IsFeminine(from, link), subject)]
                : " " + Contracted(texts["Word.Of"], Definite(criteria.Of(from, link), criteria.IsFeminine(from, link)));
        }

        // Two dates compared at the year or the month: « l'année de la date de première publication ».
        if (rule.Field.Type == SearchDataType.Date && rule.Precision != SearchDatePrecision.Day)
            compared = texts[$"Precision.{rule.Precision}"] + compared;
        var text = texts["Whose", Named(entity, rule.Field)] + Contracted(ComparisonText(entity, rule.Field, comparison), compared);
        if (rule.Field.Type == SearchDataType.Text && rule.MatchCaseAndAccents)
            text += texts["MatchCaseAndAccents"];
        var feminine = criteria.IsFeminine(entity, rule.Field);
        if (rule.Field.IsOptional || other.Field.IsOptional)
            text += texts[(negated ? "EitherNotSet" : "BothSet") + (feminine ? ".Feminine" : "")];
        return [new ClearPart(text)];
    }

    // A condition on a link to a single record: whether it is set, the records it designates, or the block of its conditions, its
    // record being absent satisfying the opposite of each.
    private ClearLine Single(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var name = criteria.Of(entity, link.Link);
        var feminine = criteria.IsFeminine(entity, link.Link);
        var number = subject.Plural ? "Plural" : "One";
        var has = texts[$"Has.{number}", Indefinite(name, feminine)];
        var hasNot = texts[$"HasNot.{number}", Partitive(name)];
        var optional = link.Link.IsOptional;
        // When the record is absent, the opposite of a condition on it holds.
        var orAbsent = negated && optional ? texts["OrAbsent", hasNot] : "";
        var whose = texts["Whose", Definite(name, feminine)];

        switch (link.Test)
        {
            case LinkTest.IsSet or LinkTest.IsNotSet:
                return new ClearLine([new ClearPart(link.Test == LinkTest.IsSet != negated ? has : hasNot)], []);
            case LinkTest.IsOneOf or LinkTest.IsNoneOf:
            {
                var oneOf = link.Test == LinkTest.IsOneOf != negated;
                var parts = new List<ClearPart>();
                if (orAbsent.Length > 0)
                    parts.Add(new ClearPart(orAbsent));
                parts.Add(new ClearPart(whose));
                // « n'est aucune de » requires the record, which only its opposite does not.
                if (!oneOf && !negated && optional)
                    parts.Add(new ClearPart(texts["Set", criteria.Of(entity, link.Link, LinkTest.IsSet, 0)]));
                if (link.IsVariable && context.AskVariables)
                {
                    parts.Add(new ClearPart(texts[oneOf ? "Asked.OneOf" : "Asked.NoneOf"]));
                    parts.Add(Asked(plural: true));
                    return new ClearLine(parts, []);
                }

                var labels = link.Records.Select(context.Label).ToList();
                parts.Add(new ClearPart(oneOf
                    ? $"{criteria.Of(entity, link.Link, LinkTest.IsOneOf, 1)} {Or(labels)}"
                    : labels.Count > 1 ? texts["Neither", Neither(labels)] : $"{criteria.Of(entity, link.Link, LinkTest.IsNoneOf, 1)} {Or(labels)}"));
                return new ClearLine(parts, []);
            }

            default:
            {
                var (combination, lines) = Lines(link.Block, negated, new Subject(link.Target.Entity, Plural: false), context);
                // A block without condition, satisfied by whatever linked record: that there is one.
                if (lines.Count == 0)
                    return new ClearLine([new ClearPart(negated ? hasNot : has)], []);
                var fulfils = lines.Count == 1 ? texts["Block.This"] : texts[$"Block.{combination}"];
                List<ClearPart> head = orAbsent.Length > 0 ? [new ClearPart(orAbsent), new ClearPart(whose + fulfils)] : [new ClearPart(whose + fulfils)];
                return new ClearLine(head, lines);
            }
        }
    }

    // A condition on a link to several records: at least one, none, or a number of them, in the state its conditions say.
    private ClearLine Several(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var feminine = criteria.IsFeminine(entity, link.Link);
        var one = texts[$"One.{entity}.{link.Link.Key}"] is { ResourceNotFound: false } singular ? singular.Value : Lowered(criteria.Entity(link.Target.Entity));
        var several = Lowered(criteria.Of(entity, link.Link));
        var number = subject.Plural ? "Plural" : "One";

        string quantity;
        bool pluralLinked;
        if (link.Counts.Count == 0)
        {
            quantity = negated
                ? texts[$"HasNone.{number}", texts[feminine ? "None.Feminine" : "None", one]]
                : texts[$"Has.{number}", texts[feminine ? "AtLeastOne.Feminine" : "AtLeastOne", one]];
            pluralLinked = false;
        }
        else
        {
            // The opposite of « l'un ou l'autre » of the numbers, each the opposite number, a number of linked records being always known.
            var counts = link.Counts.Select(count => Counted(count, negated, one, several, link, context));
            quantity = texts[$"Has.{number}", string.Join(texts[negated ? "Word.And" : "Word.Or"], counts)];
            pluralLinked = true;
        }

        var parts = new List<ClearPart> { new(quantity) };
        if (link.Conditions is not { } conditions)
            return new ClearLine(parts, []);

        var (combination, lines) = Lines(conditions, false, new Subject(link.Target.Entity, pluralLinked), context);
        if (lines.Count == 0)
            return new ClearLine(parts, []);
        if (lines is [{ Lines.Count: 0 } only])
            return new ClearLine([.. parts, new ClearPart(" "), .. only.Sentence], []);
        parts.Add(new ClearPart(" " + Fulfils(combination, new Subject(link.Target.Entity, pluralLinked))));
        return new ClearLine(parts, lines);
    }

    // « au moins 3 visuels », « exactement 1 édition », « entre 2 et 4 genres »; the number asked at the replay for a variable one.
    private string Counted(LinkCount count, bool negated, string one, string several, CriteriaLink link, Context context)
    {
        // A number of linked records being always known, the opposite of each comparison of numbers is one of them.
        var comparison = negated ? Opposite(count.Comparison)!.Value : count.Comparison;
        var asked = count.IsVariable && context.AskVariables;
        var numbers = count.Values.Select(v => asked ? texts["Asked"].Value : v.Length == 0 ? texts["Missing"].Value : v).ToList();
        var noun = numbers is ["1"] ? one : several;
        return comparison switch
        {
            SearchComparison.Between or SearchComparison.NotBetween => texts[$"Count.{comparison}", numbers[0], numbers.ElementAtOrDefault(1) ?? texts["Missing"], several],
            SearchComparison.NotEqualTo => texts["Count.NotEqualTo", numbers[0], Partitive(several)],
            _ => texts[$"Count.{comparison}", numbers[0], noun],
        };
    }

    private ClearPart Asked(bool plural) => new(texts[plural ? "Asked.Plural" : "Asked"], IsAsked: true);

    // The exact opposite of a comparison: what the data does not satisfy, among the data known; null for « ne commence pas par », which
    // no comparison of the screen says.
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
        SearchComparison.IsSet => SearchComparison.IsNotSet,
        SearchComparison.IsNotSet => SearchComparison.IsSet,
        _ => null,
    };

    // A data, with its article (« le titre », « l'appréciation »); quoted where its name is no noun in the singular (« « Hors-série » »,
    // « « Notes personnelles » »), which no article would agree with.
    private string Named(EntityKind entity, SearchFieldDescription field)
    {
        var name = criteria.Of(entity, field);
        return field.Type == SearchDataType.Boolean || !texts[$"Plural.{entity}.{field.Key}"].ResourceNotFound
            ? texts["Quoted", name]
            : Definite(name, criteria.IsFeminine(entity, field));
    }

    private string Definite(string name, bool feminine)
    {
        var lowered = Lowered(name);
        return StartsWithVowel(lowered) ? texts["Article.Elided"] + lowered : texts[feminine ? "Article.Feminine" : "Article"] + lowered;
    }

    private string Indefinite(string name, bool feminine) => texts[feminine ? "Indefinite.Feminine" : "Indefinite"] + Lowered(name);

    // « de série », « d'éditeur ».
    private string Partitive(string name)
    {
        var lowered = Lowered(name);
        return (StartsWithVowel(lowered) ? texts["Partitive.Elided"] : texts["Partitive"]) + lowered;
    }

    // « leur album », « son édition », « sa série ».
    private string Possessed(string name, bool feminine, Subject subject)
    {
        var lowered = Lowered(name);
        var key = subject.Plural ? "Possessive.Plural" : feminine && !StartsWithVowel(lowered) ? "Possessive.Feminine" : "Possessive";
        return texts[key] + lowered;
    }

    // « à » or « de » before « le » or « les », contracted (« égal au tome », « du tome »).
    private string Contracted(string lead, string phrase)
    {
        foreach (var (word, article) in new[] { ("à", "le "), ("à", "les "), ("de", "le "), ("de", "les ") })
        {
            if (lead.EndsWith(" " + word, StringComparison.Ordinal) && phrase.StartsWith(article, StringComparison.Ordinal))
                return $"{lead[..^word.Length]}{texts[$"Contracted.{word}.{article.Trim()}"]} {phrase[article.Length..]}";
        }

        return $"{lead} {phrase}";
    }

    // « A, B ou C ».
    private string Or(IReadOnlyList<string> items) =>
        items.Count <= 1 ? items.FirstOrDefault() ?? texts["Missing"] : string.Join(", ", items.Take(items.Count - 1)) + texts["Word.Or"] + items[^1];

    // « A ni B ».
    private string Neither(IReadOnlyList<string> items) => string.Join(texts["Word.Neither"], items);

    // The last leaf of the explanation ends it, every other one ends its part of the sentence, a line that heads others ends by its colon.
    private static List<ClearLine> Punctuated(IReadOnlyList<ClearLine> lines, bool last)
    {
        var punctuated = new List<ClearLine>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var isLast = last && index == lines.Count - 1;
            punctuated.Add(line.Lines.Count > 0
                ? line with { Lines = Punctuated(line.Lines, isLast) }
                : line with { Sentence = [.. line.Sentence, new ClearPart(isLast ? "." : " ;")] });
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
