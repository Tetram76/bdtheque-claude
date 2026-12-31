extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Deletion;
using Bdtheque.Contracts.Enums;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The list of the authors of the administration (visuel/listes/liste-par-liste.md), on the application shared by the tests,
/// and the side panel of an author over the list (visuel/listes/saisie-selon-l-entite.md): each test names its authors with a marker of its own, and searches it. What the list shares with that of the albums (the
/// modal dialog, Escape) is pinned by AdminAlbumsTests, and what the panel shares with that of a universe, by
/// AdminUniversesTests.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminAuthorsTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task Menu_LeadsToTheList_WhoseFilDAraneLeadsBackToTheAdministration(string theme)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminHome);

        await page.GetByRole(AriaRole.Button, new() { Name = "Menu" }).ClickAsync();
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Plan de l'administration" })
            .GetByRole(AriaRole.Link, new() { Name = "Auteurs" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAuthors));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("Auteurs");
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Fil d'Ariane" }).GetByRole(AriaRole.Link, new() { Name = "Administration" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminHome));
    }

    [Theory, InEachTheme]
    public async Task Search_ThenTheNavigationByInitial_NarrowTheList_ByTheSortKey(string theme)
    {
        // Filed by last name, a pseudonym standing for the name: « Gibrat … », then « Gotlib … ».
        await CreateAuthorAsync($"Gibrat {_marker}", "Jean-Pierre", null);
        await CreateAuthorAsync($"Gotlieb {_marker}", "Marcel", $"Gotlib {_marker}");
        await CreateAuthorAsync($"Moebius {_marker}", null, null);
        var page = await OpenAsync(theme, AppPaths.AdminAuthors);

        await page.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher un auteur" }).FillAsync(_marker);
        await page.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher un auteur" }).PressAsync("Enter");

        await Assertions.Expect(Names(page)).ToHaveTextAsync([$"Jean-Pierre Gibrat {_marker}", $"Gotlib {_marker}", $"Moebius {_marker}"]);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Navigation par initiale" }).GetByRole(AriaRole.Link, new() { Name = "G", Exact = true }).ClickAsync();
        await Assertions.Expect(Names(page)).ToHaveTextAsync([$"Jean-Pierre Gibrat {_marker}", $"Gotlib {_marker}"]);
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAuthors, $"?q={_marker}&entry=G"));
    }

    [Theory, InEachTheme]
    public async Task New_InThePanel_TheAuthorSearched_TakesItsPlaceInTheList(string theme)
    {
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Créer l'auteur « {_marker} »" }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvel auteur" });
        // Interactive once its circuit has rendered it, which inserts the panel anew, opened again as a modal by the script of
        // the dialogs: what is typed before would be lost, and the dialog judged on the panel of the prerendering.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        Assert.True(await panel.EvaluateAsync<bool>("dialog => dialog.matches(':modal')"));
        // The search that finds no author proposes it as the name of the new one.
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Nom", Exact = true })).ToHaveValueAsync(_marker);
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Prénom" }).FillAsync("Jean");
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Pseudonyme" }).FillAsync($"JVH {_marker}");
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" }).FillAsync("Belge");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Créer l'auteur" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAuthors, criteria: $"q={_marker}"));
        await Assertions.Expect(Names(page)).ToHaveTextAsync([$"JVH {_marker} Enregistré"]);
        await Assertions.Expect(page.Locator(".row-entry-detail")).ToHaveTextAsync($"Jean {_marker}");
        await Assertions.Expect(page.Locator(".author-row:not(.author-row-head) .author-nationality")).ToHaveTextAsync("Belge");
    }

    // visuel/saisie-album/contenu.md, rien à enregistrer (#909).
    [Theory, InEachTheme]
    public async Task Edit_ItsSavingIsAccessible_OnlyWhileSomethingDiffers(string theme)
    {
        var author = await CreateAuthorAsync($"Hugo {_marker}", "Victor", null);
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}&edit={author.Id}");
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        var save = panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" });
        await Assertions.Expect(save).ToBeDisabledAsync();

        var firstName = panel.GetByRole(AriaRole.Textbox, new() { Name = "Prénom" });
        await firstName.FillAsync("Abel");
        await Assertions.Expect(save).ToBeEnabledAsync();
        await firstName.FillAsync("Victor");
        await Assertions.Expect(save).ToBeDisabledAsync();
    }

    [Theory, InEachTheme]
    public async Task Edit_WithoutLastNameNorPseudonym_IsRefusedInPlace_ThenSavedOnceCorrected(string theme)
    {
        var author = await CreateAuthorAsync($"Hugo {_marker}", "Victor", null);
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}");
        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Victor Hugo {_marker}" }).ClickAsync();
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);

        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nom", Exact = true }).FillAsync("");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        await Assertions.Expect(panel.Locator("[data-error-category=business]")).ToContainTextAsync("Renseignez au moins le nom ou le pseudonyme de l'auteur.");
        await Assertions.Expect(panel).ToContainTextAsync("Au moins le nom ou le pseudonyme.");
        // The field in cause gets the focus (visuel/listes/saisie-selon-l-entite.md).
        // Emptied, the last name is marked as modified, which its label then says too.
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Nom Modifié", Exact = true })).ToBeFocusedAsync();
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Pseudonyme" })).ToHaveAttributeAsync("aria-invalid", "true");
        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Pseudonyme" }).FillAsync($"VH {_marker}");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAuthors, author.Id, $"q={_marker}"));
        await Assertions.Expect(Names(page)).ToHaveTextAsync([$"VH {_marker} Enregistré"]);
        Assert.Equal(author.Id, (await GetAsync<AuthorForm>($"/admin/authors/{author.Id}")).Id);
    }

    // Deleted meanwhile, from another tab or device: the panel stays open with what was typed, and says so
    // (visuel/listes/saisie-selon-l-entite.md, #411), rather than creating the author anew or failing without a word.
    [Theory, InEachTheme]
    public async Task Edit_OfAnAuthorDeletedMeanwhile_KeepsThePanelOpen_AndSaysSo(string theme)
    {
        var author = await CreateAuthorAsync($"Disparu {_marker}", null, null);
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}&edit={author.Id}");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        await DeleteAuthorAsync(author);
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);

        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" }).FillAsync("Belge");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        var error = panel.Locator("[data-error-category=functional]");
        await Assertions.Expect(error).ToContainTextAsync("Fiche supprimée entre-temps");
        await Assertions.Expect(error).ToContainTextAsync("L'auteur a été supprimé entre-temps : rien n'a été enregistré.");
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" })).ToHaveValueAsync("Belge");
        using var api = Application.CreateApiClient();
        Assert.Empty((await api.GetFromJsonAsync<Page<AuthorAdminListItem>>($"/admin/authors?q={_marker}"))!.Items);
    }

    // The same over the record of the author in the consultation (visuel/saisie-auteur/contenu.md, #658): the record, which no
    // longer exists, says so, and its panel stays open over it with what was typed.
    [Theory, InEachTheme]
    public async Task Edit_FromItsRecord_OfAnAuthorDeletedMeanwhile_KeepsThePanelOpen_AndSaysSo(string theme)
    {
        var author = await CreateAuthorAsync($"Disparu {_marker}", null, null);
        // The record being public, the administrator signs in first.
        var page = await OpenAsync(theme, AppPaths.AdminHome);
        await page.GotoAsync(AppPaths.AuthorRecordWithEntry(author.Id));
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        await DeleteAuthorAsync(author);
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);

        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" }).FillAsync("Belge");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        await Assertions.Expect(panel.Locator("[data-error-category=functional]")).ToContainTextAsync("Fiche supprimée entre-temps");
        await Assertions.Expect(panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" })).ToHaveValueAsync("Belge");
    }

    // Changed meanwhile: nothing overwritten; « Recharger la fiche » presents the author as it now is, within the panel, and
    // offers again what was typed (visuel/saisie-album/contenu.md, #329), which « Reprendre » puts back, marked as modified.
    [Theory, InEachTheme]
    public async Task Edit_OfAnAuthorChangedMeanwhile_IsReloadedAtItsCurrentState(string theme)
    {
        var author = await CreateAuthorAsync($"Change {_marker}", null, null);
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}&edit={author.Id}");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        using (var api = Application.CreateApiClient())
        {
            (await api.PutAsJsonAsync($"/admin/authors/{author.Id}", new UpdateAuthorRequest(author.LastName, null, null, null, "Suisse", author.Version)))
                .EnsureSuccessStatusCode();
        }
        // Interactive once its circuit has rendered it: what is typed before would be lost.
        await PageReadiness.WaitUntilEntryPanelInteractiveAsync(page);

        await panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" }).FillAsync("Belge");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Modifier l'auteur" });
        await Assertions.Expect(panel.Locator("[data-error-category=functional]")).ToContainTextAsync("rien n'a été écrasé");
        await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Voir mes changements" })).ToHaveCountAsync(0);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();

        var nationality = panel.GetByRole(AriaRole.Textbox, new() { Name = "Nationalité" });
        await Assertions.Expect(nationality).ToHaveValueAsync("Suisse");
        await Assertions.Expect(panel.Locator("[data-error-category]")).ToHaveCountAsync(0);
        await Assertions.Expect(panel.Locator(".redo-line")).ToContainTextAsync("Votre saisie : Belge");
        await panel.Locator(".redo-line").GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();
        await Assertions.Expect(nationality).ToHaveValueAsync("Belge");
        await Assertions.Expect(panel.Locator("label[for=author-nationality] .modified-mark")).ToHaveTextAsync("Modifié");
    }

    [Theory, InEachTheme]
    public async Task Deletion_ConfirmedInAModalDialog_TakesTheAuthorOutOfTheList(string theme)
    {
        await CreateAuthorAsync($"Asupprimer {_marker}", null, null);
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}");

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « Asupprimer {_marker}" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Supprimer cet auteur ?" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAuthors, $"?q={_marker}"));
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync($"Aucun auteur ne correspond à « {_marker} ».");
    }

    [Theory, InEachTheme]
    public async Task Deletion_OfACreditedAuthor_IsRefused_AndSaysWhatToDo(string theme)
    {
        var author = await CreateAuthorAsync($"Credite {_marker}", null, null);
        await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {_marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [],
            [new(author.Id, ContributionRole.Illustrator)]));
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}");

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « Credite {_marker}" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer…" }).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Suppression impossible" });
        await Assertions.Expect(dialog).ToContainTextAsync("1 album : retirez l'auteur de ses contributions, ou fusionnez-le avec un autre auteur.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Fermer" })).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer définitivement" })).ToHaveCountAsync(0);
    }

    [Theory, InEachTheme]
    public async Task Merge_SearchesTheOtherAuthor_AndContinuesWithTheOneChosen(string theme)
    {
        var author = await CreateAuthorAsync($"Giraud {_marker}", "Jean", null);
        var other = await CreateAuthorAsync($"Giraud {_marker}", null, $"Moebius {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminAuthors}?q={_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « Jean Giraud {_marker}" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Fusionner avec un autre auteur…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Fusionner deux auteurs" });

        await dialog.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher l'autre auteur" }).FillAsync(_marker);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Rechercher" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Radio)).ToHaveCountAsync(1);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminMergeAuthors, $"?other={other.Id}&author={author.Id}"));
    }

    [Theory]
    [InEachTheme(414)]
    [InEachTheme(768)]
    [InEachTheme(1024)]
    [InEachTheme(1180)]
    [InEachTheme(1440)]
    public async Task Rows_AtEveryWidth_LeaveTheNameItsRoom_WithoutTheListOverflowing(string theme, int width)
    {
        await CreateAuthorAsync($"Van den Bogaert-Delacroix {_marker}", "Jean-Christophe", null);
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, $"{AppPaths.AdminAuthors}?q={_marker}");
        await PageReadiness.WaitAsync(page);

        var name = await page.Locator(".row-entry").EvaluateAsync<double>("name => name.getBoundingClientRect().width");
        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");

        Assert.True(name >= 120, $"{theme} at {width}px: the name is {name}px wide.");
        Assert.False(overflow, $"{theme} at {width}px: the page overflows sideways.");
        // At the width of the mockups' desktop, the table has all its columns, the secondary ones included.
        if (width == 1440)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Columnheader, new() { Name = "Nationalité" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Columnheader, new() { Name = "Modifié" })).ToBeVisibleAsync();
        }
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private static ILocator Names(IPage page) => page.GetByRole(AriaRole.Table, new() { Name = "Auteurs" }).Locator(".row-entry");

    private Task<AuthorForm> CreateAuthorAsync(string lastName, string? firstName, string? pseudonym) =>
        PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest(lastName, firstName, pseudonym, null, null));

    private async Task DeleteAuthorAsync(AuthorForm author)
    {
        using var api = Application.CreateApiClient();
        var impact = await api.GetFromJsonAsync<DeletionImpact>($"/admin/authors/{author.Id}/deletion-impact");
        (await api.DeleteAsync($"/admin/authors/{author.Id}?version={author.Version}&fingerprint={Uri.EscapeDataString(impact!.Fingerprint)}"))
            .EnsureSuccessStatusCode();
    }

    private async Task<TForm> GetAsync<TForm>(string path)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<TForm>(path))!;
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
