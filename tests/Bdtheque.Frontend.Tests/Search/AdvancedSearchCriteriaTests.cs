using System.Globalization;
using System.Text.Json;
using AngleSharp.Dom;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Search;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>
/// The criteria of the advanced search (visuel/recherche-avancee/recherche-avancee.md, decision of the user, #768): a plan in
/// sentences with holes, a condition per line, which a click opens in its panel, where every setting of it is made on a copy that
/// only « Valider » puts in the criteria; its data chosen in a menu, step by step or at any depth. The search leads to the address
/// of the criteria built. Told apart by role, label and text, never by appearance.
/// </summary>
public sealed class AdvancedSearchCriteriaTests : BunitContext, IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    private readonly Pages.FakeAdminApi _api = new(new Audience.FakeAudienceApi());

    public AdvancedSearchCriteriaTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        _api.AddServices(Services, new TestRequest());
        _api.Answers["/catalog/search/schema"] = SearchSchemas.Schema;
        // The focus given to a line once its panel is closed, or to the line of a removal.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Fact]
    public void BeforeAnySearch_TheAlbums_WithAFirstConditionToFill()
    {
        var criteria = Open();

        Assert.Equal(["Rechercher des albums qui remplissent toutes les conditions suivantes :", "Titre contient …"], Lines(criteria));
        Assert.Equal("Ajouter une condition · un groupe", Read(criteria.Find(".criteria-plan > .criteria-adds")));
    }

    [Fact]
    public void TheEntities_ThoseOfTheSchema_InTheSingleOrderOfTheTypes()
    {
        var options = Open().FindAll("#criteria-entity option").Select(Text);

        Assert.Equal(["séries", "albums", "éditions", "genres"], options);
    }

    // Only the values are holes; « et » or « ou » begins each line of a group after the first, as its combination says; case and
    // accents respected are said by « exactement » in the comparison (decision of the user, #768).
    [Fact]
    public void EachCondition_ASentence_OnlyItsValuesHoles()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, ["pirate"], MatchCaseAndAccents: true),
            new SearchGroup(SearchOperator.Or,
            [
                new SearchCriterion("firstPublicationDate", Between, ["1990", ""]),
                new SearchCriterion("possession", IsOneOf, ["InCollection", "PurchaseIntent"]),
            ]),
            new SearchCriterion("volumeNumber", GreaterThan, ["3"]),
        ]));

        Assert.Equal(
            [
                "Rechercher des albums qui remplissent toutes les conditions suivantes :",
                "Titre contient exactement « pirate »",
                "et au moins une des conditions suivantes :",
                "Date de première publication est comprise entre 1990 et …",
                "ou Possession est l'une de Possédé, Intention",
                "et Tome est supérieur à 3",
            ],
            Lines(criteria));
        Assert.Equal(["« pirate »", "1990", "…", "Possédé", "Intention", "3"], criteria.FindAll(".criteria-hole").Select(Text));
    }

    // Under « aucune », each line after the first begins with « ni » (decision of the user, #768).
    [Fact]
    public void UnderNone_EachLineAfterTheFirst_BeginsWithNi()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchNot(new SearchGroup(SearchOperator.Or,
                [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("volumeNumber", GreaterThan, ["3"])])),
        ]));

        Assert.Equal(
            ["Rechercher des albums qui remplissent toutes les conditions suivantes :", "aucune des conditions suivantes :", "Titre contient « pirate »", "ni Tome est supérieur à 3"],
            Lines(criteria));
    }

    // A data of a linked record by its path (« Série › Titre », decision of the user, #768); a linked record itself, by its link.
    [Fact]
    public void ADataOfALinkedRecord_IsSaidByItsPath()
    {
        Designations((EntityKind.Series, SeriesOne, new NameLabel("Capitaine Brume")));

        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchLink("series", new SearchCriterion("title", Contains, ["brume"])),
            new SearchLink("series", new SearchCriterion("record", Is, [SeriesOne.ToString()])),
            new SearchNot(new SearchLink("series")),
        ]));

        Assert.Equal(["Série › Titre contient « brume »", "et Série est Capitaine Brume", "et Série n'est pas renseignée"], Lines(criteria).Skip(1));
    }

    // A linked list, the head of a block: its number a hole, then the conditions on its records, set in.
    [Fact]
    public void ALinkedList_TheHeadOfABlock_ItsNumberAHole()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", EqualTo, ["2000"])]), new SearchQuantifier(SearchQuantifierKind.Any)),
            new SearchLink("genres", null, new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["3"])),
        ]));

        Assert.Equal(
            [
                "ont au moins une édition qui remplit toutes les conditions suivantes :",
                "Année d'édition est égale à 2000",
                "et ont au moins 3 genres qui remplissent toutes les conditions suivantes :",
            ],
            Lines(criteria).Skip(1));
        Assert.Equal(["Nombre de «\u00A0Éditions\u00A0»", "Nombre de «\u00A0Genres\u00A0»"], criteria.FindAll(".criteria-head .criteria-hole").Select(h => h.GetAttribute("aria-label")));
    }

    // The data compared, in the colour of a link, by its path from the record of the condition.
    [Fact]
    public void AComparisonToAnotherData_SaysItByItsPath()
    {
        var criteria = Open(
            new SearchDataComparison("publicationYear", GreaterThan, new SearchOperand("firstPublicationDate", ["album"]), DatePrecision: SearchDatePrecision.Year),
            EntityKind.Edition);

        Assert.Equal("Année d'édition est postérieure à la donnée Album › Date de première publication", Lines(criteria)[1]);
        Assert.NotNull(criteria.Find(".criteria-hole[data-data]"));
    }

    // A click on the line opens its panel, the line staying highlighted under it; every setting made there, on a copy.
    [Fact]
    public async Task AClickOnALine_OpensItsPanel_WithEverySettingOfTheCondition()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await OpenAsync(criteria, "Titre contient « pirate »");

        var panel = criteria.Find("dialog.side-panel");
        Assert.Equal("Condition", panel.GetAttribute("aria-label"));
        Assert.True(criteria.Find(".criteria-condition").HasAttribute("data-selected"));
        Assert.Equal(
            ["Donnée", "Comparaison"],
            panel.QuerySelectorAll(".criteria-panel-label").Select(Text));
        Assert.Equal("Titre", Text(panel.QuerySelector("#criteria-panel-data")!));
        Assert.Equal("contient", SelectedText(panel.QuerySelector("#criteria-panel-comparison")!));
        // What the condition is compared to, two tabs over its values (decision of the user, #768).
        Assert.Equal("Comparée à", panel.QuerySelector("[role=tablist]")!.GetAttribute("aria-label"));
        Assert.Equal(["Une valeur", "Une autre donnée"], panel.QuerySelectorAll("[role=tab]").Select(Text));
        Assert.Equal("true", panel.QuerySelector("#criteria-panel-against-value")!.GetAttribute("aria-selected"));
        Assert.Equal("criteria-panel-against-value", panel.QuerySelector("[role=tabpanel]")!.GetAttribute("aria-labelledby"));
        Assert.Equal("pirate", panel.QuerySelector("input.criteria-text")!.GetAttribute("value"));
        // Case and accents part of the comparison, each comparison of a text twice (decision of the user, #768).
        Assert.Equal(
            ["contient", "contient exactement", "ne contient pas", "ne contient pas exactement", "commence par", "commence exactement par"],
            panel.QuerySelectorAll("#criteria-panel-comparison option").Select(Text).Take(6));
        Assert.Equal(["Annuler", "Valider"], panel.QuerySelectorAll(".side-panel-actions .button").Select(Text));
    }

    // The criteria change only when the panel is validated; « Annuler » leaves them intact.
    [Fact]
    public async Task ThePanel_ChangesTheCriteriaOnlyOnceValidated()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await OpenAsync(criteria, "Titre contient « pirate »");
        await criteria.InputAsync("dialog input.criteria-text", "corsaire");
        await criteria.ChangeAsync("#criteria-panel-comparison", "Contains.exact");
        Assert.Equal("Titre contient « pirate »", Lines(criteria)[1]);
        await ActionAsync(criteria, "Annuler");

        Assert.Empty(criteria.FindAll("dialog"));
        Assert.Equal("Titre contient « pirate »", Lines(criteria)[1]);

        await OpenAsync(criteria, "Titre contient « pirate »");
        await criteria.InputAsync("dialog input.criteria-text", "corsaire");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Empty(criteria.FindAll("dialog"));
        Assert.Equal("Titre contient « corsaire »", Lines(criteria)[1]);
        await criteria.SubmitAsync("form.criteria");
        Assert.Equal(
            new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["corsaire"])]),
            Address().Criteria, ConditionComparer.Instance);
    }

    // « une condition »: a line « … » at the end of the group and its panel, the menu of its data open with it; nothing to validate
    // before a data is chosen.
    [Fact]
    public async Task AddingACondition_ALinePendingAndItsPanel_TheMenuOfItsDataOpen()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await criteria.ClickAsync("button[aria-label='Ajouter une condition']");

        Assert.Equal("et …", Read(criteria.Find(".criteria-pending").ParentElement!));
        Assert.True(criteria.Find("#criteria-data-menu").HasAttribute("data-open-with-dialog"));
        Assert.Equal("Choisir une donnée…", Text(criteria.Find("#criteria-panel-data")));
        Assert.True(criteria.Find("form.criteria-panel button[type=submit]").HasAttribute("disabled"));

        await ChooseAsync(criteria, "Tome");
        await criteria.InputAsync("dialog input.criteria-number", "3");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal(["Titre contient « pirate »", "et Tome est égal à 3"], Lines(criteria).Skip(1));
        Assert.Empty(criteria.FindAll(".criteria-pending"));
    }

    // The menu (decision of the user, #768): the data of the album, the record itself first and those every entity has last, its
    // linked records, a click on each going down into it, then its linked lists.
    [Fact]
    public async Task TheMenu_TheDataOfTheRecord_ItsLinkedRecords_ThenItsLinkedLists()
    {
        var criteria = Open();
        await criteria.ClickAsync("button[aria-label='Ajouter une condition']");

        var menu = criteria.Find("#criteria-data-menu");
        Assert.Equal("Album", Text(menu.QuerySelector(".criteria-menu-path")!));
        Assert.Equal(["Données de l'album", "Fiches liées", "Listes liées"], menu.QuerySelectorAll(".criteria-menu-head").Select(Text));
        var lists = menu.QuerySelectorAll(".criteria-menu-list");
        Assert.Equal(
            ["Album (la fiche elle-même)", "Titre", "Date de première publication", "Appréciation", "Possession", "Tome", "Hors-série", "Date de création"],
            lists[0].QuerySelectorAll("button").Select(Text));
        Assert.Equal(["Série"], lists[1].QuerySelectorAll("button").Select(Text));
        Assert.Equal(["Éditions", "Genres"], lists[2].QuerySelectorAll("button").Select(Text));
    }

    // Down into a linked record: its data, the path followed above them, whose first step goes back; a data chosen there is a condition
    // by its path.
    [Fact]
    public async Task ADataOfALinkedRecord_ChosenStepByStep_IsAConditionByItsPath()
    {
        var criteria = Open();
        await criteria.ClickAsync("button[aria-label='Ajouter une condition']");

        await DownAsync(criteria, "#criteria-data-menu", "Série");

        var menu = criteria.Find("#criteria-data-menu");
        Assert.Equal("Album › Série", Text(menu.QuerySelector(".criteria-menu-path")!));
        Assert.Equal("Revenir à «\u00A0Album\u00A0»", menu.QuerySelector(".criteria-menu-back")!.GetAttribute("aria-label"));
        Assert.Equal(["Données de la série"], menu.QuerySelectorAll(".criteria-menu-head").Select(Text));
        await ChooseAsync(criteria, "Titre");
        Assert.Equal("Série › Titre", Text(criteria.Find("#criteria-panel-data")));
        await criteria.InputAsync("dialog input.criteria-text", "brume");
        await criteria.SubmitAsync("form.criteria-panel");
        await criteria.SubmitAsync("form.criteria");

        Assert.Equal(
            new SearchGroup(SearchOperator.And,
                [new SearchCriterion("title", Contains, [""]), new SearchLink("series", new SearchCriterion("title", Contains, ["brume"]))]),
            Address().Criteria, ConditionComparer.Instance);
    }

    // A linked record itself, chosen at the head of its own data, once down into it (decision of the user, #768): a condition on the
    // link, which designates its records or says whether it is set.
    [Fact]
    public async Task ALinkedRecordItself_ChosenAtTheHeadOfItsData_IsAConditionOnTheLink()
    {
        var criteria = Open();
        await criteria.ClickAsync("button[aria-label='Ajouter une condition']");

        await DownAsync(criteria, "#criteria-data-menu", "Série");

        Assert.Equal("Série (la fiche elle-même)", Text(criteria.FindAll("#criteria-data-menu .criteria-menu-item")[0]));
        await ChooseAsync(criteria, "Série (la fiche elle-même)");
        Assert.Equal("Série", Text(criteria.Find("#criteria-panel-data")));
    }

    // The search at any depth, each result by its path, the shortest first.
    [Fact]
    public async Task TheSearchOfTheMenu_FindsTheDataAtAnyDepth_EachByItsPath()
    {
        var criteria = Open();
        await criteria.ClickAsync("button[aria-label='Ajouter une condition']");

        await criteria.InputAsync("#criteria-data-menu input[type=search]", "titre");

        Assert.Equal(["Titre", "Série › Titre"], criteria.FindAll("#criteria-data-menu .criteria-menu-item").Select(Text).Take(2));
        await criteria.InputAsync("#criteria-data-menu input[type=search]", "rien de tel");
        Assert.Equal("Aucune donnée ne correspond.", Text(criteria.Find(".criteria-menu-nothing")));
    }

    // A linked list chosen makes a block, empty (decision of the user, #750), whose conditions are added under it.
    [Fact]
    public async Task ALinkedListChosen_MakesABlock_WhoseConditionsAreAddedUnderIt()
    {
        var criteria = Open();
        await OpenAsync(criteria, "Titre contient …");

        await ChooseAsync(criteria, "Éditions");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal(["ont au moins une édition qui remplit toutes les conditions suivantes :"], Lines(criteria).Skip(1));
        await criteria.ClickAsync(() => criteria.FindAll("button[aria-label='Ajouter une condition']")[0]);
        await ChooseAsync(criteria, "Année d'édition");
        await criteria.SubmitAsync("form.criteria-panel");
        Assert.Equal("Année d'édition est égale à …", Lines(criteria)[2]);
        await criteria.SubmitAsync("form.criteria");
        Assert.Equal(
            new SearchGroup(SearchOperator.And,
                [new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", EqualTo, [""])]), new SearchQuantifier(SearchQuantifierKind.Any))]),
            Address().Criteria, ConditionComparer.Instance);
    }

    // The number of a linked list, set in its panel, several of them any of which will do; its field refuses a number saying « au
    // moins une » or « aucune » (fonctionnel/recherche-avancee/liens-entre-entites.md, decision of the user).
    [Fact]
    public async Task TheNumbersOfALinkedList_SetInItsPanel_TheFieldRefusingANumberSayingAtLeastOneOrNone()
    {
        var criteria = Open(new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Any)));

        await criteria.ClickAsync("button[aria-label='Nombre de «\u00A0Éditions\u00A0»']");
        Assert.Equal(["Donnée", "Nombre"], criteria.FindAll("dialog .criteria-panel-label").Select(Text));
        await criteria.ClickAsync(() => criteria.FindAll("dialog button").Single(b => Text(b) == "Ajouter un nombre"));
        Assert.Equal("1", criteria.Find("dialog .criteria-count").GetAttribute("min"));
        await criteria.ChangeAsync("dialog select[id$='-comparison']", nameof(GreaterThanOrEqualTo));
        Assert.Equal("2", criteria.Find("dialog .criteria-count").GetAttribute("min"));
        await criteria.InputAsync("dialog .criteria-count", "1");
        Assert.Equal("true", criteria.Find("dialog .criteria-count").GetAttribute("aria-invalid"));
        await criteria.InputAsync("dialog .criteria-count", "3");
        await criteria.ClickAsync(() => criteria.FindAll("dialog button").Single(b => Text(b) == "Ajouter un nombre"));
        await criteria.InputAsync(() => criteria.FindAll("dialog .criteria-count")[1], "1");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal("ont au moins 3 ou exactement 1 éditions qui remplissent toutes les conditions suivantes :", Lines(criteria)[1]);
        await criteria.SubmitAsync("form.criteria");
        Assert.Equal(
            new SearchGroup(SearchOperator.And,
            [
                new SearchGroup(SearchOperator.Or,
                [
                    new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["3"])),
                    new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, ["1"])),
                ]),
            ]),
            Address().Criteria, ConditionComparer.Instance);
    }

    // A record designated: its label in the plan, chosen in the panel by the choice of a record by its name.
    [Fact]
    public async Task TheRecordsDesignated_TheirLabelsInThePlan_ChosenByTheirNameInThePanel()
    {
        Designations((EntityKind.Album, AlbumOne, Album("Le Phare")), (EntityKind.Album, AlbumTwo, Album("La Grève")));

        var criteria = Open(new SearchCriterion("record", IsOneOf, [AlbumOne.ToString(), AlbumTwo.ToString()]));

        Assert.Equal("Album (la fiche elle-même) est l'un de Le Phare, La Grève", Lines(criteria)[1]);
        await OpenAsync(criteria, Lines(criteria)[1]);
        Assert.Equal(["Le Phare", "La Grève"], criteria.FindAll("dialog .tag-text").Select(Text));
        Assert.Equal("Ajouter un album", criteria.Find("dialog .add-to-list").GetAttribute("aria-label"));
    }

    // The labels are asked with the conditions that designate records only, whatever else the criteria hold.
    [Fact]
    public void TheLabelsOfTheRecordsDesignated_AreAskedWithTheConditionsThatDesignateThem()
    {
        Designations((EntityKind.Series, SeriesOne, new NameLabel("Les Veilleurs d'Ombrelune")));

        Open(new SearchGroup(SearchOperator.And,
            [new SearchCriterion("title", Contains, [""]), new SearchLink("series", new SearchCriterion("record", Is, [SeriesOne.ToString()]))]));

        var (_, _, body) = Assert.Single(_api.Written, write => write.Path == "/catalog/search/designations");
        var request = body.Deserialize<SearchDesignationsRequest>(Json)!;
        Assert.Equal(EntityKind.Album, request.Entity);
        Assert.Equal(
            new SearchGroup(SearchOperator.And, [new SearchLink("series", new SearchCriterion("record", Is, [SeriesOne.ToString()]))]),
            request.Criteria,
            ConditionComparer.Instance);
    }

    // A record that no longer exists is no longer designated, as the search finds nothing it would designate.
    [Fact]
    public void ARecordThatNoLongerExists_IsLeftOut()
    {
        Designations((EntityKind.Series, SeriesOne, new NameLabel("Capitaine Brume")));

        var criteria = Open(new SearchLink("series", new SearchCriterion("record", IsOneOf, [SeriesOne.ToString(), SeriesTwo.ToString()])));

        Assert.Equal("Série est Capitaine Brume", Lines(criteria)[1]);
    }

    // Compared to another data (visuel/recherche-avancee/recherche-avancee.md, #751, #768): the tab « Une autre donnée » puts a second field
    // « Donnée » in place of the value, its own menu offering the data that can be compared, through linked records only.
    [Fact]
    public async Task ComparedToAnotherData_ASecondFieldOfData_InPlaceOfTheValue()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", GreaterThan, ["2000"]));
        await OpenAsync(criteria, "Date de première publication est postérieure à 2000");

        await criteria.ClickAsync("#criteria-panel-against-data");

        Assert.Equal("Date de création", Text(criteria.Find("#criteria-panel-other")));
        Assert.Empty(criteria.FindAll("dialog .criteria-year"));
        Assert.Equal(["Données de l'album", "Fiches liées"], criteria.FindAll("#criteria-other-menu .criteria-menu-head").Select(Text));
        await DownAsync(criteria, "#criteria-other-menu", "Série");
        await criteria.ClickAsync(() => criteria.FindAll("#criteria-other-menu .criteria-menu-item").Single(b => Text(b) == "Date de création"));
        Assert.Equal("Série › Date de création", Text(criteria.Find("#criteria-panel-other")));
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal("Date de première publication est postérieure à la donnée Série › Date de création, à l'année", Lines(criteria)[1]);
        await criteria.SubmitAsync("form.criteria");
        Assert.Equal(
            new SearchGroup(SearchOperator.And,
                [new SearchDataComparison("firstPublicationDate", GreaterThan, new SearchOperand("createdAt", ["series"]), DatePrecision: SearchDatePrecision.Year)]),
            Address().Criteria, ConditionComparer.Instance);

        // The tab « Une valeur » finds the value kept.
        await OpenAsync(criteria, Lines(criteria)[1]);
        await criteria.ClickAsync("#criteria-panel-against-value");
        Assert.Equal("2000", criteria.Find("dialog .criteria-year").GetAttribute("value"));
    }

    // Two equal bounds say « égal à » (decision of the user, #768): the second then admits only what follows the first, and the
    // panel is not validated; two bounds the other way round are put in order, silently.
    [Fact]
    public async Task TwoEqualBounds_Refused_TwoBoundsTheOtherWayRound_PutInOrder()
    {
        var criteria = Open(new SearchCriterion("volumeNumber", Between, ["5", "5"]));
        await OpenAsync(criteria, "Tome est compris entre 5 et 5");

        var second = criteria.Find("#criteria-panel-value-1");
        Assert.Equal("6", second.GetAttribute("min"));
        Assert.Equal("true", second.GetAttribute("aria-invalid"));
        Assert.Equal("Les deux bornes sont égales.", Text(criteria.Find("#criteria-panel-bounds")));
        Assert.Equal("criteria-panel-bounds", second.GetAttribute("aria-describedby"));
        await criteria.SubmitAsync("form.criteria-panel");
        Assert.Single(criteria.FindAll("dialog.side-panel"));

        await criteria.InputAsync("#criteria-panel-value-1", "3");
        Assert.False(criteria.Find("#criteria-panel-value-1").HasAttribute("aria-invalid"));
        Assert.False(criteria.Find("#criteria-panel-value-1").HasAttribute("min"));
        Assert.Empty(criteria.FindAll("#criteria-panel-bounds"));
        await criteria.SubmitAsync("form.criteria-panel");
        Assert.Equal("Tome est compris entre 3 et 5", Lines(criteria)[1]);
    }

    // A yes or no in one click: two segments, « Oui » and « Non », radio buttons of the browser (decision of the user, #768).
    [Fact]
    public async Task AYesOrNo_ChosenInOneClick_BetweenTwoSegments()
    {
        var criteria = Open(new SearchCriterion("specialIssue", Is, ["true"]));
        await OpenAsync(criteria, "Hors-série est Oui");

        var options = criteria.FindAll("dialog .criteria-toggle input[type=radio]");
        Assert.Equal(["Oui", "Non"], criteria.FindAll("dialog .criteria-toggle-option").Select(Text));
        Assert.Equal([true, false], options.Select(option => option.HasAttribute("checked")));
        Assert.Empty(criteria.FindAll("dialog select.criteria-member"));

        await criteria.ChangeAsync("dialog .criteria-toggle input[value=false]", "false");
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal("Hors-série est Non", Lines(criteria)[1]);
    }

    [Fact]
    public async Task ADate_ItsPrecision_UpToThatItIsKnownTo_ThenItsValues()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", Between, ["2010", "2020"]));
        await OpenAsync(criteria, Lines(criteria)[1]);

        Assert.Equal(["à l'année", "au mois"], criteria.FindAll("dialog #criteria-panel-precision .criteria-toggle-option").Select(Text));
        Assert.Equal(["2010", "2020"], criteria.FindAll("dialog .criteria-year").Select(year => year.GetAttribute("value")));

        await criteria.ChangeAsync("#criteria-panel-precision-Month", nameof(SearchDatePrecision.Month));
        await criteria.SubmitAsync("form.criteria-panel");

        Assert.Equal("Date de première publication est comprise entre janvier 2010 et janvier 2020", Lines(criteria)[1]);
    }

    [Fact]
    public async Task TheComparisons_ThoseOfTheData_AgreedWithIt()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", Between, ["2010", "2020"]));
        await OpenAsync(criteria, Lines(criteria)[1]);

        Assert.Equal(
            [
                "est égale à", "est différente de", "est antérieure à", "est antérieure ou égale à", "est postérieure à",
                "est postérieure ou égale à", "est comprise entre", "n'est pas comprise entre", "est renseignée", "n'est pas renseignée",
            ],
            criteria.FindAll("#criteria-panel-comparison option").Select(Text));
    }

    // A link to a single record: what it tests of it, agreed with its name; no value for « est renseignée ».
    [Fact]
    public async Task ALinkToASingleRecord_WhatItTests_AgreedWithItsName()
    {
        var criteria = Open(new SearchNot(new SearchLink("series")));
        await OpenAsync(criteria, "Série n'est pas renseignée");

        Assert.Equal(["est l'une de", "n'est aucune de", "est renseignée", "n'est pas renseignée"], criteria.FindAll("#criteria-panel-comparison option").Select(Text));
        Assert.Equal(["Donnée", "Comparaison"], criteria.FindAll("dialog .criteria-panel-label").Select(Text));
    }

    [Fact]
    public async Task Conditions_AndNestedGroups_AreAddedAndRemoved()
    {
        var criteria = Open(new SearchCriterion("title", IsSet));

        await criteria.ClickAsync(() => criteria.FindAll("button[aria-label='Ajouter un groupe de conditions']")[0]);

        Assert.Equal(["Titre est renseigné", "et au moins une des conditions suivantes :", "Titre contient …"], Lines(criteria).Skip(1));
        await criteria.ClickAsync("button[aria-label='Retirer le groupe']");
        Assert.Equal(["Titre est renseigné", "Groupe retiré (1 condition)"], Lines(criteria).Skip(1));
        await criteria.ClickAsync("button[aria-label='Retirer la condition «\u00A0Titre\u00A0»']");
        Assert.Equal(["Condition retirée"], Lines(criteria).Skip(1));
    }

    // A group removed leaves in its place a line that restores it there, with all it holds, without confirmation.
    [Fact]
    public async Task ARemovedGroup_LeavesInItsPlaceALine_ThatRestoresItThere()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, ["pirate"]),
            new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["corsaire"]), new SearchCriterion("rating", IsSet)]),
            new SearchCriterion("rating", IsNotSet),
        ]));

        await criteria.ClickAsync("button[aria-label='Retirer le groupe']");

        var removed = criteria.Find(".criteria-removed");
        Assert.Equal("status", removed.GetAttribute("role"));
        // An arrow, as that of a tag or of a collection removed, named for assistive technologies and on hover.
        var restore = removed.QuerySelector("button")!;
        Assert.Equal(("Rétablir", "Rétablir"), (restore.GetAttribute("aria-label"), restore.GetAttribute("title")));
        Assert.NotNull(restore.QuerySelector("svg"));
        Assert.Equal(["Titre contient « pirate »", "Groupe retiré (2 conditions)", "et Appréciation n'est pas renseignée"], Lines(criteria).Skip(1));

        await criteria.ClickAsync(".criteria-removed button");

        Assert.Equal(6, Lines(criteria).Count);
        Assert.Equal("et au moins une des conditions suivantes :", Lines(criteria)[2]);
    }

    // A block removed leaves the line of a group removed, its head counted among its conditions.
    [Fact]
    public async Task ARemovedBlock_LeavesTheLineOfAGroup_ThatRestoresIt()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", IsSet),
            new SearchLink("editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", IsSet)]), new SearchQuantifier(SearchQuantifierKind.Any)),
        ]));

        await criteria.ClickAsync("button[aria-label='Retirer la condition «\u00A0Éditions\u00A0»']");

        Assert.Equal("Groupe retiré (2 conditions)", Lines(criteria)[2]);
        await criteria.ClickAsync(".criteria-removed button");
        Assert.Equal("Année d'édition est renseignée", Lines(criteria)[3]);
    }

    // Only the last removal is restored: the line goes at the next removal and at any other change of the criteria; a panel opened
    // then cancelled changes nothing.
    [Fact]
    public async Task OnlyTheLastRemoval_IsRestored_UntilTheCriteriaChange()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
            [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("rating", IsSet), new SearchCriterion("rating", IsNotSet)]));

        await criteria.ClickAsync("button[aria-label='Retirer la condition «\u00A0Titre\u00A0»']");
        await OpenAsync(criteria, "Appréciation est renseignée");
        await ActionAsync(criteria, "Annuler");
        Assert.Single(criteria.FindAll(".criteria-removed"));

        await criteria.ChangeAsync("#criteria-mode", nameof(GroupMode.Any));

        Assert.Empty(criteria.FindAll(".criteria-removed"));
    }

    // A value missing in the criteria searched: its hole signalled, as the search refused it.
    [Fact]
    public void AValueMissing_InTheCriteriaSearched_IsSignalled()
    {
        var criteria = Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Entity, EntityKind.Album)
            .Add(c => c.Criteria, new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, [""]), new SearchCriterion("rating", IsSet)]))
            .Add(c => c.Searched, true));

        Assert.Equal([true, false], criteria.FindAll(".criteria-condition").Select(line => line.HasAttribute("data-missing")));
        Assert.True(criteria.Find(".criteria-hole").HasAttribute("data-missing"));
    }

    [Fact]
    public async Task AnotherEntity_StartsANewSearch()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await criteria.ChangeAsync("#criteria-entity", nameof(EntityKind.Edition));

        Assert.Equal(["Rechercher des éditions qui remplissent toutes les conditions suivantes :", "Année d'édition est égale à …"], Lines(criteria));
        Assert.Equal(new AdvancedSearchAddress(EntityKind.Edition).Href(), criteria.Find(".criteria-clear").GetAttribute("href"));
    }

    // « Tout effacer » begins the criteria again even before any search, when its address is already that of the blank screen, to
    // which it leads, dropping the results of a last search.
    [Fact]
    public async Task ToutEffacer_BeginsTheCriteriaAgain_SearchedOrNot()
    {
        var criteria = Open(new SearchGroup(SearchOperator.Or,
            [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("volumeNumber", GreaterThan, ["3"])]));
        Services.GetRequiredService<NavigationManager>().NavigateTo(new AdvancedSearchAddress().Href());

        await criteria.ClickAsync(".criteria-clear");

        Assert.Equal(["Rechercher des albums qui remplissent toutes les conditions suivantes :", "Titre contient …"], Lines(criteria));
        Assert.EndsWith(new AdvancedSearchAddress().Href(), Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    // The plan says the criteria in sentences: no « En clair » on this screen (decision of the user, #768).
    [Fact]
    public void TheActions_RechercherOptimiserToutEffacer_WithoutEnClair()
    {
        var criteria = Open();

        Assert.Equal(["Rechercher", "Optimiser"], criteria.FindAll(".criteria-actions .button").Select(Text));
        Assert.Equal("Tout effacer", Text(criteria.Find(".criteria-actions .criteria-clear")));
    }

    [Fact]
    public void AnErrorOfTheSchema_IsPresentedInsteadOfTheCriteria()
    {
        _api.Failures["/catalog/search/schema"] = System.Net.HttpStatusCode.InternalServerError;

        var criteria = Open();

        Assert.Equal("technical", criteria.Find("[data-error-category]").GetAttribute("data-error-category"));
        Assert.Empty(criteria.FindAll("form.criteria"));
    }

    // The parameters of an interactive component travel in the message that starts its circuit, whose size the hub bounds: the
    // schema, read by the component itself, is none of them; the address gives the variable conditions, the saved search, its version and
    // whether the criteria are those searched, the screen whether it is that of the administration and, there, the address of the
    // list « Annuler » leads back to; that of a replay, the saved search replayed, read by the component itself, its digest, the values
    // of its variable conditions, and its name and description, which head the screen of the replay before the circuit has read it.
    [Fact]
    public void ItsParameters_AreThoseOfTheAddressOnly()
    {
        var parameters = typeof(AdvancedSearchCriteria).GetProperties()
            .Where(property => property.IsDefined(typeof(ParameterAttribute), inherit: true))
            .Select(property => property.Name)
            .Order();

        Assert.Equal(
            [
                nameof(AdvancedSearchCriteria.Administration), nameof(AdvancedSearchCriteria.Criteria), nameof(AdvancedSearchCriteria.Entity),
                nameof(AdvancedSearchCriteria.ListHref), nameof(AdvancedSearchCriteria.Replay), nameof(AdvancedSearchCriteria.ReplayDescription),
                nameof(AdvancedSearchCriteria.ReplayDigest), nameof(AdvancedSearchCriteria.ReplayName), nameof(AdvancedSearchCriteria.ReplayValues),
                nameof(AdvancedSearchCriteria.Saved), nameof(AdvancedSearchCriteria.Searched), nameof(AdvancedSearchCriteria.Variables), nameof(AdvancedSearchCriteria.Version),
            ],
            parameters);
    }

    [Fact]
    public void EveryLinkOfTheSchemaOfTheApi_HasAName()
    {
        // The keys of the API (Bdtheque.Api/Search/AdvancedSearchSchema.cs), which saved searches store: a key is never renamed.
        var texts = Services.GetRequiredService<CriteriaTexts>();
        var links = new Dictionary<EntityKind, string[]>
        {
            [EntityKind.Album] = ["series", "editions", "contributions", "genres", "ownGenres", "universes", "ownUniverses", "purchaseIntent"],
            [EntityKind.Series] = ["albums", "contributions", "publisher", "publisherCollection", "genres", "universes"],
            [EntityKind.Edition] = ["album", "publisher", "publisherCollection", "visuals", "purchaseIntent"],
            [EntityKind.Author] = ["contributions"],
            [EntityKind.Publisher] = ["collections", "editions", "series"],
            [EntityKind.PublisherCollection] = ["publisher", "editions", "series"],
            [EntityKind.Genre] = ["albums", "series"],
            [EntityKind.Universe] = ["parent", "children", "albums", "series"],
            [EntityKind.EditionVisual] = ["edition"],
            [EntityKind.PurchaseIntent] = ["album", "edition"],
            [EntityKind.Contribution] = ["author", "album", "series"],
        };

        Assert.All(
            links.SelectMany(entity => entity.Value.Select(link => (entity.Key, link))),
            link => Assert.True(texts.HasName(link.Key, new SearchLinkDescription(link.link, EntityKind.Album, false)), $"{link.Key}.{link.link}"));
        Assert.All(Enum.GetValues<EntityKind>().Where(links.ContainsKey), entity => Assert.NotEqual($"Entity.{entity}", texts.Entity(entity)));
    }

    [Fact]
    public void EveryDataOfTheSchemaOfTheApi_HasAName()
    {
        // The keys of the API (Bdtheque.Api/Search/AdvancedSearchSchema.cs), which saved searches store: a key is never renamed.
        var texts = Services.GetRequiredService<CriteriaTexts>();
        string[] common = ["createdAt", "modifiedAt"];
        var fields = new Dictionary<EntityKind, string[]>
        {
            [EntityKind.Album] =
            [
                "title", "sortKey", "manualSortKey", "initial", "type", "specialIssue", "volumeNumber", "startVolumeNumber", "endVolumeNumber",
                "firstPublicationDate", "summary", "personalNotes", "rating", "possession", "volumeNumber",
            ],
            [EntityKind.Series] =
            [
                "title", "sortKey", "manualSortKey", "initial", "status", "theoreticalVolumeCount", "complete", "excludeFromMissingVolumes",
                "excludeFromReleaseEstimates", "summary", "personalNotes", "templateBinding", "templateOrientation", "templateReadingDirection",
                "templateFormat", "templateCategory", "templateCondition", "templateColor",
            ],
            [EntityKind.Edition] =
            [
                "publicationYear", "isbn", "binding", "orientation", "readingDirection", "format", "pageCount", "category", "dedicated", "color",
                "condition", "acquisitionMode", "secondHand", "acquisitionDate", "acquisitionPrice", "free", "initialValue", "enteredCollectionAt",
                "spotlightCount", "personalReference", "personalNotes", "possession",
            ],
            [EntityKind.Author] = ["lastName", "firstName", "pseudonym", "biography", "nationality", "sortKey", "initial"],
            [EntityKind.Publisher] = ["name", "website"],
            [EntityKind.PublisherCollection] = ["name"],
            [EntityKind.Genre] = ["label"],
            [EntityKind.Universe] = ["name", "description"],
            [EntityKind.EditionVisual] = ["type", "displayOrder"],
            [EntityKind.PurchaseIntent] = ["targetsEdition"],
            [EntityKind.Contribution] = ["role"],
        };

        Assert.All(
            fields.SelectMany(entity => entity.Value.Concat(common).Select(field => (entity.Key, field))),
            data => Assert.True(texts.HasName(data.Key, data.field), $"{data.Key}.{data.field}"));
    }

    private static readonly Guid AlbumOne = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000001");
    private static readonly Guid AlbumTwo = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000002");
    private static readonly Guid SeriesOne = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000011");
    private static readonly Guid SeriesTwo = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000012");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static AlbumLabel Album(string title) => new(title, null, AlbumType.Regular, false, null, null, null);

    // The records the API labels, those that still exist among those the criteria designate.
    private void Designations(params (EntityKind Kind, Guid Id, RecordLabel Label)[] records) =>
        _api.Write = (method, path, _) => method == HttpMethod.Post && path == "/catalog/search/designations"
            ? Pages.FakeAdminApi.Json(records.Select(r => new SearchDesignation(r.Kind, r.Id, r.Label)).ToList())
            : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);

    private IRenderedComponent<AdvancedSearchCriteria> Open(SearchCondition? criteria = null, EntityKind entity = EntityKind.Album) =>
        Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Entity, entity)
            .Add(c => c.Criteria, criteria));

    private AdvancedSearchAddress Address() =>
        AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);

    // The panel of the condition whose line reads so.
    private static Task OpenAsync(IRenderedComponent<AdvancedSearchCriteria> criteria, string line) =>
        criteria.ClickAsync(() => criteria.FindAll(".criteria-sentence").Single(sentence => Read(sentence) == line));

    // A data chosen in the menu of the panel, among the entries it presents.
    private static Task ChooseAsync(IRenderedComponent<AdvancedSearchCriteria> criteria, string data) =>
        criteria.ClickAsync(() => criteria.FindAll("#criteria-data-menu .criteria-menu-item").Single(item => Text(item) == data));

    // Down into a linked record of a menu, by a click on its name.
    private static Task DownAsync(IRenderedComponent<AdvancedSearchCriteria> criteria, string menu, string record) =>
        criteria.ClickAsync(() => criteria.FindAll($"{menu} .criteria-menu-item").Single(item => Text(item) == record));

    private static Task ActionAsync(IRenderedComponent<AdvancedSearchCriteria> criteria, string action) =>
        criteria.ClickAsync(() => criteria.FindAll("dialog .button").Single(button => Text(button) == action));

    // Each line of the plan as it reads: its words, each list by the option chosen.
    private static List<string> Lines(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        [.. criteria.FindAll(".criteria-plan .criteria-line").Select(Read)];

    // An element as it reads, a list by the option chosen, a button reduced to an icon by nothing.
    private static string Read(IElement element)
    {
        static IEnumerable<string> Words(INode node) => node switch
        {
            IElement { LocalName: "select" } select => [Text(select.QuerySelector("option[selected]") ?? select.QuerySelector("option")!)],
            IElement { LocalName: "svg" } => [],
            IElement child => child.ChildNodes.SelectMany(Words),
            _ => [node.TextContent],
        };

        return string.Join(' ', string.Concat(Words(element)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Replace(" ,", ",", StringComparison.Ordinal);
    }

    private static string SelectedText(IElement select) =>
        Text(select.QuerySelector("option[selected]") ?? select.QuerySelector("option")!);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
