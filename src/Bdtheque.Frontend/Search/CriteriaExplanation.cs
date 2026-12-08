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

    // What a condition on a link to a single record says of it: that there is one, that there is none, that there is none or that
    // it does not fulfil what follows (« qui n'ont pas de série, ou »), and its record (« dont la série »).
    private sealed record SingleWords(string Has, string HasNot, string OrAbsent, string Whose);

    private static string Number(Subject subject) => subject.Plural ? PluralKey : OneKey;

    private string Missing => texts["Missing"];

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
        texts[$"Fulfils.{combination}.{Number(subject)}"];

    private ClearLine Line(CriteriaNode node, bool negated, Subject subject, Context context) => node switch
    {
        CriteriaRule { Field.Type: SearchDataType.Record } rule => new ClearLine(Designated(rule, negated, subject, context), []),
        CriteriaRule { Other: { } other } rule => new ClearLine(ComparedToData(rule, other, negated, subject), []),
        CriteriaRule rule => new ClearLine(Criterion(rule, negated, subject, context), []),
        CriteriaLink { IsMultiple: true } link => Several(link, negated, subject, context),
        // A condition is a criterion or a link.
        _ => Single((CriteriaLink)node, negated, subject, context),
    };

    // « qui sont Les Pirates ou … », « qui ne sont ni … ni … »: the record itself, which always exists.
    private List<ClearPart> Designated(CriteriaRule rule, bool negated, Subject subject, Context context)
    {
        var oneOf = rule.Comparison == SearchComparison.IsOneOf != negated;
        var number = Number(subject);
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
        if (!negated && field.IsOptional && comparison is { } positive && Negative.Contains(positive))
            parts.Add(new ClearPart(texts["Set", criteria.Of(entity, field, SearchComparison.IsSet)]));
        parts.AddRange(Compared(rule, comparison, entity, context));
        if (field.Type == SearchDataType.Text && rule.MatchCaseAndAccents)
            parts.Add(new ClearPart(texts["MatchCaseAndAccents"]));
        parts.AddRange(Undetermined(rule, negated, entity));
        return parts;
    }

    // What the precision of a date and the absent data decide (fonctionnel/recherche-avancee/comparaisons.md): compared to the month,
    // a date known to the year only satisfies a comparison when its whole year does — « est » never, which only a date known to the
    // month at least satisfies; the opposite of a comparison retains it as soon as a part of its year satisfies that opposite —
    // the opposite of « est » always —, and retains the data absent.
    private IEnumerable<ClearPart> Undetermined(CriteriaRule rule, bool negated, EntityKind entity)
    {
        var field = rule.Field;
        var imprecise = field is { Type: SearchDataType.Date, DatePrecision: SearchDatePrecision.Month } && rule.Precision == SearchDatePrecision.Month;
        var equality = rule.Comparison == SearchComparison.EqualTo;
        var feminine = criteria.IsFeminine(entity, field);
        if (!negated && !imprecise)
            return [];
        if (!negated && equality)
            return [new ClearPart(texts[feminine ? "Precise.Feminine" : "Precise"])];
        if (!negated)
            return [new ClearPart(texts["Partial.Whole"])];

        List<ClearPart> parts = imprecise && !equality ? [new ClearPart(texts["Partial.Some"])] : [];
        List<string> otherwise = [];
        if (imprecise && equality)
            otherwise.Add(texts[feminine ? "Imprecise.Feminine" : "Imprecise"]);
        if (field.IsOptional)
            otherwise.Add(criteria.Of(entity, field, SearchComparison.IsNotSet));
        parts.AddRange(otherwise.Select((text, index) => new ClearPart(texts[index == otherwise.Count - 1 ? "Otherwise.Last" : "Otherwise", text])));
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
                $"{ComparisonText(entity, rule.Field, comparison)} {string.Join(texts["Word.And"], written.DefaultIfEmpty(Missing))}",
            // An equality reads as what the data is (« dont l'année d'édition est 2000 », « n'est pas mars 2020 »).
            (SearchComparison.EqualTo or SearchComparison.NotEqualTo, _) =>
                $"{criteria.Of(entity, rule.Field, comparison == SearchComparison.EqualTo ? SearchComparison.Is : SearchComparison.IsNot)} {written.FirstOrDefault() ?? Missing}",
            _ => $"{ComparisonText(entity, rule.Field, comparison)} {written.FirstOrDefault() ?? Missing}",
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

    // « dont l'année d'édition est postérieure à la date de première publication de son album (à l'année), les deux étant renseignées ».
    private List<ClearPart> ComparedToData(CriteriaRule rule, CriteriaOperand other, bool negated, Subject subject)
    {
        var entity = subject.Entity;
        var comparison = negated ? Opposite(rule.Comparison) : rule.Comparison;
        var compared = new StringBuilder();
        // Two dates compared at the year or the month: « l'année de la date de première publication ».
        if (rule.Field.Type == SearchDataType.Date && rule.Precision != SearchDatePrecision.Day)
            compared.Append(texts[$"Precision.{rule.Precision}"]);
        var otherEntity = other.EntityAt(other.Links.Count).Entity;
        compared.Append(other.Links.Count == 0
            ? Possessed(criteria.Of(otherEntity, other.Field), criteria.IsFeminine(otherEntity, other.Field), subject)
            : Named(otherEntity, other.Field));
        for (var step = other.Links.Count - 1; step >= 0; step--)
        {
            var link = other.Links[step];
            var from = other.EntityAt(step).Entity;
            var name = criteria.Of(from, link);
            var linkFeminine = criteria.IsFeminine(from, link);
            compared.Append(' ').Append(step == 0
                ? texts["Of", Possessed(name, linkFeminine, subject)]
                : Contracted(texts["Word.Of"], Definite(name, linkFeminine)));
        }

        var text = texts["Whose", Named(entity, rule.Field)] + Contracted(ComparisonText(entity, rule.Field, comparison), compared.ToString());
        if (rule.Field.Type == SearchDataType.Text && rule.MatchCaseAndAccents)
            text += texts["MatchCaseAndAccents"];
        var feminine = criteria.IsFeminine(entity, rule.Field);
        // The other data is absent with the record of an optional link that leads to it (the search reaches each linked record first).
        if (rule.Field.IsOptional || other.Field.IsOptional || other.Links.Any(link => link.IsOptional))
            text += texts[(negated ? "EitherNotSet" : "BothSet") + (feminine ? ".Feminine" : "")];
        return [new ClearPart(text)];
    }

    // A condition on a link to a single record: whether it is set, the records it designates, or the block of its conditions, its
    // record being absent satisfying the opposite of each.
    private ClearLine Single(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var words = WordsOf(link, negated, subject);
        return link.Test switch
        {
            LinkTest.IsSet or LinkTest.IsNotSet => new ClearLine([new ClearPart(link.Test == LinkTest.IsSet != negated ? words.Has : words.HasNot)], []),
            LinkTest.IsOneOf or LinkTest.IsNoneOf => SingleDesignated(link, negated, subject.Entity, words, context),
            _ => SingleBlock(link, negated, words, context),
        };
    }

    private SingleWords WordsOf(CriteriaLink link, bool negated, Subject subject)
    {
        var name = criteria.Of(subject.Entity, link.Link);
        var feminine = criteria.IsFeminine(subject.Entity, link.Link);
        var number = Number(subject);
        string hasNot = texts[$"HasNot.{number}", Partitive(name)];
        // When the record is absent, the opposite of a condition on it holds.
        string orAbsent = negated && link.Link.IsOptional ? texts["OrAbsent", hasNot] : "";
        return new SingleWords(texts[$"Has.{number}", Indefinite(name, feminine)], hasNot, orAbsent, texts["Whose", Definite(name, feminine)]);
    }

    // « dont la série est Capitaine Brume », « qui n'ont pas de série, ou dont la série n'est ni … ni … ».
    private ClearLine SingleDesignated(CriteriaLink link, bool negated, EntityKind entity, SingleWords words, Context context)
    {
        var oneOf = link.Test == LinkTest.IsOneOf != negated;
        var parts = new List<ClearPart>();
        if (words.OrAbsent.Length > 0)
            parts.Add(new ClearPart(words.OrAbsent));
        parts.Add(new ClearPart(words.Whose));
        // « n'est aucune de » requires the record, which only its opposite does not.
        if (!oneOf && !negated && link.Link.IsOptional)
            parts.Add(new ClearPart(texts["Set", criteria.Of(entity, link.Link, LinkTest.IsSet, 0)]));
        if (link.IsVariable && context.AskVariables)
            return new ClearLine([.. parts, new ClearPart(texts[oneOf ? "Asked.OneOf" : "Asked.NoneOf"]), Asked(plural: true)], []);

        var labels = link.Records.Select(context.Label).ToList();
        parts.Add(new ClearPart(oneOf ? $"{criteria.Of(entity, link.Link, LinkTest.IsOneOf, 1)} {Or(labels)}" : NoneOf(entity, link, labels)));
        return new ClearLine(parts, []);
    }

    // « n'est pas Capitaine Brume », « n'est ni … ni … ».
    private string NoneOf(EntityKind entity, CriteriaLink link, List<string> labels) =>
        labels.Count > 1 ? texts["Neither", Neither(labels)] : $"{criteria.Of(entity, link.Link, LinkTest.IsNoneOf, 1)} {Or(labels)}";

    // « dont la série remplit cette condition : », its conditions set in; a block without condition, satisfied by whatever linked
    // record: that there is one.
    private ClearLine SingleBlock(CriteriaLink link, bool negated, SingleWords words, Context context)
    {
        var (combination, lines) = Lines(link.Block, negated, new Subject(link.Target.Entity, Plural: false), context);
        if (lines.Count == 0)
            return new ClearLine([new ClearPart(negated ? words.HasNot : words.Has)], []);
        string fulfils = lines.Count == 1 ? texts["Block.This"] : texts[$"Block.{combination}"];
        List<ClearPart> head = [new ClearPart(words.Whose + fulfils)];
        if (words.OrAbsent.Length > 0)
            head.Insert(0, new ClearPart(words.OrAbsent));
        return new ClearLine(head, lines);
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
        if (lines is [{ Lines.Count: 0 } only])
            return new ClearLine([.. parts, new ClearPart(" "), .. only.Sentence], []);
        parts.Add(new ClearPart(" " + Fulfils(combination, new Subject(link.Target.Entity, pluralLinked))));
        return new ClearLine(parts, lines);
    }

    // « qui ont au moins une édition », « qui n'ont aucun genre », « qui ont au moins 2 genres »; whether the linked records are then
    // said several (a number of them) or one (at least one, none).
    private (string Quantity, bool PluralLinked) Quantity(CriteriaLink link, bool negated, Subject subject, Context context)
    {
        var entity = subject.Entity;
        var one = texts[$"One.{entity}.{link.Link.Key}"] is { ResourceNotFound: false } singular ? singular.Value : Lowered(criteria.Entity(link.Target.Entity));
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
        if (StartsWithVowel(lowered))
            return texts["Article.Elided"] + lowered;
        return texts[feminine ? "Article.Feminine" : "Article"] + lowered;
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
        if (subject.Plural)
            return texts["Possessive.Plural"] + lowered;
        return texts[feminine && !StartsWithVowel(lowered) ? "Possessive.Feminine" : "Possessive"] + lowered;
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
    private static List<ClearLine> Punctuated(IReadOnlyList<ClearLine> lines, bool last)
    {
        var punctuated = new List<ClearLine>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var isLast = last && index == lines.Count - 1;
            if (line.Lines.Count > 0)
                punctuated.Add(line with { Lines = Punctuated(line.Lines, isLast) });
            else
                punctuated.Add(line with { Sentence = [.. line.Sentence, new ClearPart(isLast ? "." : " ;")] });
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
