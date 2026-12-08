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
/// per condition, those of a group set in, a group « aucune » said by the exact opposite of its conditions, the absent data and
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

        Assert.Equal("Cette recherche retient les albums :", explanation.Lead);
        Assert.Equal(
            ["dont le titre contient « pirate » ;", "et dont l'appréciation est Très bien ou Bien."],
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
            "dont l'appréciation est renseignée et n'est pas Moyen ;",
            "et dont la date de première publication n'est pas mars 2020, n'est connue qu'à l'année, ou n'est pas renseignée ;",
            "et qui ont une série.",
        ], Lines(explanation));
    }

    [Fact]
    public void ADateComparedToTheMonth_SaysThatItIsKnownToTheMonth()
    {
        var explanation = Explain(new SearchCriterion("firstPublicationDate", EqualTo, ["2020-03"]));

        Assert.Equal(["dont la date de première publication est mars 2020, connue au moins au mois."], Lines(explanation));
    }

    // Before March 2020, a date known to the year only is retained when its whole year is (2019, not 2020); under « aucune », as soon
    // as a part of its year is not (2020, not 2019), as the API compares them (fonctionnel/recherche-avancee/comparaisons.md).
    [Fact]
    public void ADateKnownToTheYearOnly_IsSaidRetainedByItsWholeYear_OrUnderNoneByAPartOfIt()
    {
        var before = new SearchCriterion("firstPublicationDate", LessThan, ["2020-03"]);

        Assert.Equal(
            ["dont la date de première publication est antérieure à mars 2020 (une date connue à l'année seulement ne la remplissant que si toute son année la remplit)."],
            Lines(Explain(before)));
        Assert.Equal(
            ["dont la date de première publication est postérieure ou égale à mars 2020 (une date connue à l'année seulement la remplissant dès qu'une partie de son année la remplit), ou n'est pas renseignée."],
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
            "qui remplissent au moins l'une de ces conditions :",
            "  dont le tome est inférieur à 3 ;",
            "  dont « Hors-série » est Oui ;",
            "et qui ont au moins une édition dont l'année d'édition est 2000 ;",
            "et qui ont au moins 2 genres.",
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
            ["qui n'ont aucune édition dont le prix d'acquisition est renseigné ;", "et qui ont au plus 2 genres."],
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
            ["qui sont Les Pirates ;", "et dont la série est Capitaine Brume ;", "et dont le titre contient [valeur demandée au rejeu]."],
            Lines(asked));
        Assert.Equal("et dont le titre contient « ignorée ».", Lines(given)[^1]);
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
            "qui sont parmi les [valeurs demandées au rejeu] ;",
            "et dont la série est renseignée et n'est aucune des [valeurs demandées au rejeu] ;",
            "et dont l'appréciation est l'une des [valeurs demandées au rejeu].",
        ], Lines(explanation));
    }

    [Fact]
    public void ADataComparedToAnother_SaysThatBothMustBeSet()
    {
        var explanation = Explain(new SearchDataComparison(
            "firstPublicationDate", GreaterThan, new SearchOperand("createdAt"), DatePrecision: SearchDatePrecision.Month));

        Assert.Equal(
            ["dont la date de première publication est postérieure au mois de leur date de création, les deux étant renseignées."],
            Lines(explanation));
    }

    [Fact]
    public void TheCaseAndAccents_AreMentionedOnlyWhenRespected()
    {
        var explanation = Explain(new SearchCriterion("title", Contains, ["Épée"], MatchCaseAndAccents: true));

        Assert.Equal(["dont le titre contient « Épée » (majuscules et accents respectés)."], Lines(explanation));
    }

    [Fact]
    public void ABlockOnALinkToASingleRecord_IsSetIn()
    {
        var explanation = Explain(new SearchLink("series", new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["brume"])])));

        Assert.Equal(["dont la série remplit cette condition :", "  dont le titre contient « brume »."], Lines(explanation));
    }

    // Each comparison said by its exact opposite in a group « aucune »: « ne commence pas par », which no comparison of the screen
    // says, for « commence par ».
    [Theory]
    [InlineData("title", Contains, new[] { "pirate" }, "dont le titre ne contient pas « pirate », ou n'est pas renseigné.")]
    [InlineData("title", DoesNotContain, new[] { "pirate" }, "dont le titre contient « pirate », ou n'est pas renseigné.")]
    [InlineData("title", StartsWith, new[] { "Le" }, "dont le titre ne commence pas par « Le », ou n'est pas renseigné.")]
    [InlineData("volumeNumber", NotEqualTo, new[] { "3" }, "dont le tome est 3.")]
    [InlineData("volumeNumber", LessThan, new[] { "3" }, "dont le tome est supérieur ou égal à 3.")]
    [InlineData("volumeNumber", GreaterThanOrEqualTo, new[] { "3" }, "dont le tome est inférieur à 3.")]
    [InlineData("volumeNumber", LessThanOrEqualTo, new[] { "3" }, "dont le tome est supérieur à 3.")]
    [InlineData("volumeNumber", Between, new[] { "2", "4" }, "dont le tome n'est pas compris entre 2 et 4.")]
    [InlineData("volumeNumber", NotBetween, new[] { "2", "4" }, "dont le tome est compris entre 2 et 4.")]
    [InlineData("rating", Is, new[] { "Good" }, "dont l'appréciation n'est pas Bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsNot, new[] { "Good" }, "dont l'appréciation est Bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsOneOf, new[] { "Good", "VeryGood" }, "dont l'appréciation n'est ni Bien ni Très bien, ou n'est pas renseignée.")]
    [InlineData("rating", IsNoneOf, new[] { "Good" }, "dont l'appréciation est Bien, ou n'est pas renseignée.")]
    public void InAGroupNone_EachComparisonIsSaidByItsExactOpposite(string field, SearchComparison comparison, string[] values, string expected)
    {
        var explanation = Explain(None(new SearchCriterion(field, comparison, values)));

        Assert.Equal([expected], Lines(explanation));
    }

    [Theory]
    [InlineData(new[] { "Good", "VeryGood" }, "dont l'appréciation est renseignée et n'est ni Bien ni Très bien.")]
    [InlineData(new[] { "Good" }, "dont l'appréciation est renseignée et n'est pas Bien.")]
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
            "qui remplissent au moins l'une de ces conditions :",
            "  dont le tome est supérieur ou égal à 3 ;",
            "  dont le tome est inférieur ou égal à 1 ;",
            "et dont le tome n'est pas 7 ;",
            "et dont le tome n'est pas 9 ;",
            "et qui remplissent au moins l'une de ces conditions :",
            "  dont le tome est 5 ;",
            "  dont le tome est 6.",
        ], Lines(explanation));
    }

    [Fact]
    public void TheRecordsNotDesignated_AreNamed()
    {
        var explanation = Explain(And(
            None(new SearchCriterion("record", Is, [Pirates.ToString()])),
            None(new SearchCriterion("record", IsOneOf, [Pirates.ToString(), Brume.ToString()]))));

        Assert.Equal(["qui ne sont pas Les Pirates ;", "et qui ne sont ni Les Pirates ni Capitaine Brume."], Lines(explanation));
    }

    [Fact]
    public void AVariableNoneOf_ReadsAsNoneOfTheValuesAskedAtTheReplay()
    {
        var explanation = Explain(And(new SearchCriterion("rating", IsNoneOf, null)), ["/conditions/0"]);

        Assert.Equal(["dont l'appréciation est renseignée et n'est aucune des [valeurs demandées au rejeu]."], Lines(explanation));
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

        Assert.Contains(" est …", Assert.Single(said), StringComparison.Ordinal);
    }

    [Fact]
    public void ADataComparedToThatOfALinkedRecord_NamesItsPath()
    {
        var album = Explain(new SearchDataComparison("title", StartsWith, new SearchOperand("title", ["series"]), MatchCaseAndAccents: true));
        var edition = Explain(
            new SearchDataComparison("publicationYear", GreaterThan, new SearchOperand("createdAt", ["album", "series"]), DatePrecision: SearchDatePrecision.Year),
            entity: EntityKind.Edition);

        Assert.Equal(
            ["dont le titre commence par le titre de leur série (majuscules et accents respectés), les deux étant renseignés."],
            Lines(album));
        Assert.Equal(
            ["dont l'année d'édition est postérieure à l'année de la date de création de la série de leur album, les deux étant renseignées."],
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
            "qui n'ont pas de série, ou dont la série n'est pas Capitaine Brume ;",
            "et qui n'ont pas de série, ou dont la série remplit cette condition :",
            "  dont le titre ne contient pas « brume ».",
        ], Lines(explanation));
    }

    // A block whose conditions the screen has all removed, but a group left empty.
    [Fact]
    public void ABlockWithoutCondition_SaysThatThereIsALinkedRecord()
    {
        SearchGroup empty = new(SearchOperator.And, [new SearchGroup(SearchOperator.Or, [])]);
        var explanation = Explain(And(
            new SearchLink("series", empty),
            new SearchLink("editions", empty, new SearchQuantifier(SearchQuantifierKind.Any))));

        Assert.Equal(["qui ont une série ;", "et qui ont au moins une édition."], Lines(explanation));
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
            "qui ont au moins une édition qui remplit toutes ces conditions :",
            "  dont l'année d'édition est 2000 ;",
            "  dont le prix d'acquisition est renseigné ;",
            "et qui ont entre 2 et 4 genres ;",
            "et qui ont un nombre de genres autre que 3.",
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
        CriteriaVariables.Mark(root, variables);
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
