extern alias frontend;

using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The advanced search of the consultation (fonctionnel/recherche-avancee/recherche-avancee.md, visuel/recherche-avancee/), on the
/// application shared by the tests, each test naming its records with a marker of its own: its criteria built in the terms of
/// the business, combined by « toutes » and « aucune », then the records that satisfy them, each leading where the consultation
/// leads it; a value missing is said under the criteria.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed partial class AdvancedSearchTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task TheMenu_LeadsToTheScreen_WhoseCriteriaAnswer(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.Albums);

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" })
            .GetByRole(AriaRole.Link, new() { Name = "Recherche avancée" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdvancedSearch));
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await Assertions.Expect(Criteria(page).GetByLabel("Donnée", new() { Exact = true })).ToHaveCountAsync(2);
    }

    [Theory, InEachTheme]
    public async Task TheRecordsThatSatisfyAllTheConditions_AndNoneOfANestedGroup_LeadWhereTheConsultationLeadsThem(string theme)
    {
        await PostGenreAsync($"Genre A {_marker}");
        var kept = await PostGenreAsync($"Genre B {_marker}");
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Rechercher des", new() { Exact = true }).SelectOptionAsync("Genre");
        await Criteria(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true }).FillAsync(_marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un groupe de conditions", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Combinaison des conditions", new() { Exact = true }).Nth(1).SelectOptionAsync("None");
        await Criteria(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true }).Nth(1).FillAsync($"A {_marker}");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=genres&criteria="));
        await Assertions.Expect(page.Locator(".advanced-search-count")).ToHaveTextAsync("1 genre");
        // The criteria presented again, as searched.
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true }).Nth(1)).ToHaveValueAsync($"A {_marker}");
        await page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { Name = $"Genre B {_marker}" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AlbumsOfGenre(kept.Id)));
    }

    [Theory, InEachTheme]
    public async Task AValueMissing_IsSaidUnderTheCriteria(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator(".advanced-search-results")).ToContainTextAsync("Un critère de la recherche n'a pas de valeur.");
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToBeVisibleAsync();
    }

    // A number of linked records that says « au moins une » is refused by its field (fonctionnel/recherche-avancee/
    // liens-entre-entites.md): in error, it keeps the search from leaving, which a number the comparison admits lets leave.
    [Theory, InEachTheme]
    public async Task ANumberSayingAtLeastOne_IsRefusedByItsField(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Donnée", new() { Exact = true }).SelectOptionAsync("Éditions");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un nombre de « Éditions »", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Comparaison du nombre de « Éditions »", new() { Exact = true }).SelectOptionAsync("GreaterThanOrEqualTo");
        var number = Criteria(page).GetByLabel("Nombre de « Éditions »", new() { Exact = true });
        await number.FillAsync("1");
        await Assertions.Expect(number).ToHaveAttributeAsync("aria-invalid", "true");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        Assert.True(await number.EvaluateAsync<bool>("field => field.validity.rangeUnderflow"));
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdvancedSearch));

        await number.FillAsync("2");
        await Assertions.Expect(number).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=albums&criteria="));
    }

    // A linked record chosen among the data turns the condition into the head of a block, whose path leads from the entity searched
    // and whose conditions compare the data of the linked record: here, the universes whose parent bears a name.
    [Theory, InEachTheme]
    public async Task TheRecordsWhoseLinkedRecordFillsTheConditionsOfItsBlock_AreFound(string theme)
    {
        var parent = await PostUniverseAsync($"Parent {_marker}", null);
        var child = await PostUniverseAsync($"Enfant {_marker}", parent.Id);
        await PostUniverseAsync($"Seul {_marker}", null);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Rechercher des", new() { Exact = true }).SelectOptionAsync("Universe");
        await Criteria(page).GetByLabel("Valeur de « Nom »", new() { Exact = true }).FillAsync(_marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Donnée", new() { Exact = true }).Nth(1).SelectOptionAsync("Univers parent");
        await Criteria(page).GetByLabel("Comparaison de « Univers parent »", new() { Exact = true }).SelectOptionAsync(nameof(frontend::Bdtheque.Frontend.Search.LinkTest.All));

        await Assertions.Expect(Criteria(page).Locator(".criteria-path")).ToHaveTextAsync("Chemin : Univers › Univers parent");
        // The block chosen on the screen is framed as a nested group, as the block presented again from the address: the line of
        // its link is never reused for it, without the class and the styles of a group.
        var block = Criteria(page).Locator(".criteria-path").Locator("xpath=..");
        await Assertions.Expect(block).ToHaveClassAsync(GroupClass());
        await Assertions.Expect(block).Not.ToHaveCSSAsync("border-inline-start-style", "none");
        await Criteria(page).GetByLabel("Valeur de « Nom »", new() { Exact = true }).Nth(1).FillAsync($"Parent {_marker}");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=universes&criteria="));
        var results = page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { NameRegex = new Regex(Regex.Escape(_marker)) });
        await Assertions.Expect(results).ToHaveCountAsync(1);
        // The block presented again, as searched.
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Nom »", new() { Exact = true }).Nth(1)).ToHaveValueAsync($"Parent {_marker}");
        await results.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.UniverseRecord(child.Id)));
    }

    // A data compared to another (visuel/recherche-avancee/recherche-avancee.md, #751), here of a linked record, the path chosen
    // step by step by the lists « comparée à »: the universes whose name starts with that of their parent.
    [Theory, InEachTheme]
    public async Task TheRecordsWhoseDataComparesToThatOfALinkedRecord_AreFound(string theme)
    {
        var parent = await PostUniverseAsync($"Racine {_marker}", null);
        var child = await PostUniverseAsync($"Racine {_marker} bis", parent.Id);
        await PostUniverseAsync($"Autre {_marker}", parent.Id);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Rechercher des", new() { Exact = true }).SelectOptionAsync("Universe");
        await Criteria(page).GetByLabel("Valeur de « Nom »", new() { Exact = true }).FillAsync(_marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Comparaison de « Nom »", new() { Exact = true }).Nth(1).SelectOptionAsync("StartsWith");
        await Criteria(page).GetByLabel("Comparer « Nom » à", new() { Exact = true }).Nth(1).SelectOptionAsync("link:parent");

        // The data of the parent, its first text, then no value to enter.
        await Assertions.Expect(Criteria(page).GetByLabel("Donnée de « Univers parent »", new() { Exact = true })).ToHaveValueAsync("name");
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Nom »", new() { Exact = true })).ToHaveCountAsync(1);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=universes&criteria="));
        var results = page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { NameRegex = new Regex(Regex.Escape(_marker)) });
        await Assertions.Expect(results).ToHaveCountAsync(1);
        // The comparison presented again, as searched.
        await Assertions.Expect(Criteria(page).GetByLabel("Comparer « Nom » à", new() { Exact = true }).Nth(1)).ToHaveValueAsync("link:parent");
        await results.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.UniverseRecord(child.Id)));
    }

    // A group removed without confirmation leaves in its place a line, given the focus, that restores it with what it holds.
    [Theory, InEachTheme]
    public async Task ARemovedGroup_IsRestoredByTheLineLeftInItsPlace(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un groupe de conditions", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).Nth(1).FillAsync(_marker);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Retirer le groupe", Exact = true }).ClickAsync();

        var restore = Criteria(page).GetByRole(AriaRole.Status).GetByRole(AriaRole.Button, new() { Name = "Rétablir", Exact = true });
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Status)).ToHaveTextAsync("Groupe retiré (1 condition) Rétablir");
        await Assertions.Expect(restore).ToBeFocusedAsync();
        await restore.ClickAsync();
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).Nth(1)).ToHaveValueAsync(_marker);
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Status)).ToHaveCountAsync(0);
    }

    // fonctionnel/recherche-avancee/recherches-enregistrees.md: the administrator marks a condition variable, saves the search in
    // the panel « Enregistrer la recherche… » opens, finds it in the list of the administration, and opens it again on the screen
    // of the administration, its criteria and its variable condition as saved, which « Annuler » leaves for the list.
    [Theory, InEachTheme]
    public async Task TheAdministrator_SavesTheSearchWithItsVariableCondition_AndOpensItAgainFromTheList(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminSavedSearches);
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle recherche enregistrée", Exact = true }).First.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewSavedSearch));
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync(_marker);
        var variable = Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rendre variable la condition « Titre »", Exact = true });
        await variable.ClickAsync();
        await Assertions.Expect(variable).ToHaveAttributeAsync("aria-pressed", "true");

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Enregistrer la recherche…", Exact = true }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle recherche enregistrée" });
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        // The criteria said in plain words under the description, the variable condition as a value asked at the replay (#763).
        await Assertions.Expect(panel.Locator(".saved-search-explanation")).ToContainTextAsync("valeur demandée au rejeu");
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nom" }).FillAsync($"Titres {_marker}");
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Description" }).FillAsync("Le titre demandé au lancement.");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Créer la recherche", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdminSavedSearches)}\\?"));
        var row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = $"Titres {_marker}" });
        await Assertions.Expect(row).ToContainTextAsync("Le titre demandé au lancement.");
        await row.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Titres {_marker} »" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdminSavedSearches)}/[0-9a-f-]{{36}}$"));
        await WaitUntilInteractiveAsync(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Modifier la recherche enregistrée");
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rendre variable la condition « Titre »", Exact = true }))
            .ToHaveAttributeAsync("aria-pressed", "true");

        await Criteria(page).GetByRole(AriaRole.Link, new() { Name = "Annuler", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdminSavedSearches)}(\\?|$)"));
    }

    // Changed meanwhile: nothing overwritten; « Recharger la fiche » presents the saved search as it now is, its criteria on the
    // screen as its name and description in the panel, which, kept by the navigation to the criteria read again, offers what was
    // typed (visuel/saisie-album/contenu.md, #329).
    [Theory, InEachTheme]
    public async Task TheSavedSearchChangedMeanwhile_IsReloadedAtItsCurrentState_WhatWasTypedOfferedAgain(string theme)
    {
        using var api = Application.CreateApiClient();
        var content = new SavedSearchContent($"Rechargée {_marker}", "Lue", EntityKind.Album, Title(_marker), []);
        using var created = await api.PostAsJsonAsync("/admin/saved-searches", content);
        var saved = (await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SavedSearchForm>())!;
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditSavedSearch(saved.Id));
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Enregistrer la recherche…", Exact = true }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier la recherche enregistrée" });
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        using (var changed = await api.PutAsJsonAsync($"/admin/saved-searches/{saved.Id}", new UpdateSavedSearchRequest(
                   content with { Description = "Modifiée ailleurs", Criteria = Title($"autre {_marker}") }, saved.Version)))
            changed.EnsureSuccessStatusCode();

        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Description" }).FillAsync("Ma description");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer", Exact = true }).ClickAsync();
        await Assertions.Expect(panel.Locator("[data-error-category=functional]")).ToContainTextAsync("rien n'a été écrasé");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();

        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToHaveValueAsync($"autre {_marker}");
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Description" })).ToHaveValueAsync("Modifiée ailleurs");
        await Assertions.Expect(panel.Locator(".redo-line")).ToContainTextAsync("Votre saisie : Ma description");
    }

    // The criteria built on the screen before the reload, offered again as any datum (#779): « Reprendre » leads the screen back to
    // them, the panel still open with what else was typed, which the saving then writes under the version read again.
    [Theory, InEachTheme]
    public async Task TheSavedSearchChangedMeanwhile_OffersTheCriteriaBuiltAgain_AndTakesThemBack(string theme)
    {
        using var api = Application.CreateApiClient();
        var content = new SavedSearchContent($"Reprise {_marker}", "Lue", EntityKind.Album, Title(_marker), []);
        using var created = await api.PostAsJsonAsync("/admin/saved-searches", content);
        var saved = (await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SavedSearchForm>())!;
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditSavedSearch(saved.Id));
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync($"mien {_marker}");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Enregistrer la recherche…", Exact = true }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier la recherche enregistrée" });
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        using (var changed = await api.PutAsJsonAsync($"/admin/saved-searches/{saved.Id}", new UpdateSavedSearchRequest(
                   content with { Description = "Modifiée ailleurs", Criteria = Title($"autre {_marker}") }, saved.Version)))
            changed.EnsureSuccessStatusCode();
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Description" }).FillAsync("Ma description");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer", Exact = true }).ClickAsync();
        await panel.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToHaveValueAsync($"autre {_marker}");
        var criteria = panel.Locator(".saved-search-explanation .redo-line");
        await Assertions.Expect(criteria).ToContainTextAsync("Votre saisie : critères modifiés");

        await criteria.GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();

        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToHaveValueAsync($"mien {_marker}");
        await Assertions.Expect(criteria).ToHaveCountAsync(0);
        await Assertions.Expect(panel.Locator(".redo-line")).ToContainTextAsync("Votre saisie : Ma description");
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        await panel.Locator(".redo-line").GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdminSavedSearches)}\\?"));
        var stored = (await api.GetFromJsonAsync<SavedSearchForm>($"/admin/saved-searches/{saved.Id}"))!;
        Assert.Equal(("Ma description", $"mien {_marker}"),
            (stored.Content.Description, ((SearchCriterion)((SearchGroup)stored.Content.Criteria).Conditions[0]).Values![0]));
    }

    private static SearchGroup Title(string text) =>
        new(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, [text])]);

    // « Optimiser » is offered to every user: the criteria rewritten by the API take the place of those presented.
    [Theory, InEachTheme]
    public async Task Optimiser_RewritesTheCriteriaInPlace(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync(_marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).Nth(1).FillAsync(_marker);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Optimiser", Exact = true }).ClickAsync();

        // The condition repeating another of its group is gone, whose subquery it would repeat: one condition remains.
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToHaveCountAsync(1);
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rendre variable la condition « Titre »" })).ToHaveCountAsync(0);
    }

    // « En clair » (fonctionnel/recherche-avancee/explication-en-clair.md, #763): the criteria presented, said in plain words in a
    // side panel over them, which Échap closes, the criteria left intact.
    [Theory, InEachTheme]
    public async Task EnClair_SaysTheCriteriaInPlainWords_InAPanelClosedByEscape(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync(_marker);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "En clair", Exact = true }).ClickAsync();

        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "En clair" });
        await Assertions.Expect(panel.Locator(".criteria-clear-lead")).ToHaveTextAsync("Cette recherche retient les albums :");
        await Assertions.Expect(panel.Locator(".criteria-clear")).ToContainTextAsync($"dont le titre contient « {_marker} »");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(panel).ToHaveCountAsync(0);
        await Assertions.Expect(Criteria(page).GetByLabel("Valeur de « Titre »", new() { Exact = true })).ToHaveValueAsync(_marker);
    }

    private static ILocator Criteria(IPage page) => page.Locator("form.criteria");

    // The class of a group of conditions, among the classes of an element.
    [GeneratedRegex(@"\bcriteria-group\b")]
    private static partial Regex GroupClass();

    // Until its circuit renders it, the prerendered form of the criteria answers neither choices nor clicks.
    private static async Task WaitUntilInteractiveAsync(IPage page) =>
        // The handle of the value the wait returns, of no use.
        await (await page.WaitForFunctionAsync("() => document.querySelector('form.criteria[data-interactive]') !== null")).DisposeAsync();

    private async Task<GenreForm> PostGenreAsync(string label)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/genres", new CreateGenreRequest(label));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GenreForm>())!;
    }

    private async Task<UniverseForm> PostUniverseAsync(string name, Guid? parent)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/universes", new CreateUniverseRequest(name, null, parent));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UniverseForm>())!;
    }
}
