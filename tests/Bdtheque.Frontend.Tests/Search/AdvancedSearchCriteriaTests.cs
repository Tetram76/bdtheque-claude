using System.Globalization;
using AngleSharp.Dom;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Components.Search;
using Bdtheque.Frontend.Formatting;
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

    [Fact]
    public void TheEntities_ThoseOfTheSchema_InTheSingleOrderOfTheTypes()
    {
        var options = Open().FindAll("#criteria-entity option").Select(Text);

        Assert.Equal(["albums", "éditions", "genres"], options);
    }

    [Fact]
    public void TheData_ThoseOfTheEntity_ButTheRecordItself_ThoseEveryEntityHasLast()
    {
        var options = Open().FindAll(".criteria-field option").Select(Text);

        Assert.Equal(
            ["Titre", "Date de première publication", "Appréciation", "Possession", "Nombre d'éditions", "Hors-série", "Date de création"],
            options);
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

        await criteria.ChangeAsync(".criteria-field", "editionCount");

        Assert.Equal("est égal à", SelectedText(criteria.Find(".criteria-comparison")));
        Assert.Equal("number", criteria.Find(".criteria-values input").GetAttribute("type"));
    }

    [Fact]
    public async Task Conditions_AndNestedGroups_AreAddedAndRemoved()
    {
        var criteria = Open(new SearchCriterion("title", IsSet));

        await criteria.ClickAsync("button[aria-label='Ajouter un groupe de conditions']");
        var nested = criteria.Find(".criteria-group[data-nested]");
        Assert.Equal("Au moins une des conditions suivantes", HeadText(nested.QuerySelector(".criteria-group-head")!));
        Assert.Single(nested.QuerySelectorAll(".criteria-rule"));

        await criteria.ClickAsync(".criteria > .criteria-group > .criteria-group-add button[aria-label='Ajouter une condition']");
        Assert.Equal(3, criteria.FindAll(".criteria-rule").Count);

        await RemoveGroupAsync(criteria);
        Assert.Empty(criteria.FindAll(".criteria-group[data-nested]"));
        await criteria.ClickAsync("button[aria-label='Retirer la condition « Titre »']");
        Assert.Single(criteria.FindAll(".criteria-rule"));
    }

    // The removal of a group, in its head after its sentence, a button that says what it does rather than a cross among those of
    // the conditions; a group removed leaves a line in its place that restores it there, with all it holds, without confirmation.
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
        Assert.Equal("Retirer le groupe", Text(head.Children.Last()));

        await RemoveGroupAsync(criteria);

        Assert.Empty(criteria.FindAll(".criteria-group[data-nested]"));
        var removed = criteria.Find(".criteria > .criteria-group > .criteria-removed");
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
    // schema, read by the component itself, is none of them.
    [Fact]
    public void ItsParameters_AreTheEntityAndTheCriteriaOfTheAddressOnly()
    {
        var parameters = typeof(AdvancedSearchCriteria).GetProperties()
            .Where(property => property.IsDefined(typeof(ParameterAttribute), inherit: true))
            .Select(property => property.Name)
            .Order();

        Assert.Equal([nameof(AdvancedSearchCriteria.Criteria), nameof(AdvancedSearchCriteria.Entity)], parameters);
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
                "firstPublicationDate", "summary", "personalNotes", "rating", "possession", "editionCount",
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

    private IRenderedComponent<AdvancedSearchCriteria> Open(SearchCondition? criteria = null, EntityKind entity = EntityKind.Album) =>
        Render<AdvancedSearchCriteria>(parameters => parameters
            .Add(c => c.Entity, entity)
            .Add(c => c.Criteria, criteria));

    private static Task RemoveGroupAsync(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        criteria.ClickAsync(() => criteria.FindAll(".criteria-group-head button").First(button => Text(button) == "Retirer le groupe"));

    // What the root group holds after its head, by kind: a condition, a nested group, the line of a removal.
    private static string[] RootChildren(IRenderedComponent<AdvancedSearchCriteria> criteria) =>
        [.. criteria.Find(".criteria > .criteria-group").Children.Skip(1).SkipLast(1).Select(child => child.ClassList[0]!)];
    // The head of a group as it reads: its texts and the mode chosen, its hidden label left out.
    private static string HeadText(IElement head) =>
        string.Join(' ', head.Children.Where(e => e.LocalName is "span" or "select").Select(e => e.LocalName == "select" ? SelectedText(e) : Text(e)));

    private static string SelectedText(IElement select) =>
        Text(select.QuerySelector("option[selected]") ?? select.QuerySelector("option")!);

    private static string Text(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
