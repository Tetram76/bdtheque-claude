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
            "et dont la date de première publication est différente de mars 2020, n'est connue qu'à l'année, ou n'est pas renseignée ;",
            "et qui ont une série.",
        ], Lines(explanation));
    }

    [Fact]
    public void ADateComparedToTheMonth_SaysThatItIsKnownToTheMonth()
    {
        var explanation = Explain(new SearchCriterion("firstPublicationDate", EqualTo, ["2020-03"]));

        Assert.Equal(["dont la date de première publication est égale à mars 2020, connue au moins au mois."], Lines(explanation));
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
            "et qui ont au moins une édition dont l'année d'édition est égale à 2000 ;",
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
            ["dont la date de première publication est postérieure à leur date de création (au mois), les deux étant renseignées."],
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

    [Fact]
    public void CriteriaWithoutCondition_RetainEveryRecord()
    {
        var explanation = Explain(new SearchGroup(SearchOperator.And, []));

        Assert.Equal("Cette recherche retient l'ensemble des albums.", explanation.Lead);
        Assert.Empty(explanation.Lines);
    }

    private ClearExplanation Explain(SearchCondition criteria, IReadOnlyList<string>? variables = null, bool askVariables = true)
    {
        var root = CriteriaGroup.From(criteria, SearchSchemas.Schema, EntityKind.Album, variables);
        CriteriaVariables.Mark(root, variables);
        var labels = new Dictionary<Guid, string> { [Pirates] = "Les Pirates", [Brume] = "Capitaine Brume" };
        return _services.CreateScope().ServiceProvider.GetRequiredService<CriteriaExplanation>()
            .Explain(root, EntityKind.Album, id => labels[id], askVariables);
    }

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
