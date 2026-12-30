extern alias frontend;

using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The replay of a saved search in the consultation (fonctionnel/recherche-avancee/recherches-enregistrees.md,
/// visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md), on the application shared by the tests, each test naming its
/// records with a marker of its own: the arrow of the entry « Recherche avancée » opens the menu of the saved searches, each
/// leading to its replay; the values of its variable conditions are asked before any launch, a missing one keeping the search
/// from leaving; its results; « Utiliser comme modèle » leads to the screen of the advanced search, its criteria loaded.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed partial class SavedSearchReplayTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task TheArrowOfTheMenu_LeadsToTheReplay_WhoseValuesAreAskedBeforeItsResults(string theme)
    {
        await PostGenreAsync($"Genre {_marker} un");
        await PostGenreAsync($"Genre {_marker} deux");
        await PostSavedSearchAsync($"Genres {_marker}", [new SearchCriterion("label", SearchComparison.Contains, [])], ["/conditions/0"]);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.Albums);

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu de la consultation" })
            .GetByRole(AriaRole.Button, new() { Name = "Recherches enregistrées", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("#saved-searches-menu").GetByRole(AriaRole.Link).First).ToBeFocusedAsync();
        await page.Locator("#saved-searches-menu").GetByRole(AriaRole.Link, new() { NameRegex = new Regex($"^Genres {_marker}") }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}/saved/[0-9a-f-]{{36}}$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync($"Genres {_marker}");
        await Assertions.Expect(page.Locator(".advanced-search-results")).ToHaveCountAsync(0);
        await WaitUntilInteractiveAsync(page);
        var value = Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true });
        await Assertions.Expect(value).ToHaveValueAsync("");
        // Said in plain words, the value asked at the replay until it is launched (#763).
        var explanation = page.Locator(".advanced-search-explanation");
        await Assertions.Expect(explanation).ToContainTextAsync("valeur demandée au rejeu");

        // Without its value, the search does not leave: its field is in error, and focused (decision of the user, #859).
        await Values(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();
        await Assertions.Expect(value).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(value).ToBeFocusedAsync();
        await Assertions.Expect(page).ToHaveURLAsync(ReplayWithoutValues());

        await value.FillAsync($"{_marker} un");
        await Values(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(ReplayWithValues());
        await Assertions.Expect(page.Locator(".advanced-search-results .pagination-position")).ToHaveTextAsync("Genres 1 à 1 sur 1");
        await Assertions.Expect(page.Locator(".advanced-search-results").GetByRole(AriaRole.Link, new() { Name = $"Genre {_marker} un" })).ToBeVisibleAsync();
        // The value presented again, as searched, and said with the value of the launch.
        await Assertions.Expect(Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true })).ToHaveValueAsync($"{_marker} un");
        await Assertions.Expect(explanation).ToContainTextAsync($"« {_marker} un »");
    }

    // Modified in another tab while its replay is open, the search has the values of its new conditions asked from the next launch,
    // whose results are those of these conditions.
    [Theory, InEachTheme]
    public async Task ASearchModifiedMeanwhile_HasItsNewConditionsAskedFromTheNextLaunch(string theme)
    {
        var saved = await PostSavedSearchAsync($"Genres {_marker}", [new SearchCriterion("label", SearchComparison.Contains, [])], ["/conditions/0"]);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.SavedSearchReplay(saved.Id));
        await WaitUntilInteractiveAsync(page);
        var sentence = Values(page).Locator(".criteria-replay-sentence");
        await Assertions.Expect(sentence).ToHaveTextAsync("Libellé contient");
        using (var api = Application.CreateApiClient())
        {
            using var response = await api.PutAsJsonAsync($"/admin/saved-searches/{saved.Id}", new UpdateSavedSearchRequest(
                saved.Content with { Criteria = new SearchGroup(SearchOperator.And, [new SearchCriterion("label", SearchComparison.StartsWith, [])]) }, saved.Version));
            response.EnsureSuccessStatusCode();
        }

        await Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true }).FillAsync(_marker);
        await Values(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(ReplayWithValues());
        await Assertions.Expect(sentence).ToHaveTextAsync("Libellé commence par");
        await Assertions.Expect(Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true })).ToHaveValueAsync(_marker);
    }

    // Every field left empty is in error, whatever enters its value, and the first gets the focus: a number given, the toggle of a
    // yes or no, whose first button does, then the addition of a record, a button.
    [Theory, InEachTheme]
    public async Task TheValuesMissing_AreInError_TheFirstFocused_WhateverEntersThem(string theme)
    {
        var saved = await PostSavedSearchAsync($"Albums {_marker}",
        [
            new SearchCriterion("volumeNumber", SearchComparison.EqualTo, []),
            new SearchCriterion("specialIssue", SearchComparison.Is, []),
            new SearchLink("series", new SearchCriterion("record", SearchComparison.IsOneOf, [])),
        ], ["/conditions/0", "/conditions/1", "/conditions/2/condition"], EntityKind.Album);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.SavedSearchReplay(saved.Id));
        await WaitUntilInteractiveAsync(page);
        await Values(page).GetByRole(AriaRole.Spinbutton).FillAsync("3");
        var search = Values(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true });

        await search.ClickAsync();

        var toggle = Values(page).GetByRole(AriaRole.Radiogroup);
        var add = Values(page).GetByRole(AriaRole.Button, new() { Name = "Ajouter une série", Exact = true });
        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(add).ToHaveAttributeAsync("data-error-focus", "true");
        await Assertions.Expect(Values(page).GetByRole(AriaRole.Spinbutton)).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(toggle.GetByRole(AriaRole.Radio).First).ToBeFocusedAsync();

        await toggle.GetByText("Oui", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(toggle).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await search.ClickAsync();
        await Assertions.Expect(add).ToBeFocusedAsync();
        await Assertions.Expect(page).ToHaveURLAsync(ReplayWithoutValues());
    }

    [Theory, InEachTheme]
    public async Task ASearchWithoutVariableConditions_IsLaunchedAtOnce(string theme)
    {
        await PostGenreAsync($"Genre {_marker}");
        var saved = await PostSavedSearchAsync($"Genres {_marker}", [new SearchCriterion("label", SearchComparison.Contains, [_marker])], []);
        var page = await NewPageAsync(theme);

        await PageReadiness.GotoAsync(page, AppPaths.SavedSearchReplay(saved.Id));

        await Assertions.Expect(page.Locator("form.criteria")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".advanced-search-results .pagination-position")).ToHaveTextAsync("Genres 1 à 1 sur 1");
        await Assertions.Expect(page.Locator(".advanced-search-explanation")).ToContainTextAsync($"Libellé contient « {_marker} »");
    }

    // « Utiliser comme modèle »: the screen of the advanced search, its criteria those of the saved search with the values entered,
    // even changed since the search was launched, not searched.
    [Theory, InEachTheme]
    public async Task UtiliserCommeModele_LeadsToTheAdvancedSearch_ItsCriteriaLoadedWithTheValuesEntered(string theme)
    {
        var saved = await PostSavedSearchAsync($"Genres {_marker}", [new SearchCriterion("label", SearchComparison.Contains, [])], ["/conditions/0"]);
        var page = await NewPageAsync(theme);
        await PageReadiness.GotoAsync(page, AppPaths.SavedSearchReplay(saved.Id));
        await WaitUntilInteractiveAsync(page);
        await Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true }).FillAsync(_marker);
        await Values(page).GetByRole(AriaRole.Button, new() { Name = "Rechercher", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(ReplayWithValues());
        // The page of the replay launched: the address changes before the enhanced navigation replaces the page.
        await Assertions.Expect(page.Locator(".advanced-search-results")).ToBeVisibleAsync();
        await WaitUntilInteractiveAsync(page);
        var value = Values(page).GetByLabel("Valeur de « Libellé »", new() { Exact = true });
        await Assertions.Expect(value).ToHaveValueAsync(_marker);
        await value.FillAsync($"{_marker} changé");

        await page.GetByRole(AriaRole.Button, new() { Name = "Utiliser comme modèle", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(AppPaths.AdvancedSearch)}\\?entity=genres&criteria="));
        await WaitUntilInteractiveAsync(page);
        await Assertions.Expect(page.Locator("form.criteria .criteria-condition .criteria-hole")).ToHaveTextAsync($"« {_marker} changé »");
        await Assertions.Expect(page.Locator(".advanced-search-results")).ToHaveCountAsync(0);
    }

    [GeneratedRegex("/saved/[0-9a-f-]{36}$")]
    private static partial Regex ReplayWithoutValues();

    [GeneratedRegex(@"/saved/[0-9a-f-]{36}\?values=")]
    private static partial Regex ReplayWithValues();

    private static ILocator Values(IPage page) => page.Locator("form.criteria-replay");

    // Until its circuit renders it, the prerendered form of the criteria answers neither choices nor clicks.
    private static async Task WaitUntilInteractiveAsync(IPage page) =>
        // The handle of the value the wait returns, of no use.
        await (await page.WaitForFunctionAsync("() => document.querySelector('form.criteria[data-interactive]') !== null")).DisposeAsync();

    private async Task<SavedSearchForm> PostSavedSearchAsync(
        string name, IReadOnlyList<SearchCondition> conditions, IReadOnlyList<string> variables, EntityKind entity = EntityKind.Genre)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/saved-searches", new SavedSearchContent(
            name, null, entity, new SearchGroup(SearchOperator.And, conditions), variables));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SavedSearchForm>())!;
    }

    private async Task PostGenreAsync(string label)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/genres", new CreateGenreRequest(label));
        response.EnsureSuccessStatusCode();
    }
}
