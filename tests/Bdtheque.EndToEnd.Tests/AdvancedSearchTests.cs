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
public sealed class AdvancedSearchTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    // « Ajouter une condition » opens the panel of the condition, the menu of its data open with it, above the panel.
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
        await Assertions.Expect(Panel(page)).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#criteria-data-menu")).ToBeVisibleAsync();
        await Assertions.Expect(Criteria(page).Locator(".criteria-pending")).ToHaveTextAsync("…");
    }

    [Theory, InEachTheme]
    public async Task TheRecordsThatSatisfyAllTheConditions_AndNoneOfANestedGroup_LeadWhereTheConsultationLeadsThem(string theme)
    {
        await PostGenreAsync($"Genre A {_marker}");
        var kept = await PostGenreAsync($"Genre B {_marker}");
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Fiches recherchées", new() { Exact = true }).SelectOptionAsync("Genre");
        await SetValueAsync(page, "Libellé contient …", "Libellé", _marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un groupe de conditions", Exact = true }).First.ClickAsync();
        await Criteria(page).GetByLabel("Combinaison des conditions du groupe", new() { Exact = true }).SelectOptionAsync("None");
        await SetValueAsync(page, "Libellé contient …", "Libellé", $"A {_marker}");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=genres&criteria="));
        await Assertions.Expect(page.Locator(".advanced-search-results .pagination-position")).ToHaveTextAsync("Genres 1 à 1 sur 1");
        // The criteria presented again, as searched.
        await Assertions.Expect(Line(page, $"« A {_marker} »")).ToHaveCountAsync(1);
        await page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { Name = $"Genre B {_marker}" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AlbumsOfGenre(kept.Id)));
    }

    // The value missing said under the criteria, its hole signalled in the plan.
    [Theory, InEachTheme]
    public async Task AValueMissing_IsSaidUnderTheCriteria(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator(".advanced-search-results")).ToContainTextAsync("Un critère de la recherche n'a pas de valeur.");
        await Assertions.Expect(Criteria(page).Locator(".criteria-hole[data-missing]")).ToHaveTextAsync("…");
    }

    // A number of linked records that says « au moins une » is refused by its field (fonctionnel/recherche-avancee/
    // liens-entre-entites.md): in error, it keeps the panel from being validated, which a number the comparison admits validates.
    [Theory, InEachTheme]
    public async Task ANumberSayingAtLeastOne_IsRefusedByItsField(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Line(page, "Titre contient …").ClickAsync();
        // The menu of the data, opened by its field for a condition edited.
        await Panel(page).Locator("#criteria-panel-data").ClickAsync();
        await ChooseAsync(page, "Éditions");
        await ValidateAsync(page);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Nombre de « Éditions »", Exact = true }).ClickAsync();
        await Panel(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un nombre", Exact = true }).ClickAsync();
        await Panel(page).GetByLabel("Comparaison du nombre de « Éditions »", new() { Exact = true }).SelectOptionAsync("GreaterThanOrEqualTo");
        var number = Panel(page).GetByLabel("Nombre de « Éditions »", new() { Exact = true });
        await number.FillAsync("1");
        await Assertions.Expect(number).ToHaveAttributeAsync("aria-invalid", "true");
        await Panel(page).GetByRole(AriaRole.Button, new() { Name = "Valider", Exact = true }).ClickAsync();

        Assert.True(await number.EvaluateAsync<bool>("field => field.validity.rangeUnderflow"));
        await Assertions.Expect(Panel(page)).ToBeVisibleAsync();

        await number.FillAsync("2");
        await Assertions.Expect(number).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await ValidateAsync(page);
        await Assertions.Expect(Criteria(page).Locator(".criteria-head")).ToContainTextAsync("ont au moins 2 éditions qui remplissent");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=albums&criteria="));
    }

    // A data of a linked record found by the search of the menu at any depth, each result by its path, is a condition by its path
    // (decision of the user, #768): here, the universes whose parent bears a name.
    [Theory, InEachTheme]
    public async Task TheRecordsWhoseLinkedRecordHasAData_AreFoundByItsPath(string theme)
    {
        var parent = await PostUniverseAsync($"Parent {_marker}", null);
        var child = await PostUniverseAsync($"Enfant {_marker}", parent.Id);
        await PostUniverseAsync($"Seul {_marker}", null);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Fiches recherchées", new() { Exact = true }).SelectOptionAsync("Universe");
        await SetValueAsync(page, "Nom contient …", "Nom", _marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await page.Locator("#criteria-data-menu").GetByRole(AriaRole.Searchbox, new() { Name = "Chercher une donnée" }).FillAsync("nom");
        await ChooseAsync(page, "Univers parent › Nom");
        await Assertions.Expect(Panel(page).Locator("#criteria-panel-data")).ToHaveTextAsync("Univers parent › Nom");
        await Panel(page).GetByLabel("Valeur de « Nom »", new() { Exact = true }).FillAsync($"Parent {_marker}");
        await ValidateAsync(page);

        await Assertions.Expect(Line(page, "Univers parent › Nom contient")).ToHaveCountAsync(1);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=universes&criteria="));
        var results = page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { NameRegex = new Regex(Regex.Escape(_marker)) });
        await Assertions.Expect(results).ToHaveCountAsync(1);
        // The condition presented again, as searched.
        await Assertions.Expect(Line(page, $"Univers parent › Nom contient « Parent {_marker} »")).ToHaveCountAsync(1);
        await results.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.UniverseRecord(child.Id)));
    }

    // A data compared to another (visuel/recherche-avancee/recherche-avancee.md, #751, #768), here of a linked record, chosen in the
    // menu of the data compared: the universes whose name starts with that of their parent.
    [Theory, InEachTheme]
    public async Task TheRecordsWhoseDataComparesToThatOfALinkedRecord_AreFound(string theme)
    {
        var parent = await PostUniverseAsync($"Racine {_marker}", null);
        var child = await PostUniverseAsync($"Racine {_marker} bis", parent.Id);
        await PostUniverseAsync($"Autre {_marker}", parent.Id);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);

        await Criteria(page).GetByLabel("Fiches recherchées", new() { Exact = true }).SelectOptionAsync("Universe");
        await SetValueAsync(page, "Nom contient …", "Nom", _marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await ChooseAsync(page, "Nom");
        await Panel(page).GetByLabel("Comparaison", new() { Exact = true }).SelectOptionAsync("StartsWith");
        await Panel(page).GetByRole(AriaRole.Tab, new() { Name = "Une autre donnée", Exact = true }).ClickAsync();
        await Panel(page).Locator("#criteria-panel-other").ClickAsync();
        var others = page.Locator("#criteria-other-menu");
        await others.GetByRole(AriaRole.Button, new() { Name = "Univers parent", Exact = true }).ClickAsync();
        await others.GetByRole(AriaRole.Button, new() { Name = "Nom", Exact = true }).ClickAsync();

        // No value to enter: the data compared in its place.
        await Assertions.Expect(Panel(page).Locator("#criteria-panel-other")).ToHaveTextAsync("Univers parent › Nom");
        await Assertions.Expect(Panel(page).GetByLabel("Valeur de « Nom »", new() { Exact = true })).ToHaveCountAsync(0);
        await ValidateAsync(page);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=universes&criteria="));
        var results = page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { NameRegex = new Regex(Regex.Escape(_marker)) });
        await Assertions.Expect(results).ToHaveCountAsync(1);
        // The comparison presented again, as searched.
        await Assertions.Expect(Line(page, "Nom commence par la donnée Univers parent › Nom")).ToHaveCountAsync(1);
        await results.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.UniverseRecord(child.Id)));
    }

    // The line of a condition opens its panel wherever it is clicked from its sentence to its end, between it and its cross as after
    // it; the cross keeps its action. Its margin, before the sentence, opens nothing, and does not signal the line (visuel/
    // recherche-avancee/recherche-avancee.md, decision of the user, #860).
    [Theory, InEachTheme]
    public async Task AClickOnTheLineOfACondition_FromItsSentence_OpensItsPanel_ItsCrossRemovingIt(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        var line = Criteria(page).Locator(".criteria-condition");
        var box = (await line.BoundingBoxAsync())!;
        var cross = (await line.Locator(".criteria-remove").BoundingBoxAsync())!;

        var sentence = (await line.Locator(".criteria-sentence").BoundingBoxAsync())!.X - box.X;
        // What is tinted is what is clicked: it starts with the sentence, but for the few pixels that keep its bar off the letters.
        var start = await line.EvaluateAsync<float>("line => parseFloat(getComputedStyle(line, '::before').left)");
        Assert.InRange(sentence - start, 4, 10);
        const string tint = "line => getComputedStyle(line).backgroundColor + getComputedStyle(line, '::before').backgroundColor";
        var rest = await line.EvaluateAsync<string>(tint);

        foreach (var x in new[] { 2, start - 2 })
        {
            // Forced: the driver otherwise waits for the line to take the pointer, which its margin never does.
            await line.HoverAsync(new() { Position = new() { X = x, Y = box.Height / 2 }, Force = true });
            Assert.Equal(rest, await line.EvaluateAsync<string>(tint));
            Assert.True(await line.EvaluateAsync<bool>("""
                (line, x) => {
                    const box = line.getBoundingClientRect();
                    return document.elementFromPoint(box.left + x, box.top + box.height / 2).closest("button") === null;
                }
                """, (double)x)); // The driver hands no float over to the page.
        }

        foreach (var x in new[] { start + 2, cross.X - box.X - 2, box.Width - 2 })
        {
            await line.HoverAsync(new() { Position = new() { X = x, Y = box.Height / 2 } });
            Assert.NotEqual(rest, await line.EvaluateAsync<string>(tint));
            Assert.Equal("rgba(0, 0, 0, 0)", await line.EvaluateAsync<string>("line => getComputedStyle(line).backgroundColor"));
            await line.ClickAsync(new() { Position = new() { X = x, Y = box.Height / 2 } });
            await Assertions.Expect(Panel(page)).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);
        }

        await line.Locator(".criteria-remove").ClickAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);
        await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);
    }

    // The fields that open the menu of a data look like the list of the comparison between them, whatever the theme (visuel/
    // recherche-avancee/recherche-avancee.md, decision of the user, #860).
    [Theory, InEachTheme]
    public async Task TheFieldsOfTheData_LookLikeAList(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Line(page, "Titre contient …").ClickAsync();
        await Panel(page).GetByRole(AriaRole.Tab, new() { Name = "Une autre donnée", Exact = true }).ClickAsync();
        await Assertions.Expect(Panel(page).Locator("#criteria-panel-other")).ToBeVisibleAsync();

        var list = await LookAsync("#criteria-panel-comparison");

        Assert.Contains("linear-gradient", list, StringComparison.Ordinal);
        Assert.Equal(list, await LookAsync("#criteria-panel-data"));
        Assert.Equal(list, await LookAsync("#criteria-panel-other"));

        Task<string> LookAsync(string field) => Panel(page).Locator(field).EvaluateAsync<string>("""
            element => {
                const style = getComputedStyle(element);
                return ["backgroundImage", "backgroundPosition", "backgroundSize", "backgroundRepeat", "backgroundColor", "paddingInlineStart",
                    "paddingInlineEnd", "borderBlockStart", "borderRadius", "height", "color", "cursor"].map(name => `${name}: ${style[name]}`).join("\n");
            }
            """);
    }

    // What opens gives the focus to a useful element, never to its cross: the first field of the panel, the search of the menu of a
    // data, where the name of the data is typed at once. Closed, the menu gives it back to its field; a condition added then given
    // up, the focus is put nowhere (visuel/charte-graphique/convivialite-et-efficacite.md, decisions of the user, #860).
    [Theory, InEachTheme]
    public async Task ThePanelAndItsMenus_OpenOnAUsefulElement(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        var data = Panel(page).Locator("#criteria-panel-data");
        var search = page.Locator("#criteria-data-menu .criteria-menu-search");

        await Line(page, "Titre contient …").ClickAsync();
        await Assertions.Expect(data).ToBeFocusedAsync();
        await data.ClickAsync();
        await Assertions.Expect(search).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(data).ToBeFocusedAsync();
        await Panel(page).GetByRole(AriaRole.Tab, new() { Name = "Une autre donnée", Exact = true }).ClickAsync();
        await Panel(page).Locator("#criteria-panel-other").ClickAsync();
        await Assertions.Expect(page.Locator("#criteria-other-menu .criteria-menu-search")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await Assertions.Expect(search).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(":focus")).ToHaveCountAsync(0);
    }

    // Escape closes the menu of the data first, a popover above the panel, then the panel, the criteria intact (visuel/recherche-avancee/
    // recherche-avancee.md).
    [Theory, InEachTheme]
    public async Task Escape_ClosesTheMenuThenThePanel_TheCriteriaIntact(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await SetValueAsync(page, "Titre contient …", "Titre", _marker);
        await Line(page, $"Titre contient « {_marker} »").ClickAsync();
        await Panel(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync("autre");
        await Panel(page).Locator("#criteria-panel-data").ClickAsync();
        await Assertions.Expect(page.Locator("#criteria-data-menu")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");

        await Assertions.Expect(page.Locator("#criteria-data-menu")).ToBeHiddenAsync();
        await Assertions.Expect(Panel(page)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} »")).ToHaveCountAsync(1);
        // The focus back on the line of the condition.
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} »")).ToBeFocusedAsync();
    }

    // A group removed without confirmation leaves in its place a line, given the focus, that restores it with what it holds.
    [Theory, InEachTheme]
    public async Task ARemovedGroup_IsRestoredByTheLineLeftInItsPlace(string theme)
    {
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await WaitUntilInteractiveAsync(page);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter un groupe de conditions", Exact = true }).First.ClickAsync();
        await SetValueAsync(page, "Titre contient …", "Titre", _marker, nth: 1);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Retirer le groupe", Exact = true }).ClickAsync();

        var restore = Criteria(page).GetByRole(AriaRole.Status).GetByRole(AriaRole.Button, new() { Name = "Rétablir", Exact = true });
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Status)).ToHaveTextAsync("Groupe retiré (1 condition)");
        await Assertions.Expect(restore).ToBeFocusedAsync();
        await restore.ClickAsync();
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} »")).ToHaveCountAsync(1);
        await Assertions.Expect(Criteria(page).GetByRole(AriaRole.Status)).ToHaveCountAsync(0);
    }

    // The arrow that restores a condition removed takes the place of the cross that removed it, at its size, and its line that of the
    // condition: nothing moves (decision of the user, #860).
    [Theory, InEachTheme]
    public async Task ARemovedCondition_ItsRestoringTakesThePlaceOfItsRemoval(string theme)
    {
        const string place = "e => { const b = e.getBoundingClientRect(), l = e.closest('.criteria-line').getBoundingClientRect(); return [b.x, b.y, b.width, b.height, l.y, l.height].map(Math.round).join(' '); }";
        foreach (var width in new[] { 1280, 414 })
        {
            var page = await NewPageAsync(theme, new ViewportSize { Width = width, Height = 900 });
            await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
            await WaitUntilInteractiveAsync(page);
            var cross = Criteria(page).Locator(".criteria-condition .criteria-remove");
            var before = await cross.EvaluateAsync<string>(place);

            await cross.ClickAsync();

            var restore = Criteria(page).GetByRole(AriaRole.Status).GetByRole(AriaRole.Button, new() { Name = "Rétablir", Exact = true });
            await Assertions.Expect(restore).ToBeVisibleAsync();
            Assert.Equal(before, await restore.EvaluateAsync<string>(place));
        }
    }

    // fonctionnel/recherche-avancee/recherches-enregistrees.md: the administrator makes a condition variable in its panel, its line
    // saying so, saves the search in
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
        await Line(page, "Titre contient …").ClickAsync();
        await Panel(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync(_marker);
        await Panel(page).GetByRole(AriaRole.Tab, new() { Name = "Une variable", Exact = true }).ClickAsync();
        await ValidateAsync(page);
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} », variable")).ToHaveCountAsync(1);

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
        // Its value not saved, the condition variable asked at each replay.
        await Assertions.Expect(Line(page, "Titre contient …, variable")).ToHaveCountAsync(1);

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

        await Assertions.Expect(Line(page, $"Titre contient « autre {_marker} »")).ToHaveCountAsync(1);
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
        await SetValueAsync(page, $"Titre contient « {_marker} »", "Titre", $"mien {_marker}");
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Enregistrer la recherche…", Exact = true }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier la recherche enregistrée" });
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        using (var changed = await api.PutAsJsonAsync($"/admin/saved-searches/{saved.Id}", new UpdateSavedSearchRequest(
                   content with { Description = "Modifiée ailleurs", Criteria = Title($"autre {_marker}") }, saved.Version)))
            changed.EnsureSuccessStatusCode();
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Description" }).FillAsync("Ma description");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer", Exact = true }).ClickAsync();
        await panel.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();
        await Assertions.Expect(Line(page, $"Titre contient « autre {_marker} »")).ToHaveCountAsync(1);
        var criteria = panel.Locator(".saved-search-explanation .redo-line");
        await Assertions.Expect(criteria).ToContainTextAsync("Votre saisie : critères modifiés");

        await criteria.GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();

        await Assertions.Expect(Line(page, $"Titre contient « mien {_marker} »")).ToHaveCountAsync(1);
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
        await SetValueAsync(page, "Titre contient …", "Titre", _marker);
        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une condition", Exact = true }).ClickAsync();
        await ChooseAsync(page, "Titre");
        await Panel(page).GetByLabel("Valeur de « Titre »", new() { Exact = true }).FillAsync(_marker);
        await ValidateAsync(page);
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} »")).ToHaveCountAsync(2);

        await Criteria(page).GetByRole(AriaRole.Button, new() { Name = "Optimiser", Exact = true }).ClickAsync();

        // The condition repeating another of its group is gone, whose subquery it would repeat: one condition remains.
        await Assertions.Expect(Line(page, $"Titre contient « {_marker} »")).ToHaveCountAsync(1);
    }

    private static ILocator Criteria(IPage page) => page.Locator("form.criteria");

    // The panel of a condition, named for assistive technologies, without title.
    private static ILocator Panel(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Condition", Exact = true });

    // The line of a condition whose sentence holds a text.
    private static ILocator Line(IPage page, string text) => Criteria(page).Locator(".criteria-sentence", new() { HasText = text });

    // A data chosen in the menu of the data of the panel.
    private static Task ChooseAsync(IPage page, string data) =>
        page.Locator("#criteria-data-menu").GetByRole(AriaRole.Button, new() { Name = data, Exact = true }).ClickAsync();

    // « Valider », the panel then closed.
    private static async Task ValidateAsync(IPage page)
    {
        await Panel(page).GetByRole(AriaRole.Button, new() { Name = "Valider", Exact = true }).ClickAsync();
        await Assertions.Expect(Panel(page)).ToHaveCountAsync(0);
    }

    // The value of the condition whose line reads so, set in its panel, then validated.
    private static async Task SetValueAsync(IPage page, string line, string data, string value, int nth = 0)
    {
        await Line(page, line).Nth(nth).ClickAsync();
        await Panel(page).GetByLabel($"Valeur de « {data} »", new() { Exact = true }).FillAsync(value);
        await ValidateAsync(page);
    }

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
