using System.Globalization;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Formatting;
using Bdtheque.Frontend.Search;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The explanation in plain words of what the criteria retain (fonctionnel/recherche-avancee/explication-en-clair.md): a sentence
/// per condition, said as the plan says it (decision of the user, #768), those of a group set in, a group « aucune » said by the exact opposite of its conditions, the absent data and
/// the precision of a date said where they decide.
/// </summary>
public sealed class CriteriaExplanationTests : IDisposable
{
    private static readonly Guid Pirates = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Brume = new("00000000-0000-0000-0000-000000000002");

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly ServiceProvider _services;

    public CriteriaExplanationTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton<ValueLabels>()
            .AddSingleton<CriteriaTexts>()
            .AddScoped(_ => new BrowserTimeZone { Name = "Europe/Paris" })
            .AddScoped<DisplayFormatter>()
            .AddScoped<CriteriaExplanation>()
            .BuildServiceProvider();
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        _services.Dispose();
    }

    [Fact]
    public void EachCondition_IsASentence_ThoseOfTheRootJoinedByTheirCombination()
    {
        var explanation = Explain(And(
            new SearchCriterion("title", Contains, ["pirate"]),
            new SearchCriterion("rating", IsOneOf, ["VeryGood", "Good"])));

        Assert.Equal("Cette recherche retient les albums qui remplissent toutes les conditions suivantes\u00A0:", explanation.Lead);
        Assert.Equal(
            ["Titre contient «\u00A0pirate\u00A0»\u202F;", "et Appréciation est l'une de Très bien, Bien."],
            Lines(explanation));
    }

    // The example of the concept: the group « aucune » is gone, each of its conditions said by its exact opposite, which the
    // absent data and a date known to the year only satisfy (fonctionnel/recherche-avancee/comparaisons.md).
    [Fact]
    public void AGroupNone_IsSaidByTheExactOppositeOfEachOfItsConditions()
    {
        var explanation = Explain(And(
            new SearchCriterion("rating", IsNot, ["Average"]),
            new SearchNot(new SearchGroup(SearchOperator.Or,
            [
                new SearchCriterion("firstPublicationDate", EqualTo, ["2020-03"]),
                new SearchNot(new SearchLink("series")),
            ]))));

        Assert.Equal(
        [
            "Appréciation est renseignée et n'est pas Moyen\u202F;",
            "et Date de première publication est différente de mars 2020, ou n'est pas renseignée\u202F;",
            "et Série est renseignée.",
        ], Lines(explanation));
    }

    // What a date known to the year only satisfies is never said: « est mars 2020 », « antérieure à mars 2020 », and their opposites,
    // are said alone (decision of the user, #763).
    [Fact]
    public void ADateComparedToTheMonth_IsSaidAlone()
    {
        var before = new SearchCriterion("firstPublicationDate", LessThan, ["2020-03"]);

        Assert.Equal(["Date de première publication est égale à mars 2020."], Lines(Explain(new SearchCriterion("firstPublicationDate", EqualTo, ["2020-03"]))));

        Assert.Equal(
            ["Date de première publication est antérieure à mars 2020."],
            Lines(Explain(before)));
        Assert.Equal(
            ["Date de première publication est postérieure ou égale à mars 2020, ou n'est pas renseignée."],
            Lines(Explain(None(before))));
    }

    [Fact]
    public void ANestedGroup_IsSetIn_TheLinksSayTheNumberOfTheRecordsLinked()
    {
        var explanation = Explain(And(
            new SearchGroup(SearchOperator.Or,
            [
                new SearchCriterion("volumeNumber", LessThan, ["3"]),
                new SearchCriterion("specialIssue", Is, ["true"]),
            ]),
            new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", EqualTo, ["2000"])]),
                new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("genres", null, new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["2"]))));

        Assert.Equal(
        [
            "au moins une des conditions suivantes\u00A0:",
            "  Tome est inférieur à 3\u202F;",
            "  Hors-série est Oui\u202F;",
            "et ont au moins une édition dont Année d'édition est égale à 2000\u202F;",
            "et ont au moins 2 genres.",
        ], Lines(explanation));
    }

    // « Aucune » of a link to several records is none of them in the state; the opposite of a number, the number that remains.
    [Fact]
    public void TheOppositeOfALinkToSeveralRecords_IsNoneOfThem_OrTheOppositeNumber()
    {
        var explanation = Explain(new SearchNot(new SearchGroup(SearchOperator.Or,
        [
            new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("acquisitionPrice", IsSet)]),
                new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("genres", null, new SearchQuantifier(SearchQuantifierKind.Count, GreaterThan, ["2"])),
        ])));

        Assert.Equal(
            ["n'ont aucune édition dont Prix d'acquisition est renseigné\u202F;", "et ont au plus 2 genres."],
            Lines(explanation));
    }

    [Fact]
    public void TheRecordsDesignated_AreNamed_AndAVariableConditionReadsAsAskedAtTheReplay()
    {
        var criteria = And(
            new SearchCriterion("record", Is, [Pirates.ToString()]),
            new SearchLink("series", new SearchCriterion("record", Is, [Brume.ToString()])),
            new SearchCriterion("title", Contains, ["ignorée"]));

        var asked = Explain(criteria, ["/conditions/2"], askVariables: true);
        var given = Explain(criteria, ["/conditions/2"], askVariables: false);

        Assert.Equal(
            ["est «\u00A0Les Pirates\u00A0»\u202F;", "et Série est «\u00A0Capitaine Brume\u00A0»\u202F;", "et Titre contient [valeur demandée au rejeu]."],
            Lines(asked));
        Assert.Equal("et Titre contient «\u00A0ignorée\u00A0».", Lines(given)[^1]);
    }

    [Fact]
    public void VariableDesignations_ReadAsOneOfTheValuesAskedAtTheReplay()
    {
        var explanation = Explain(
            And(
                new SearchCriterion("record", IsOneOf, null),
                new SearchLink("series", new SearchCriterion("record", IsNoneOf, null)),
                new SearchCriterion("rating", IsOneOf, null)),
            ["/conditions/0", "/conditions/1/condition", "/conditions/2"]);

        Assert.Equal(
        [
            "est l'un des [valeurs demandées au rejeu]\u202F;",
            "et Série est renseignée et n'est aucune des [valeurs demandées au rejeu]\u202F;",
            "et Appréciation est l'une des [valeurs demandées au rejeu].",
        ], Lines(explanation));
    }

    [Fact]
    public void ADataComparedToAnother_SaysThatBothMustBeSet()
    {
        var explanation = Explain(new SearchDataComparison(
            "firstPublicationDate", GreaterThan, new SearchOperand("createdAt"), DatePrecision: SearchDatePrecision.Month));

        Assert.Equal(
            ["Date de première publication est postérieure à la donnée Date de création, au mois, les deux étant renseignées."],
            Lines(explanation));
    }

    [Fact]
    public void TheCaseAndAccents_AreMentionedOnlyWhenRespected()
    {
        var explanation = Explain(new SearchCriterion("title", Contains, ["Épée"], MatchCaseAndAccents: true));

        Assert.Equal(["Titre contient exactement «\u00A0Épée\u00A0»."], Lines(explanation));
    }

    // A condition by its path, set in under each linked record of its path, said in the words of the plan (decision of the user, #768).
    [Fact]
    public void AConditionByItsPath_IsSetInUnderEachLinkedRecord()
    {
        var explanation = Explain(new SearchLink("series", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["brume"])])));
        var deeper = Explain(new SearchLink("album", new SearchLink("series", new SearchCriterion("title", Contains, ["brume"]))), entity: EntityKind.Edition);

        Assert.Equal(["Série remplit cette condition\u00A0:", "  Titre contient «\u00A0brume\u00A0»."], Lines(explanation));
        Assert.Equal(["Album remplit cette condition\u00A0:", "  Série remplit cette condition\u00A0:", "    Titre contient «\u00A0brume\u00A0»."], Lines(deeper));
    }

    // Each comparison said by its exact opposite in a group « aucune »: « ne commence pas par », which no comparison of the screen
    // says, for « commence par ».
    [Theory]
    [InlineData("title", Contains, new[] { "pirate" }, "Titre ne contient pas «\u00A0pirate\u00A0», ou n'est pas renseigné.")]
    [InlineData("title", DoesNotContain, new[] { "pirate" }, "Titre contient «\u00A0pirate\u00A0», ou n'est pas renseigné.")]
    [InlineData("title", StartsWith, new[] { "Le" }, "Titre ne commence pas par «\u00A0Le\u00A0», ou n'est pas renseigné.")]
    [InlineData("volumeNumber", NotEqualTo, new[] { "3" }, "Tome est égal à 3.")]
    [InlineData("volumeNumber", LessThan, new[] { "3" }, "Tome est supérieur ou égal à 3.")]
    [InlineData("volumeNumber", GreaterThanOrEqualTo, new[] { "3" }, "Tome est inférieur à 3.")]
    [InlineData("volumeNumber", LessThanOrEqualTo, new[] { "3" }, "Tome est supérieur à 3.")]
    [InlineData("volumeNumber", Between, new[] { "2", "4" }, "Tome n'est pas compris entre 2 et 4.")]
    [InlineData("volumeNumber", NotBetween, new[] { "2", "4" }, "Tome est compris entre 2 et 4.")]
    [InlineData("rating", Is, new[] { "Good" }, "Appréciation n'est pas Bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsNot, new[] { "Good" }, "Appréciation est Bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsOneOf, new[] { "Good", "VeryGood" }, "Appréciation n'est aucune de Bien, Très bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsNoneOf, new[] { "Good" }, "Appréciation est l'une de Bien, ou n'est pas renseignée.")]
    public void InAGroupNone_EachComparisonIsSaidByItsExactOpposite(string field, SearchComparison comparison, string[] values, string expected)
    {
        var explanation = Explain(None(new SearchCriterion(field, comparison, values)));

        Assert.Equal([expected], Lines(explanation));
    }

    // A linked list whose single condition is under « aucune », a designation of its records: its sentence says the opposite, as
    // the search retains it.
    [Fact]
    public void ALinkedListOfASingleDesignationUnderNone_SaysItsOpposite()
    {
        var explanation = Explain(new SearchLink("genres",
            new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("record", Is, [Brume.ToString()])])), new SearchQuantifier(SearchQuantifierKind.Any)));

        Assert.Equal(["ont au moins un genre qui n'est pas «\u00A0Capitaine Brume\u00A0»."], Lines(explanation));
    }

    // In a group « aucune », the opposite of a designation on a link that may not be set retains a record without one, whichever
    // records it designates: the link required by the designation, its opposite does not require it.
    [Theory]
    [InlineData(Is, "Série n'est pas «\u00A0Capitaine Brume\u00A0», ou n'est pas renseignée.")]
    [InlineData(IsNot, "Série est «\u00A0Capitaine Brume\u00A0», ou n'est pas renseignée.")]
    public void InAGroupNone_TheOppositeOfADesignation_AdmitsNoLinkedRecord(SearchComparison comparison, string expected)
    {
        var explanation = Explain(None(new SearchLink("series", new SearchCriterion("record", comparison, [Brume.ToString()]))));

        Assert.Equal([expected], Lines(explanation));
    }

    [Theory]
    [InlineData(new[] { "Good", "VeryGood" }, "Appréciation est renseignée et n'est aucune de Bien, Très bien.")]
    [InlineData(new[] { "Good" }, "Appréciation est renseignée et n'est aucune de Bien.")]
    public void NoneOfTheMembers_IsSaid_ItsDataRequiredSet(string[] members, string expected)
    {
        Assert.Equal([expected], Lines(Explain(new SearchCriterion("rating", IsNoneOf, members))));
    }

    // In a group « aucune », a group « toutes » is said « au moins l'une » of the opposites, a group « au moins une » all of them,
    // and a group « aucune » its conditions themselves.
    [Fact]
    public void TheGroupsOfAGroupNone_AreSaidByTheirOpposite()
    {
        var explanation = Explain(None(
            new SearchGroup(SearchOperator.And, [new SearchCriterion("volumeNumber", LessThan, ["3"]), new SearchCriterion("volumeNumber", GreaterThan, ["1"])]),
            new SearchGroup(SearchOperator.Or, [new SearchCriterion("volumeNumber", EqualTo, ["7"]), new SearchCriterion("volumeNumber", EqualTo, ["9"])]),
            None(new SearchCriterion("volumeNumber", EqualTo, ["5"]), new SearchCriterion("volumeNumber", EqualTo, ["6"]))));

        Assert.Equal(
        [
            "au moins une des conditions suivantes\u00A0:",
            "  Tome est supérieur ou égal à 3\u202F;",
            "  Tome est inférieur ou égal à 1\u202F;",
            "et Tome est différent de 7\u202F;",
            "et Tome est différent de 9\u202F;",
            "et au moins une des conditions suivantes\u00A0:",
            "  Tome est égal à 5\u202F;",
            "  Tome est égal à 6.",
        ], Lines(explanation));
    }

    [Fact]
    public void TheRecordsNotDesignated_AreNamed()
    {
        var explanation = Explain(And(
            None(new SearchCriterion("record", Is, [Pirates.ToString()])),
            None(new SearchCriterion("record", IsOneOf, [Pirates.ToString(), Brume.ToString()]))));

        Assert.Equal(["n'est pas «\u00A0Les Pirates\u00A0»\u202F;", "et n'est aucun de «\u00A0Les Pirates\u00A0», «\u00A0Capitaine Brume\u00A0»."], Lines(explanation));
    }

    [Fact]
    public void AVariableNoneOf_ReadsAsNoneOfTheValuesAskedAtTheReplay()
    {
        var explanation = Explain(And(new SearchCriterion("rating", IsNoneOf, null)), ["/conditions/0"]);

        Assert.Equal(["Appréciation est renseignée et n'est aucune des [valeurs demandées au rejeu]."], Lines(explanation));
    }

    // A value the screen holds as typed, not yet a whole date, which the search reports as a value missing, is said missing.
    [Theory]
    [InlineData("createdAt", "bientôt")]
    [InlineData("firstPublicationDate", "0000-03")]
    [InlineData("firstPublicationDate", "2020-13")]
    [InlineData("createdAt", "2020-02-30")]
    public void ADateNotYetWhole_IsSaidMissing(string field, string value)
    {
        var said = Lines(Explain(new SearchCriterion(field, EqualTo, [value])));

        Assert.EndsWith(" est égale à ….", Assert.Single(said), StringComparison.Ordinal);
    }

    [Fact]
    public void ADataComparedToThatOfALinkedRecord_NamesItsPath()
    {
        var album = Explain(new SearchDataComparison("title", StartsWith, new SearchOperand("title", ["series"]), MatchCaseAndAccents: true));
        var edition = Explain(
            new SearchDataComparison("publicationYear", GreaterThan, new SearchOperand("createdAt", ["album", "series"]), DatePrecision: SearchDatePrecision.Year),
            entity: EntityKind.Edition);

        Assert.Equal(
            ["Titre commence exactement par la donnée Série › Titre, les deux étant renseignés."],
            Lines(album));
        Assert.Equal(
            ["Année d'édition est postérieure à la donnée Album › Série › Date de création, les deux étant renseignées."],
            Lines(edition));
    }

    // Both data required: the other one, though required on its record, is absent with the record of the optional link that leads to
    // it, whose absence the opposite therefore retains.
    [Fact]
    public void ADataComparedThroughAnOptionalLink_SaysThatTheOtherMustBeSet()
    {
        var after = new SearchDataComparison("createdAt", GreaterThan, new SearchOperand("createdAt", ["series"]), DatePrecision: SearchDatePrecision.Day);

        Assert.EndsWith(", les deux étant renseignées.", Assert.Single(Lines(Explain(after))), StringComparison.Ordinal);
        Assert.EndsWith(", ou l'une des deux n'est pas renseignée.", Assert.Single(Lines(Explain(None(after)))), StringComparison.Ordinal);
    }

    // The record of a link to a single one being absent satisfies the opposite of each condition on it.
    [Fact]
    public void InAGroupNone_ALinkToASingleRecord_IsAlsoSatisfiedByItsAbsence()
    {
        var explanation = Explain(And(
            None(new SearchLink("series", new SearchCriterion("record", Is, [Brume.ToString()]))),
            None(new SearchLink("series", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["brume"])])))));

        Assert.Equal(
        [
            "Série n'est pas «\u00A0Capitaine Brume\u00A0», ou n'est pas renseignée\u202F;",
            "et Série n'est pas renseignée, ou remplit cette condition\u00A0:",
            "  Titre ne contient pas «\u00A0brume\u00A0».",
        ], Lines(explanation));
    }

    // The block of a linked list whose conditions the screen has all removed, but a group left empty.
    [Fact]
    public void ABlockWithoutCondition_SaysThatThereIsALinkedRecord()
    {
        SearchGroup empty = new(SearchOperator.And, [new SearchGroup(SearchOperator.Or, [])]);
        var explanation = Explain(And(new SearchLink("editions", empty, new SearchQuantifier(SearchQuantifierKind.Any))));

        Assert.Equal(["ont au moins une édition."], Lines(explanation));
    }

    [Fact]
    public void TheConditionsOnSeveralLinkedRecords_AreSetIn_AndTheirNumbersSaid()
    {
        var explanation = Explain(And(
            new SearchLink("editions", new SearchGroup(SearchOperator.And,
                [new SearchCriterion("publicationYear", EqualTo, ["2000"]), new SearchCriterion("acquisitionPrice", IsSet)]),
                new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("genres", null, new SearchQuantifier(SearchQuantifierKind.Count, Between, ["2", "4"])),
            new SearchLink("genres", null, new SearchQuantifier(SearchQuantifierKind.Count, NotEqualTo, ["3"]))));

        Assert.Equal(
        [
            "ont au moins une édition qui remplit toutes les conditions suivantes\u00A0:",
            "  Année d'édition est égale à 2000\u202F;",
            "  Prix d'acquisition est renseigné\u202F;",
            "et ont entre 2 et 4 genres\u202F;",
            "et ont un nombre de genres autre que 3.",
        ], Lines(explanation));
    }

    [Fact]
    public void CriteriaWithoutCondition_RetainEveryRecord()
    {
        var explanation = Explain(new SearchGroup(SearchOperator.And, []));

        Assert.Equal("Cette recherche retient l'ensemble des albums.", explanation.Lead);
        Assert.Empty(explanation.Lines);
    }

    private ClearExplanation Explain(
        SearchCondition criteria, IReadOnlyList<string>? variables = null, bool askVariables = true, EntityKind entity = EntityKind.Album)
    {
        var root = CriteriaGroup.From(criteria, SearchSchemas.Schema, entity, variables);
        var labels = new Dictionary<Guid, string> { [Pirates] = "Les Pirates", [Brume] = "Capitaine Brume" };
        return _services.CreateScope().ServiceProvider.GetRequiredService<CriteriaExplanation>()
            .Explain(root, entity, id => labels[id], askVariables);
    }

    private static SearchNot None(params SearchCondition[] conditions) => new(new SearchGroup(SearchOperator.Or, conditions));

    private static SearchGroup And(params SearchCondition[] conditions) => new(SearchOperator.And, conditions);

    // Each line as it reads, set in by two spaces per level, a value asked at the replay between brackets.
    private static List<string> Lines(ClearExplanation explanation)
    {
        var lines = new List<string>();
        Add(explanation.Lines, 0);
        return lines;

        void Add(IReadOnlyList<ClearLine> level, int depth)
        {
            foreach (var line in level)
            {
                lines.Add(new string(' ', depth * 2) + string.Concat(line.Sentence.Select(p => p.IsAsked ? $"[{p.Text}]" : p.Text)));
                Add(line.Lines, depth + 1);
            }
        }
    }
}
