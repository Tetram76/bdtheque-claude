extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Deletion;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The list of the genres of the administration (visuel/listes/liste-par-liste.md), on the application shared by the tests:
/// a genre changed in its row and a new one added in the dialog of a genre created on the spot
/// (visuel/listes/saisie-selon-l-entite.md), each
/// test naming its genres with a marker of its own, and searching it. What the list shares with the other lists (dialogs,
/// Escape, widths) is pinned by AdminAlbumsTests and AdminPublishersTests.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminGenresTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task Menu_LeadsToTheList(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.GetByRole(AriaRole.Button, new() { Name = "Menu" }).ClickAsync();
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Plan de l'administration" })
            .GetByRole(AriaRole.Link, new() { Name = "Genres" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("Genres");
    }

    [Theory, InEachTheme]
    public async Task Search_ThenTheNavigationByInitial_NarrowTheList_ByLabel(string theme)
    {
        await CreateGenreAsync($"Polar {_marker}");
        await CreateGenreAsync($"Aventure {_marker}");
        await CreateGenreAsync($"Animalier {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Navigation par initiale" }).GetByRole(AriaRole.Link, new() { Name = "A", Exact = true }).ClickAsync();

        await Assertions.Expect(Labels(page)).ToHaveTextAsync([$"Animalier {_marker}", $"Aventure {_marker}"]);
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres, $"?q={_marker}&entry=A"));
    }

    // The cross of the search field (visuel/liste-albums/controles.md), in the muted text, next to the field in the keyboard
    // path: it leads to the list without its search, its entry kept, as « Effacer la recherche » does; the field emptied, the
    // cross goes with its text, and comes back with a text typed.
    [Theory, InEachTheme]
    public async Task Search_ItsCross_LeadsToTheListWithoutTheSearch_KeepingItsEntry(string theme)
    {
        await CreateGenreAsync($"Polar {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}&entry=P");
        var field = page.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher un genre" });
        var cross = page.Locator("form.list-search").GetByRole(AriaRole.Link, new() { Name = "Effacer la recherche" });
        await Assertions.Expect(cross).ToBeVisibleAsync();
        Assert.True(await cross.EvaluateAsync<bool>(Headers.HeaderTests.SameColorAs("--color-text-muted")), "The cross is not in the muted text.");

        await field.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(cross).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres, "?entry=P"));
        await Assertions.Expect(field).ToHaveValueAsync("");
        await Assertions.Expect(cross).ToBeHiddenAsync();

        await field.FillAsync(_marker);
        await Assertions.Expect(cross).ToBeVisibleAsync();
    }

    // In the merge dialog, the cross of the search of the other genre leads back to the dialog before any search.
    [Theory, InEachTheme]
    public async Task Merge_TheCrossOfItsSearch_LeadsBackToTheDialogBeforeAnySearch(string theme)
    {
        var genre = await CreateGenreAsync($"Polar {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}&merge={genre.Id}&mergeQ=zz{_marker}");
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Fusionner deux genres" });

        await dialog.GetByRole(AriaRole.Link, new() { Name = "Effacer la recherche" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres, $"?q={_marker}&merge={genre.Id}"));
        await Assertions.Expect(dialog.GetByRole(AriaRole.Searchbox)).ToHaveValueAsync("");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Effacer la recherche" })).ToBeHiddenAsync();
    }

    [Theory, InEachTheme]
    public async Task Edit_InItsRow_SavesTheLabel_AndLeadsBackToTheList(string theme)
    {
        await CreateGenreAsync($"Polar {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Polar {_marker}" }).ClickAsync();
        var label = page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Polar {_marker}" });
        await Assertions.Expect(label).ToBeFocusedAsync();
        await label.FillAsync($"Roman noir {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminGenres, criteria: $"q={_marker}"));
        await Assertions.Expect(Labels(page)).ToHaveTextAsync([$"Roman noir {_marker} Enregistré"]);
    }

    // The row has no circuit: a script follows its field (wwwroot/nothing-to-save.js; visuel/saisie-album/contenu.md, rien à
    // enregistrer, #909).
    [Theory, InEachTheme]
    public async Task Edit_InItsRow_ItsSavingIsAccessible_OnlyWhileTheLabelDiffers(string theme)
    {
        await CreateGenreAsync($"Polar {_marker}");
        await CreateGenreAsync($"Western {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");
        // Reached by an enhanced navigation, which starts no page: the script follows the row all the same.
        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Polar {_marker}" }).ClickAsync();
        var label = page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Polar {_marker}" });
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" });
        await Assertions.Expect(label).ToBeFocusedAsync();
        await Assertions.Expect(save).ToBeDisabledAsync();

        await label.PressSequentiallyAsync("s");
        await Assertions.Expect(save).ToBeEnabledAsync();
        await label.FillAsync($"Polar {_marker}");
        await Assertions.Expect(save).ToBeDisabledAsync();
        // Enter saves nothing either.
        await label.PressAsync("Enter");
        await Assertions.Expect(label).ToBeVisibleAsync();

        // Refused, nothing was saved: it can be tried again, even with the label read.
        await label.FillAsync($"western {_marker}");
        await save.ClickAsync();
        await Assertions.Expect(page.Locator("form.genre-row .field-error")).ToBeVisibleAsync();
        await Assertions.Expect(save).ToBeEnabledAsync();
        await label.FillAsync($"Polar {_marker}");
        await Assertions.Expect(save).ToBeEnabledAsync();

        // Another row opened in its place starts from its own label.
        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Western {_marker}" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Western {_marker}" })).ToHaveValueAsync($"Western {_marker}");
        await Assertions.Expect(save).ToBeDisabledAsync();
    }

    [Theory, InEachTheme]
    public async Task New_ItsCreationIsAccessible_OnlyOnceSomethingIsTyped(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminNewGenre);
        var create = page.GetByRole(AriaRole.Button, new() { Name = "Ajouter le genre" });
        var label = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouveau genre" }).GetByRole(AriaRole.Textbox, new() { Name = "Libellé" });
        await Assertions.Expect(create).ToBeDisabledAsync();

        await label.FillAsync("Western");
        await Assertions.Expect(create).ToBeEnabledAsync();
        await label.FillAsync("");
        await Assertions.Expect(create).ToBeDisabledAsync();
    }

    // The numbers of a genre without any album nor series say nothing on two lines, and leave no gap under the field: its buttons
    // are level with it, as on a wider screen (visuel/listes/saisie-selon-l-entite.md, #867).
    [Theory, InEachTheme(414), InEachTheme(1440)]
    public async Task Edit_InItsRow_ItsButtonsAreLevelWithTheField(string theme, int width)
    {
        var genre = await CreateGenreAsync($"Conte {_marker}");
        var page = await NewPageAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, $"{AppPaths.AdminGenres}?q={_marker}&edit={genre.Id}");
        await PageReadiness.WaitAsync(page);

        await AssertLevelAsync();

        // Refused, its message under the field moves neither.
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Libellé de" }).FillAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".genre-main .field-error")).ToBeVisibleAsync();
        await AssertLevelAsync();

        async Task AssertLevelAsync()
        {
            var middles = await page.EvaluateAsync<double[]>("""
                () => [...document.querySelectorAll('form.genre-row input[type=text], form.genre-row .genre-actions > *')]
                    .map(element => element.getBoundingClientRect()).map(box => (box.top + box.bottom) / 2)
                """);
            Assert.Equal(3, middles.Length);
            Assert.All(middles, middle => Assert.Equal(middles[0], middle, 0.5));
        }
    }

    // Read, the row of such a genre holds on one line, its label centred on its actions (visuel/listes/principes-communs.md, ligne).
    [Theory, InEachTheme(414), InEachTheme(1440)]
    public async Task Row_OfAGenreWithoutWorks_HasItsLabelLevelWithItsActions(string theme, int width)
    {
        await CreateGenreAsync($"Conte {_marker}");
        var page = await NewPageAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, $"{AppPaths.AdminGenres}?q={_marker}");
        await PageReadiness.WaitAsync(page);

        var middles = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.genre-row:not(.genre-row-head) :is(.genre-main, .genre-actions)')]
                .map(element => element.getBoundingClientRect()).map(box => (box.top + box.bottom) / 2)
            """);

        Assert.Equal(2, middles.Length);
        Assert.Equal(middles[0], middles[1], 0.5);
    }

    // Opened from another page, by the latest changes of the home of the administration: an enhanced navigation to another
    // path, after which Blazor gives the focus to the field (FocusOnNavigate). The field stays in the keyboard path, as on
    // a page that the browser loads.
    [Theory, InEachTheme]
    public async Task Edit_InItsRow_OpenedFromAnotherPage_KeepsTheLabelInTheKeyboardPath(string theme)
    {
        await CreateGenreAsync($"Western {_marker}");
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.Locator(".admin-change", new() { HasText = $"Western {_marker}" })
            .GetByRole(AriaRole.Link, new() { Name = "Modifier" }).ClickAsync();
        var label = page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Western {_marker}" });
        await Assertions.Expect(label).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Annuler" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");

        await Assertions.Expect(label).ToBeFocusedAsync();
    }

    // The browser applies autofocus once in a document, and Blazor gives the focus only on another path: every row opened after
    // the first one relies on a script (wwwroot/row-focus.js).
    [Theory, InEachTheme]
    public async Task Edit_InItsRow_GivesTheFocusToTheLabel_EachTimeARowIsOpened(string theme)
    {
        await CreateGenreAsync($"Polar {_marker}");
        await CreateGenreAsync($"Western {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        var polar = await EditAsync("Polar");
        await page.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(polar).ToBeHiddenAsync();
        var western = await EditAsync("Western");
        // Another row opened in place of the one being changed.
        await EditAsync("Polar");

        // Refused, the label to correct takes the focus back from the button.
        await polar.FillAsync($"western {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator("form.genre-row .field-error")).ToBeVisibleAsync();
        await Assertions.Expect(western).ToBeHiddenAsync();
        await Assertions.Expect(polar).ToBeFocusedAsync();

        async Task<ILocator> EditAsync(string label)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « {label} {_marker}" }).ClickAsync();
            var field = page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « {label} {_marker}" });
            await Assertions.Expect(field).ToBeFocusedAsync();
            return field;
        }
    }

    [Theory, InEachTheme]
    public async Task New_InTheDialogOfAGenreCreatedOnTheSpot_AddsTheGenre(string theme)
    {
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = "Nouveau genre" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouveau genre" });
        Assert.True(await dialog.EvaluateAsync<bool>("dialog => dialog.matches(':modal')"));
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Libellé" }).FillAsync($"Western {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter le genre" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminGenres, criteria: $"q={_marker}"));
        await Assertions.Expect(Labels(page)).ToHaveTextAsync([$"Western {_marker} Enregistré"]);
    }

    [Theory, InEachTheme]
    public async Task New_ALabelTakenInAnotherCaseAndWithoutItsAccents_IsRefusedInTheDialog(string theme)
    {
        await CreateGenreAsync($"Épopée {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminNewGenre}&q={_marker}");

        var label = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouveau genre" }).GetByRole(AriaRole.Textbox, new() { Name = "Libellé" });
        await label.FillAsync($"EPOPEE {_marker}");
        // Enter sends the form of the dialog, which holds its submission (wwwroot/modal-dialog.js).
        await label.PressAsync("Enter");

        await Assertions.Expect(page.Locator("form.genre-new")).ToContainTextAsync(
            $"« EPOPEE {_marker} » est déjà pris : deux libellés qui ne diffèrent que par la casse ou les accents désignent le même genre.");
        await Assertions.Expect(label).ToHaveValueAsync($"EPOPEE {_marker}");
        await Assertions.Expect(label).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(Labels(page)).ToHaveTextAsync([$"Épopée {_marker}"]);
    }

    [Theory, InEachTheme]
    public async Task Edit_Cancelled_LeavesTheGenreAsItWas(string theme)
    {
        await CreateGenreAsync($"Humour {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Humour {_marker}" }).ClickAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Humour {_marker}" }).FillAsync("Autre chose");
        await page.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres, $"?q={_marker}"));
        await Assertions.Expect(Labels(page)).ToHaveTextAsync([$"Humour {_marker}"]);
    }
    // Deleted meanwhile, from another tab or device: the row stays open with what was typed, and says so
    // (visuel/listes/saisie-selon-l-entite.md, #411), even though the list no longer shows the genre.
    [Theory, InEachTheme]
    public async Task Edit_OfAGenreDeletedMeanwhile_KeepsItsRowOpen_AndSaysSo(string theme)
    {
        var genre = await CreateGenreAsync($"Disparu {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}&edit={genre.Id}");
        using (var api = Application.CreateApiClient())
        {
            var impact = await api.GetFromJsonAsync<DeletionImpact>($"/admin/genres/{genre.Id}/deletion-impact");
            (await api.DeleteAsync($"/admin/genres/{genre.Id}?version={genre.Version}&fingerprint={Uri.EscapeDataString(impact!.Fingerprint)}"))
                .EnsureSuccessStatusCode();
        }

        await page.GetByRole(AriaRole.Textbox, new() { Name = $"Libellé de « Disparu {_marker}" }).FillAsync($"Revenu {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        var error = page.Locator("form.genre-row [data-error-category=functional]");
        await Assertions.Expect(error).ToContainTextAsync("Le genre a été supprimé entre-temps : rien n'a été enregistré.");
        await Assertions.Expect(page.Locator("form.genre-row input[type=text]")).ToHaveValueAsync($"Revenu {_marker}");
    }


    [Theory, InEachTheme]
    public async Task Deletion_ConfirmedInAModalDialog_TakesTheGenreOutOfTheList(string theme)
    {
        await CreateGenreAsync($"À supprimer {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminGenres}?q={_marker}");

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « À supprimer {_marker}" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer…" }).ClickAsync();
        await page.GetByRole(AriaRole.Alertdialog, new() { Name = "Supprimer ce genre ?" })
            .GetByRole(AriaRole.Button, new() { Name = "Supprimer définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminGenres, $"?q={_marker}"));
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync($"Aucun genre ne correspond à « {_marker} ».");
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private static ILocator Labels(IPage page) => page.GetByRole(AriaRole.Table, new() { Name = "Genres" }).Locator(".row-entry");

    private async Task<GenreForm> CreateGenreAsync(string label)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/genres", new CreateGenreRequest(label));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GenreForm>())!;
    }
}
