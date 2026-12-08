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
/// The criteria of the advanced search, built in the terms of the business (fonctionnel/recherche-avancee/recherche-avancee.md):
/// the entity, the groups and their mode, each condition a data, its comparison agreed with it, and its values; the search leads
/// to the address of the criteria built. Told apart by role, label and text, never by appearance.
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
        // The focus given to the line of a removal.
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

        Assert.Equal("albums", SelectedText(criteria.Find("#criteria-entity")));
        Assert.Equal("Albums qui remplissent toutes les conditions suivantes", HeadText(criteria.Find(".criteria-group-head")));
        var rule = Assert.Single(criteria.FindAll(".criteria-rule"));
        Assert.Equal(("Titre", "contient"), (SelectedText(rule.QuerySelector(".criteria-field")!), SelectedText(rule.QuerySelector(".criteria-comparison")!)));
    }

    // « En clair » opens what the criteria presented retain, built or not searched, in a panel over them that leaves them as they
    // are (visuel/recherche-avancee/recherche-avancee.md); « Fermer » closes it.
    [Fact]
    public async Task EnClair_OpensTheExplanationOfTheCriteriaPresented_InAPanelOverThem()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, ["pirate"])]));
        Assert.Empty(criteria.FindAll(".side-panel"));
        await criteria.ClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(button => Text(button) == "En clair"));

        var panel = criteria.Find("dialog.side-panel");
        Assert.Equal("En clair", Text(panel.QuerySelector(".side-panel-title")!));
        Assert.Equal("Cette recherche retient les albums :", Text(panel.QuerySelector(".criteria-clear-lead")!));
        Assert.Equal(["dont le titre contient « pirate »."], panel.QuerySelectorAll(".criteria-clear-lines > li").Select(Text));
        Assert.Single(criteria.FindAll(".criteria-rule"));

        await criteria.ClickAsync(() => criteria.FindAll(".side-panel-actions .button").Single(button => Text(button) == "Fermer"));
        Assert.Empty(criteria.FindAll(".side-panel"));
    }

    [Fact]
    public void TheEntities_ThoseOfTheSchema_InTheSingleOrderOfTheTypes()
    {
        var options = Open().FindAll("#criteria-entity option").Select(Text);

        Assert.Equal(["séries", "albums", "éditions", "genres"], options);
    }

    // In two parts: the data of the entity, the record itself first, those every entity has last; then its linked records.
    [Fact]
    public void TheData_ThoseOfTheEntity_TheRecordItselfFirst_ThenItsLinkedRecords()
    {
        var parts = Open().FindAll(".criteria-field optgroup");

        Assert.Equal(["Données de l'album", "Fiches liées"], parts.Select(part => part.GetAttribute("label")));
        Assert.Equal(
            [
                "Album (la fiche elle-même)", "Titre", "Date de première publication", "Appréciation", "Possession", "Tome",
                "Hors-série", "Date de création",
            ],
            parts[0].QuerySelectorAll("option").Select(Text));
        Assert.Equal(["Série", "Éditions", "Genres"], parts[1].QuerySelectorAll("option").Select(Text));
    }

    [Fact]
    public void TheRecordItself_ItsRecordsDesignated_AsTags()
    {
        Designations((EntityKind.Album, AlbumOne, Album("Le Phare")), (EntityKind.Album, AlbumTwo, Album("La Grève")));

        var criteria = Open(new SearchCriterion("record", IsOneOf, [AlbumOne.ToString(), AlbumTwo.ToString()]));

        Assert.Equal("Album (la fiche elle-même)", SelectedText(criteria.Find(".criteria-field")));
        Assert.Equal(["est l'un de", "n'est aucun de"], criteria.FindAll(".criteria-comparison option").Select(Text));
        Assert.Equal(["Le Phare", "La Grève"], criteria.FindAll(".criteria-values .tag-text").Select(Text));
        Assert.Equal("Ajouter un album", criteria.Find(".criteria-values .record-tags-add").GetAttribute("aria-label"));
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

    [Fact]
    public void WithoutRecordDesignated_NoLabelIsAsked()
    {
        Open(new SearchCriterion("title", Contains, ["pirate"]));

        Assert.DoesNotContain(_api.Written, write => write.Path == "/catalog/search/designations");
    }

    // A record that no longer exists is no longer designated, as the search finds nothing it would designate.
    [Fact]
    public void ARecordThatNoLongerExists_IsLeftOut()
    {
        Designations((EntityKind.Series, SeriesOne, new NameLabel("Capitaine Brume")));

        var criteria = Open(new SearchLink("series", new SearchCriterion("record", IsOneOf, [SeriesOne.ToString(), SeriesTwo.ToString()])));

        Assert.Equal(["Capitaine Brume"], criteria.FindAll(".criteria-values .tag-text").Select(Text));
        Assert.Equal("est", SelectedText(criteria.Find(".criteria-comparison")));
    }

    // A link to a single record that may be missing: its records designated, whether it is set, or conditions on its data.
    [Fact]
    public void ALinkToASingleRecord_WhatItTests_AgreedWithItsName()
    {
        var criteria = Open(new SearchNot(new SearchLink("series")));

        Assert.Equal("Série", SelectedText(criteria.Find(".criteria-field")));
        Assert.Empty(criteria.FindAll(".criteria-quantifier"));
        Assert.Equal(
            [
                "est l'une de", "n'est aucune de", "est renseignée", "n'est pas renseignée", "remplit toutes les conditions",
                "remplit au moins une condition", "ne remplit aucune condition",
            ],
            criteria.FindAll(".criteria-comparison option").Select(Text));
        Assert.Equal("n'est pas renseignée", SelectedText(criteria.Find(".criteria-comparison")));
        Assert.Empty(criteria.Find(".criteria-values").Children);
    }

    // A link to several records, a block (fonctionnel/recherche-avancee/liens-entre-entites.md): its path, its name as text, its
    // numbers, then the conditions its records fulfil, whose data are those of the linked record, with its own linked records.
    [Fact]
    public void ALinkToSeveralRecords_ABlock_ItsNameItsNumbersThenItsConditions()
    {
        var criteria = Open(new SearchLink(
            "editions",
            new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", EqualTo, ["2000"])]),
            new SearchQuantifier(SearchQuantifierKind.Count, GreaterThanOrEqualTo, ["3"])));

        var block = criteria.Find(".criteria-group[data-nested]");
        Assert.Equal("Chemin : Album › Éditions", Text(block.QuerySelector(".criteria-path")!));
        var head = block.QuerySelector(".criteria-group-head")!;
        Assert.Equal("Éditions", Text(head.QuerySelector(".criteria-link-name")!));
        Assert.Null(head.QuerySelector("select"));
        Assert.Equal("Retirer la condition « Éditions »", head.QuerySelector(".criteria-remove")!.GetAttribute("aria-label"));

        var count = Assert.Single(block.QuerySelectorAll(".criteria-count-line"));
        Assert.Equal("Nombre", Text(count.QuerySelector(".criteria-count-lead")!));
        Assert.Equal("supérieur ou égal à", SelectedText(count.QuerySelector(".criteria-count-comparison")!));
        Assert.Equal("3", count.QuerySelector(".criteria-count")!.GetAttribute("value"));
        Assert.Equal("Qui remplissent toutes les conditions suivantes", HeadText(block.QuerySelector(".criteria-conditions-head")!));

        var rule = Assert.Single(block.QuerySelectorAll(".criteria-rule"));
        var parts = rule.QuerySelectorAll(".criteria-field optgroup");
        Assert.Equal(["Données de l'édition", "Fiches liées"], parts.Select(part => part.GetAttribute("label")));
        Assert.Equal(["Année d'édition", "Prix d'acquisition"], parts[0].QuerySelectorAll("option").Select(Text));
        Assert.Equal(["Album"], parts[1].QuerySelectorAll("option").Select(Text));
        Assert.Equal(["Nombre"], block.QuerySelectorAll(".criteria-link-part > .criteria-group-add .criteria-add").Select(Text));
    }

    // The records of a link to several are designated in its conditions, by « la fiche elle-même ».
    [Fact]
    public void TheRecordsOfALinkToSeveral_AreDesignatedInItsConditions()
    {
        Designations((EntityKind.Genre, GenreOne, new NameLabel("Aventure")), (EntityKind.Genre, GenreTwo, new NameLabel("Piraterie")));

        var criteria = Open(new SearchLink(
            "genres",
            new SearchGroup(SearchOperator.And, [new SearchCriterion("record", IsOneOf, [GenreOne.ToString(), GenreTwo.ToString()])]),
            new SearchQuantifier(SearchQuantifierKind.Any)));

        Assert.Empty(criteria.FindAll(".criteria-count-line"));
        Assert.Equal("Genre (la fiche elle-même)", SelectedText(criteria.Find(".criteria-link-part .criteria-field")));
        Assert.Equal(["Aventure", "Piraterie"], criteria.FindAll(".criteria-values .tag-text").Select(Text));
        Assert.Equal("Ajouter un genre", criteria.Find(".criteria-values .record-tags-add").GetAttribute("aria-label"));
    }

    // Nothing added that the user did not choose (decision of the user, #750): « + Nombre » and « + Conditions » add them, the
    // latter once only.
    [Fact]
    public async Task ChoosingALinkToSeveralRecords_AddsNeitherNumberNorCondition()
    {
        var criteria = Open();

        await criteria.ChangeAsync(".criteria-field", "link:editions");

        Assert.Empty(criteria.FindAll(".criteria-group[data-nested] .criteria-rule"));
        Assert.Empty(criteria.FindAll(".criteria-count-line"));
        Assert.Equal(["Nombre", "Conditions"], criteria.FindAll(".criteria-link-part > .criteria-group-add .criteria-add").Select(Text));

        await criteria.ClickAsync("button[aria-label='Ajouter des conditions sur « Éditions »']");

        Assert.Equal("Année d'édition", SelectedText(criteria.Find(".criteria-link-part .criteria-rule .criteria-field")));
        Assert.Equal(["Nombre"], criteria.FindAll(".criteria-link-part > .criteria-group-add .criteria-add").Select(Text));
    }

    // A number is compared as any number, « égal à » first; the next ones read « ou Nombre ».
    [Fact]
    public async Task TheNumbersOfALink_ComparedAsNumbers_TheNextOnesReadOr()
    {
        var criteria = Open(new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Any)));

        await criteria.ClickAsync("button[aria-label='Ajouter un nombre de « Éditions »']");

        Assert.Equal(
            ["égal à", "différent de", "inférieur à", "inférieur ou égal à", "supérieur à", "supérieur ou égal à", "compris entre", "non compris entre"],
            criteria.FindAll(".criteria-count-comparison option").Select(Text));
        Assert.Equal("égal à", SelectedText(criteria.Find(".criteria-count-comparison")));

        await criteria.ClickAsync("button[aria-label='Ajouter un nombre de « Éditions »']");
        await criteria.ChangeAsync(() => criteria.FindAll(".criteria-count-comparison")[1], nameof(Between));

        Assert.Equal(["Nombre", "ou Nombre"], criteria.FindAll(".criteria-count-lead").Select(Text));
        Assert.Equal(3, criteria.FindAll(".criteria-count").Count);

        await criteria.ClickAsync(() => criteria.FindAll("button[aria-label='Retirer le nombre de « Éditions »']")[0]);

        Assert.Equal(["Nombre"], criteria.FindAll(".criteria-count-lead").Select(Text));
    }

    // fonctionnel/recherche-avancee/liens-entre-entites.md: a number that says « au moins un » is not admitted, the field refusing
    // it (decision of the user), nor one that says « aucun » (#752): its least value follows the comparison, a smaller one puts it in error.
    [Fact]
    public async Task TheFieldOfTheNumber_RefusesANumberSayingAtLeastOneOrNone()
    {
        var criteria = Open(new SearchLink("editions", null, new SearchQuantifier(SearchQuantifierKind.Any)));
        await criteria.ClickAsync("button[aria-label='Ajouter un nombre de « Éditions »']");
        Assert.Equal("1", criteria.Find(".criteria-count").GetAttribute("min"));

        await criteria.ChangeAsync(".criteria-count-comparison", nameof(GreaterThanOrEqualTo));

        Assert.Equal("2", criteria.Find(".criteria-count").GetAttribute("min"));
        await criteria.InputAsync(".criteria-count", "1");
        Assert.Equal("true", criteria.Find(".criteria-count").GetAttribute("aria-invalid"));
        await criteria.InputAsync(".criteria-count", "2");
        Assert.False(criteria.Find(".criteria-count").HasAttribute("aria-invalid"));

        await criteria.ChangeAsync(".criteria-count-comparison", nameof(NotBetween));

        Assert.Equal(["0", "1"], criteria.FindAll(".criteria-count").Select(c => c.GetAttribute("min")));
    }

    // Each link chosen in a block nests the next block in it, its path one step longer, tinted every other level.
    [Fact]
    public void ABlockInABlock_ItsPathOneStepLonger()
    {
        var criteria = Open(new SearchLink(
            "editions",
            new SearchLink("album", new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", IsSet)])),
            new SearchQuantifier(SearchQuantifierKind.Any)));

        Assert.Equal(
            ["Chemin : Album › Éditions", "Chemin : Album › Éditions › Album"],
            criteria.FindAll(".criteria-path").Select(Text));
        Assert.Equal([true, false], criteria.FindAll(".criteria-group[data-nested]").Select(group => group.HasAttribute("data-tinted")));
        Assert.Equal("remplit au moins une condition", SelectedText(criteria.Find(".criteria-link-head .criteria-comparison")));
    }

    [Fact]
    public async Task ChoosingALinkedRecord_MakesTheConditionOneOnIt_AndBack()
    {
        var criteria = Open();
        await criteria.ChangeAsync(".criteria-field", "link:series");
        await criteria.ChangeAsync(".criteria-comparison", nameof(LinkTest.Any));

        var head = criteria.Find(".criteria-group[data-nested] > .criteria-group-head");
        Assert.Equal("remplit au moins une condition", SelectedText(head.QuerySelector(".criteria-comparison")!));
        Assert.Equal("Titre", SelectedText(criteria.Find(".criteria-group[data-nested] .criteria-rule .criteria-field")));

        await criteria.ChangeAsync(".criteria-group[data-nested] > .criteria-group-head .criteria-field", "title");

        Assert.Empty(criteria.FindAll(".criteria-group[data-nested]"));
        Assert.Equal("Titre", SelectedText(criteria.Find(".criteria-rule .criteria-field")));
    }

    [Fact]
    public async Task AnotherTest_OfALink_PutsItsBlockOrItsRecords()
    {
        var criteria = Open();
        await criteria.ChangeAsync(".criteria-field", "link:series");
        Assert.Equal("est l'une de", SelectedText(criteria.Find(".criteria-comparison")));
        Assert.Equal("Ajouter une série", criteria.Find(".criteria-values .record-tags-add").GetAttribute("aria-label"));

        await criteria.ChangeAsync(".criteria-comparison", nameof(LinkTest.Any));

        Assert.Equal("Chemin : Album › Série", Text(criteria.Find(".criteria-group[data-nested] .criteria-path")));
        Assert.Equal("Titre", SelectedText(criteria.Find(".criteria-group[data-nested] .criteria-rule .criteria-field")));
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

        await criteria.ClickAsync("button[aria-label='Retirer la condition « Éditions »']");

        Assert.Equal("Groupe retiré (2 conditions) Rétablir", Text(criteria.Find(".criteria-removed")));

        await criteria.ClickAsync(".criteria-removed button");

        Assert.Equal(["criteria-rule", "criteria-group"], RootChildren(criteria));
    }

    // The conditions on the records of a link to several, removed by their cross, leave the line of a group removed.
    [Fact]
    public async Task TheRemovedConditionsOfALink_LeaveTheLineOfAGroup_ThatRestoresThem()
    {
        var criteria = Open(new SearchLink(
            "editions", new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", IsSet)]), new SearchQuantifier(SearchQuantifierKind.Any)));

        await criteria.ClickAsync("button[aria-label='Retirer les conditions sur « Éditions »']");

        Assert.Empty(criteria.FindAll(".criteria-conditions-head"));
        Assert.Equal("Groupe retiré (1 condition) Rétablir", Text(criteria.Find(".criteria-link-part .criteria-removed")));

        await criteria.ClickAsync(".criteria-removed button");

        Assert.Equal("Année d'édition", SelectedText(criteria.Find(".criteria-link-part .criteria-rule .criteria-field")));
    }

    // Several numbers, any of which will do: a link « un nombre » for each, joined by OR, each with the conditions.
    [Fact]
    public async Task TheSearch_LeadsToTheAddressOfTheConditionsOnTheLinkedRecords()
    {
        var criteria = Open();
        await criteria.ChangeAsync(".criteria-field", "link:editions");
        await criteria.ClickAsync("button[aria-label='Ajouter un nombre de « Éditions »']");
        await criteria.InputAsync(".criteria-count", "2");
        await criteria.ClickAsync("button[aria-label='Ajouter un nombre de « Éditions »']");
        await criteria.InputAsync(() => criteria.FindAll(".criteria-count")[1], "4");
        await criteria.ClickAsync("button[aria-label='Ajouter des conditions sur « Éditions »']");
        await criteria.ChangeAsync(".criteria-link-part .criteria-rule .criteria-comparison", nameof(IsSet));

        await criteria.SubmitAsync("form");

        var address = AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        var conditions = new SearchGroup(SearchOperator.And, [new SearchCriterion("publicationYear", IsSet)]);
        Assert.Equal(
            new SearchGroup(SearchOperator.And,
            [
                new SearchGroup(SearchOperator.Or,
                [
                    new SearchLink("editions", conditions, new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, ["2"])),
                    new SearchLink("editions", conditions, new SearchQuantifier(SearchQuantifierKind.Count, EqualTo, ["4"])),
                ]),
            ]),
            address.Criteria,
            ConditionComparer.Instance);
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
    public void TheComparisons_ThoseOfTheData_AgreedWithIt()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", Between, ["2010", "2020"]));

        var comparisons = criteria.FindAll(".criteria-comparison option").Select(Text);

        Assert.Equal(
            [
                "est égale à", "est différente de", "est antérieure à", "est antérieure ou égale à", "est postérieure à",
                "est postérieure ou égale à", "est comprise entre", "n'est pas comprise entre", "est renseignée", "n'est pas renseignée",
            ],
            comparisons);
    }

    [Fact]
    public async Task ADate_ItsPrecision_UpToThatItIsKnownTo_ThenItsValues()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", Between, ["2010", "2020"]));

        Assert.Equal(["à l'année", "au mois"], criteria.FindAll(".criteria-precision option").Select(Text));
        Assert.Equal(["2010", "2020"], criteria.FindAll(".criteria-year").Select(year => year.GetAttribute("value")));
        Assert.Equal("et", Text(criteria.Find(".criteria-and")));

        await criteria.ChangeAsync(".criteria-precision", nameof(SearchDatePrecision.Month));

        Assert.Equal(["janvier", "janvier"], criteria.FindAll(".criteria-month select").Select(SelectedText));
        Assert.Equal(["2010", "2020"], criteria.FindAll(".criteria-year").Select(year => year.GetAttribute("value")));
    }

    [Fact]
    public void AText_ItsValue_AndWhetherCaseAndAccentsAreRespected()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"], MatchCaseAndAccents: true));

        Assert.Equal("pirate", criteria.Find(".criteria-text").GetAttribute("value"));
        var check = criteria.Find(".criteria-check");
        Assert.Equal("Respecter majuscules et accents", Text(check));
        Assert.True(check.QuerySelector("input")!.HasAttribute("checked"));
    }

    [Fact]
    public async Task SeveralMembers_AsRemovableTags_ThenTheListOfTheOthers()
    {
        var criteria = Open(new SearchCriterion("possession", IsNoneOf, ["OutsideCollection"]));

        Assert.Equal("n'est aucune de", SelectedText(criteria.Find(".criteria-comparison")));
        Assert.Equal(["Catalogué"], criteria.FindAll(".criteria-values .tag-text").Select(Text));
        Assert.Equal(["Ajouter", "Possédé", "Intention"], criteria.FindAll(".criteria-values select option").Select(Text));

        await criteria.ChangeAsync(".criteria-values select", "InCollection");
        await criteria.ClickAsync(".criteria-values .tag button");

        Assert.Equal(["Possédé"], criteria.FindAll(".criteria-values .tag-text").Select(Text));
    }

    [Fact]
    public void ABoolean_IsOuiOrNon()
    {
        var criteria = Open(new SearchCriterion("specialIssue", Is, ["true"]));

        Assert.Equal(["Choisir…", "Oui", "Non"], criteria.FindAll(".criteria-member option").Select(Text));
        Assert.Equal("Oui", SelectedText(criteria.Find(".criteria-member")));
    }

    [Fact]
    public void AComparisonWithoutValue_HasNoControlOfValue()
    {
        var criteria = Open(new SearchCriterion("title", IsNotSet));

        Assert.Empty(criteria.Find(".criteria-values").Children);
    }

    [Fact]
    public async Task AnotherData_ItsComparisonsAndValues()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await criteria.ChangeAsync(".criteria-field", "volumeNumber");

        Assert.Equal("est égal à", SelectedText(criteria.Find(".criteria-comparison")));
        Assert.Equal("number", criteria.Find(".criteria-values input").GetAttribute("type"));
    }

    // Compared to another data (visuel/recherche-avancee/recherche-avancee.md, #751): the list « comparée à », then one list per link
    // followed, which read as the path, no other line recalling it.
    [Fact]
    public void AComparisonToTheDataOfALinkedRecord_ItsListsReadAsThePath()
    {
        var criteria = Open(
            new SearchDataComparison("publicationYear", GreaterThan, new SearchOperand("firstPublicationDate", ["album"]), DatePrecision: SearchDatePrecision.Year),
            EntityKind.Edition);

        var lists = criteria.FindAll(".criteria-other");
        Assert.Equal(["Album", "Date de première publication"], lists.Select(SelectedText));
        Assert.Equal(["une valeur", "Album"], lists[0].QuerySelectorAll("option").Select(Text));
        Assert.Equal(["Comparer « Année d'édition » à", "Donnée de « Album »"], lists.Select(list => Text(criteria.Find($"label[for='{list.Id}']"))));
        // A year of edition compared at the year only, the precision both dates are known to: no choice; no value, no path.
        Assert.Empty(criteria.FindAll(".criteria-precision, .criteria-year, .criteria-path"));
    }

    [Fact]
    public async Task AnotherDataChosen_ReplacesTheValues_ThatUneValeurBringsBack()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", GreaterThan, ["2000"]));
        Assert.Equal("une valeur", SelectedText(criteria.Find(".criteria-other")));

        await criteria.ChangeAsync(".criteria-other", "createdAt");

        Assert.Empty(criteria.FindAll(".criteria-year"));
        Assert.Equal(["à l'année", "au mois"], criteria.FindAll(".criteria-precision option").Select(Text));

        await criteria.ChangeAsync(".criteria-other", "");

        Assert.Equal("2000", criteria.Find(".criteria-year").GetAttribute("value"));
    }

    [Fact]
    public async Task ALinkChosen_AddsTheListOfTheRecordItLeadsTo_AndTheSearchComparesTheTwoData()
    {
        var criteria = Open(new SearchCriterion("firstPublicationDate", GreaterThan, ["2000"]));

        await criteria.ChangeAsync(".criteria-other", "link:series");
        await criteria.SubmitAsync("form");

        var lists = criteria.FindAll(".criteria-other");
        Assert.Equal(["Série", "Date de création"], lists.Select(SelectedText));
        Assert.Equal(["Date de création"], lists[1].QuerySelectorAll("option").Select(Text));
        var address = AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        Assert.Equal(
            new SearchGroup(SearchOperator.And,
                [new SearchDataComparison("firstPublicationDate", GreaterThan, new SearchOperand("createdAt", ["series"]), DatePrecision: SearchDatePrecision.Year)]),
            address.Criteria,
            ConditionComparer.Instance);
    }

    [Fact]
    public async Task Conditions_AndNestedGroups_AreAddedAndRemoved()
    {
        var criteria = Open(new SearchCriterion("title", IsSet));

        await criteria.ClickAsync("button[aria-label='Ajouter un groupe de conditions']");
        var nested = criteria.Find(".criteria-group[data-nested]");
        Assert.Equal("Au moins une des conditions suivantes", HeadText(nested.QuerySelector(".criteria-group-head")!));
        Assert.Single(nested.QuerySelectorAll(".criteria-rule"));

        await criteria.ClickAsync(".criteria-body > .criteria-group > .criteria-group-add button[aria-label='Ajouter une condition']");
        Assert.Equal(3, criteria.FindAll(".criteria-rule").Count);

        await RemoveGroupAsync(criteria);
        Assert.Empty(criteria.FindAll(".criteria-group[data-nested]"));
        await criteria.ClickAsync("button[aria-label='Retirer la condition « Titre »']");
        Assert.Single(criteria.FindAll(".criteria-rule"));
    }

    // The removal of a group, a link at the end of its head rather than a cross among those of the conditions; a group removed
    // leaves a line in its place that restores it there, with all it holds, without confirmation.
    [Fact]
    public async Task ARemovedGroup_LeavesInItsPlaceALine_ThatRestoresItThere()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", Contains, ["pirate"]),
            new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["corsaire"]), new SearchCriterion("rating", IsSet)]),
            new SearchCriterion("rating", IsNotSet),
        ]));
        var head = criteria.Find(".criteria-group[data-nested] > .criteria-group-head");
        Assert.Equal("Retirer le groupe", Text(head.Children[^1]));

        await RemoveGroupAsync(criteria);

        Assert.Empty(criteria.FindAll(".criteria-group[data-nested]"));
        var removed = criteria.Find(".criteria-body > .criteria-group > .criteria-removed");
        Assert.Equal("status", removed.GetAttribute("role"));
        Assert.Equal("Groupe retiré (2 conditions) Rétablir", Text(removed));
        Assert.Equal(["criteria-rule", "criteria-removed", "criteria-rule"], RootChildren(criteria));

        await criteria.ClickAsync(".criteria-removed button");

        Assert.Empty(criteria.FindAll(".criteria-removed"));
        Assert.Equal(["criteria-rule", "criteria-group", "criteria-rule"], RootChildren(criteria));
        Assert.Equal(2, criteria.FindAll(".criteria-group[data-nested] .criteria-rule").Count);
    }

    [Fact]
    public async Task ARemovedCondition_LeavesInItsPlaceALine_ThatRestoresIt()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("rating", IsSet)]));

        await criteria.ClickAsync("button[aria-label='Retirer la condition « Titre »']");

        Assert.Equal("Condition retirée Rétablir", Text(criteria.Find(".criteria-removed")));
        Assert.Equal(["criteria-removed", "criteria-rule"], RootChildren(criteria));

        await criteria.ClickAsync(".criteria-removed button");

        Assert.Equal("pirate", criteria.Find(".criteria-text").GetAttribute("value"));
        Assert.Equal(["criteria-rule", "criteria-rule"], RootChildren(criteria));
    }

    // Only the last removal is restored: the line goes at the next removal, at any other change of the criteria.
    [Fact]
    public async Task OnlyTheLastRemoval_IsRestored_UntilTheCriteriaChange()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
            [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("rating", IsSet), new SearchCriterion("rating", IsNotSet)]));

        await criteria.ClickAsync("button[aria-label='Retirer la condition « Titre »']");
        await criteria.ClickAsync("button[aria-label='Retirer la condition « Appréciation »']");

        Assert.Single(criteria.FindAll(".criteria-removed"));
        Assert.Equal(["criteria-removed", "criteria-rule"], RootChildren(criteria));

        await criteria.ChangeAsync(".criteria-group-head select", nameof(GroupMode.Any));

        Assert.Empty(criteria.FindAll(".criteria-removed"));
    }

    // « En clair » opened and closed is a reading, no change of the criteria: the last removal is still restored.
    [Fact]
    public async Task TheExplanation_OpenedThenClosed_LeavesTheLastRemovalToRestore()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And, [new SearchCriterion("title", Contains, ["pirate"]), new SearchCriterion("rating", IsSet)]));
        await criteria.ClickAsync("button[aria-label='Retirer la condition « Titre »']");

        await criteria.ClickAsync(() => criteria.FindAll(".criteria-actions .button").Single(button => Text(button) == "En clair"));
        Assert.Single(criteria.FindAll(".criteria-removed"));
        await criteria.ClickAsync(() => criteria.FindAll(".side-panel-actions .button").Single(button => Text(button) == "Fermer"));

        Assert.Single(criteria.FindAll(".criteria-removed"));
        await criteria.ClickAsync(".criteria-removed button");
        Assert.Equal("pirate", criteria.Find(".criteria-text").GetAttribute("value"));
    }

    // A nested group tinted every other level, the others on the surface of the block: a condition after a nested group reads
    // on the ground of its own group.
    [Fact]
    public void NestedGroups_AreTintedEveryOtherLevel()
    {
        var criteria = Open(new SearchGroup(SearchOperator.And,
        [
            new SearchGroup(SearchOperator.Or,
            [
                new SearchGroup(SearchOperator.And, [new SearchGroup(SearchOperator.Or, [new SearchCriterion("rating", IsSet)])]),
                new SearchCriterion("title", IsSet),
            ]),
        ]));

        Assert.Equal(
            [true, false, true],
            criteria.FindAll(".criteria-group[data-nested]").Select(group => group.HasAttribute("data-tinted")));
    }
    [Fact]
    public async Task TheSearch_LeadsToTheAddressOfTheCriteriaBuilt()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));
        await criteria.ChangeAsync(".criteria-group-head select", nameof(GroupMode.None));
        await criteria.InputAsync(".criteria-text", "corsaire");

        await criteria.SubmitAsync("form");

        var address = AdvancedSearchAddress.Parse(new Uri(Services.GetRequiredService<NavigationManager>().Uri).Query);
        Assert.Equal(EntityKind.Album, address.Entity);
        Assert.Equal(
            new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("title", Contains, ["corsaire"])])),
            address.Criteria,
            ConditionComparer.Instance);
    }

    [Fact]
    public async Task AnotherEntity_StartsANewSearch()
    {
        var criteria = Open(new SearchCriterion("title", Contains, ["pirate"]));

        await criteria.ChangeAsync("#criteria-entity", nameof(EntityKind.Edition));

        Assert.Equal("Éditions qui remplissent toutes les conditions suivantes", HeadText(criteria.Find(".criteria-group-head")));
        Assert.Equal("Année d'édition", SelectedText(criteria.Find(".criteria-field")));
        // A year of edition is known to the year only: no other precision to choose.
        Assert.Empty(criteria.FindAll(".criteria-precision"));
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

        Assert.Equal("Albums qui remplissent toutes les conditions suivantes", HeadText(criteria.Find(".criteria-group-head")));
        var rule = Assert.Single(criteria.FindAll(".criteria-rule"));
        Assert.Equal("Titre", SelectedText(rule.QuerySelector(".criteria-field")!));
        Assert.EndsWith(new AdvancedSearchAddress().Href(), Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAmount_IsQueriedForBeingSetOnly()
    {
        var criteria = Open(new SearchCriterion("acquisitionPrice", IsSet), EntityKind.Edition);

        Assert.Equal(["est renseigné", "n'est pas renseigné"], criteria.FindAll(".criteria-comparison option").Select(Text));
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
    // list « Annuler » leads back to; that of a replay, the saved search replayed, read by the component itself, the values of its
    // variable conditions, and its name and description, which head the screen of the replay before the circuit has read it.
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
                nameof(AdvancedSearchCriteria.ReplayName), nameof(AdvancedSearchCriteria.ReplayValues), nameof(AdvancedSearchCriteria.Saved), nameof(AdvancedSearchCriteria.Searched),
                nameof(AdvancedSearchCriteria.Variables), nameof(AdvancedSearchCriteria.Version),
            ],
            parameters);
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
    private static readonly Guid GenreOne = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000021");
    private static readonly Guid GenreTwo = Guid.Parse("0b9a4c1e-0000-4000-8000-000000000022");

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

    private static Task RemoveGroupAsync(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        criteria.ClickAsync(() => criteria.FindAll(".criteria-group-head button").First(button => Text(button) == "Retirer le groupe"));

    // What the root group holds after its head, by kind: a condition, a nested group, the line of a removal.
    private static string[] RootChildren(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        [.. criteria.Find(".criteria-body > .criteria-group").Children.Skip(1).SkipLast(1).Select(child => child.ClassList[0]!)];
    // The head of a group as it reads: its texts and the mode chosen, its hidden label left out.
    private static string HeadText(IElement head) =>
        string.Join(' ', head.Children.Where(e => e.LocalName is "span" or "select").Select(e => e.LocalName == "select" ? SelectedText(e) : Text(e)));

    private static string SelectedText(IElement select) =>
        Text(select.QuerySelector("option[selected]") ?? select.QuerySelector("option")!);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
