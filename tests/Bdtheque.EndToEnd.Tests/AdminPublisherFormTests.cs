extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The entry form of a publisher and of its collections (visuel/saisie-editeur/contenu.md), on the application shared by the
/// tests: each test names its records with a marker of its own. Each journey of the administrator, through the browser: reaching
/// the form from the list, creating a publisher with its collections, modifying them, and the error of its saving.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminPublisherFormTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task List_LeadsToTheFormOfAPublisher_AndToANewOne(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Glénat {_marker}", null, []));
        var page = await OpenAsync(theme, $"{AppPaths.AdminPublishers}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Glénat {_marker}" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminEditPublisher(publisher.Id)));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Modifier l'éditeur");

        // Rendered by its circuit first: until then, the prerendered form answers no click, its breadcrumb's included.
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Fil d'Ariane" }).GetByRole(AriaRole.Link, new() { Name = "Éditeurs" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvel éditeur" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewPublisher));
    }

    [Theory, InEachTheme]
    public async Task Create_WithItsCollections_LeadsBackToTheList(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminNewPublisher);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByLabel("Nom(obligatoire)").FillAsync($"Delcourt {_marker}");
        await page.GetByLabel("Site web").FillAsync("https://www.editions-delcourt.fr");
        await AddCollectionAsync(page, "Shampooing");
        await AddCollectionAsync(page, "Encrages");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'éditeur" }).ClickAsync();

        // A record created leads back to the list (visuel/saisie-album/contenu.md).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminPublishers));
        using var api = Application.CreateApiClient();
        var created = Assert.Single((await api.GetFromJsonAsync<Page<PublisherAdminListItem>>($"/admin/publishers?q={_marker}"))!.Items);
        var saved = await GetAsync(created.Id);
        Assert.Equal("https://www.editions-delcourt.fr", saved.Website);
        // Its collections in the order of their names.
        Assert.Equal(["Encrages", "Shampooing"], saved.Collections.Select(c => c.Name));
    }

    [Theory, InEachTheme]
    public async Task Modify_RenamesRemovesRestoresAndAddsCollections_SavedWithThePublisher(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent(
            $"Casterman {_marker}", null, [new(null, "Écritures"), new(null, "Fac-similé"), new(null, "Les Romans (À suivre)")]));
        var page = await OpenAsync(theme, AppPaths.AdminEditPublisher(publisher.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByLabel("Nom de la collection").First.FillAsync("Écritures (poche)");
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer « Fac-similé" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer « Les Romans (À suivre) »" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Retirée à l'enregistrement")).ToHaveCountAsync(2);
        await page.GetByRole(AriaRole.Button, new() { Name = "Rétablir" }).Last.ClickAsync();
        await Assertions.Expect(page.GetByText("Retirée à l'enregistrement")).ToHaveCountAsync(1);
        await AddCollectionAsync(page, "Sakka");
        await Assertions.Expect(page.GetByText("Modifications non enregistrées")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        // A modification saved leads back to the list (visuel/saisie-album/contenu.md).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminPublishers));
        var saved = await GetAsync(publisher.Id);
        Assert.Equal(["Écritures (poche)", "Les Romans (À suivre)", "Sakka"], saved.Collections.Select(c => c.Name));
    }

    // The first field of every entry form gets the focus on arrival (choix-implementation/socle/frontend/structure.md, decision
    // of the user, #716): reached by a link of its list, which Blazor follows by an enhanced navigation, and once its circuit
    // has rendered it again; the field stays in the keyboard path.
    [Theory, InEachTheme]
    public async Task Arrival_ByALinkOfItsList_FocusesTheName(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminPublishers);

        // The button of the header; the empty list offers it too.
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvel éditeur" }).First.ClickAsync();
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var name = page.GetByLabel("Nom(obligatoire)");
        await Assertions.Expect(name).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.GetByLabel("Site web")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Assertions.Expect(name).ToBeFocusedAsync();
    }

    // Loaded by the browser, the same: the field the page marks, once its circuit has rendered it again.
    [Theory, InEachTheme]
    public async Task Arrival_LoadedByTheBrowser_FocusesTheName(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminNewPublisher);
        await page.ReloadAsync();
        await PageReadiness.WaitAsync(page);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await Assertions.Expect(page.GetByLabel("Nom(obligatoire)")).ToBeFocusedAsync();
    }

    [Theory, InEachTheme]
    public async Task Save_WithoutName_IsToCorrect_OnTheName_WhichGetsTheFocus(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminNewPublisher);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        // Without anything entered, there is nothing to create (visuel/saisie-album/contenu.md, #909).
        await page.Locator("#publisher-website").FillAsync("https://editeur.example");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'éditeur" }).ClickAsync();

        var error = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(error).ToContainTextAsync("Saisie à corriger");
        var name = page.GetByLabel("Nom(obligatoire)");
        await Assertions.Expect(name).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(name).ToBeFocusedAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewPublisher));
    }

    [Theory, InEachTheme]
    public async Task Save_RenamingACollectionAsAnother_IsToCorrect_OnTheRenamedOne_WhichGetsTheFocus(string theme)
    {
        // The collection renamed comes second: the focus goes to it, not to the first field in error. Renamed with another
        // case, it is the same name: the message under it cites the name as typed (decision of the user, #464).
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent(
            $"Dargaud {_marker}", null, [new(null, "Carnets"), new(null, "Escales")]));
        var page = await OpenAsync(theme, AppPaths.AdminEditPublisher(publisher.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var names = page.GetByLabel("Nom de la collection");
        await names.Last.FillAsync("carnets");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Saisie à corriger");
        await Assertions.Expect(names.First).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(names.Last).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(names.Last).ToBeFocusedAsync();
        const string refused =
            "« carnets » est déjà pris : deux noms qui ne diffèrent que par la casse ou les accents désignent la même collection de cet éditeur.";
        await Assertions.Expect(names.Last).ToHaveAccessibleDescriptionAsync(refused);

        // The name read put back, which nobody else has: the message still cites the name refused (#909), and there is nothing to
        // save, the button telling that the circuit handled what was typed before the message is read.
        await names.Last.FillAsync("Escales");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" })).ToBeDisabledAsync();
        await Assertions.Expect(names.Last).ToHaveAccessibleDescriptionAsync(refused);
    }

    [Theory, InEachTheme]
    public async Task Save_RemovingACollectionDesignatedSinceTheFormWasRead_IsRefused_NamingItAndWhatBlocksIt(string theme)
    {
        // A saved search designating the collection once the form is read: the removal is refused as any deletion, one line
        // per type of record blocking it (visuel/saisie-editeur/contenu.md, decision of the user, #471).
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent(
            $"Futuropolis {_marker}", null, [new(null, "Carnets"), new(null, "Escales")]));
        var page = await OpenAsync(theme, AppPaths.AdminEditPublisher(publisher.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer « Escales" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Retirée à l'enregistrement")).ToBeVisibleAsync();
        await PostAsync<SavedSearchForm>("/admin/saved-searches", new SavedSearchContent(
            $"Éditions Escales {_marker}", null, EntityKind.Edition,
            new SearchLink("publisherCollection", new SearchCriterion(
                "record", SearchComparison.Is, [publisher.Collections.Single(c => c.Name == "Escales").Id.ToString()])), []));
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        var error = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(error).ToContainTextAsync("La collection « Escales » ne peut pas être retirée : elle est encore utilisée par");
        await Assertions.Expect(error.GetByRole(AriaRole.Listitem)).ToHaveTextAsync(["1 recherche enregistrée : retirez la collection de ses critères."]);
        Assert.Equal(["Carnets", "Escales"], (await GetAsync(publisher.Id)).Collections.Select(c => c.Name));
    }

    // An action never moves what the screen already presents (visuel/charte-graphique/convivialite-et-efficacite.md, #856): a
    // collection removed keeps the height of its row, its name where its field wrote it, and the rows below their place.
    [Theory, InEachTheme]
    public async Task RemovingACollection_LeavesItsNameAndTheRowsBelowWhereTheyAre(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent(
            $"Dupuis {_marker}", null, [new(null, "Aire libre"), new(null, "Repérages")]));
        foreach (var width in new[] { 414, 1440 })
        {
            var page = await NewPageAsync(theme, new ViewportSize { Width = width, Height = 900 });
            await ApplicationHost.SignInAsync(page, AppPaths.AdminEditPublisher(publisher.Id));
            await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
            var rows = page.Locator(".publisher-collection");
            var before = await PlacesAsync(rows);

            await page.GetByRole(AriaRole.Button, new() { Name = "Retirer « Aire libre »" }).ClickAsync();
            await Assertions.Expect(page.GetByText("Retirée à l'enregistrement")).ToBeVisibleAsync();

            var after = await PlacesAsync(rows);
            Assert.Equal(before.Length, after.Length);
            Assert.All(before.Zip(after), place => Assert.Equal(place.First, place.Second, tolerance: 0.6));
        }

        // From the top of the first row: that of the second one, and where the name of the first one is written.
        static Task<double[]> PlacesAsync(ILocator rows) => rows.EvaluateAllAsync<double[]>("""
            rows => {
                const origin = rows[0].getBoundingClientRect();
                const name = rows[0].querySelector('.publisher-collection-name');
                const written = name.querySelector('input') ?? name;
                const style = getComputedStyle(written);
                const box = written.getBoundingClientRect();
                return [rows[1].getBoundingClientRect().top - origin.top,
                    box.left - origin.left + parseFloat(style.borderInlineStartWidth) + parseFloat(style.paddingInlineStart),
                    (box.top + box.bottom) / 2 - origin.top];
            }
            """);
    }

    /// <summary>
    /// Adds a collection and names it, once its row is rendered by the circuit: named before, the last row would still be
    /// the one before it.
    /// </summary>
    internal static async Task AddCollectionAsync(IPage page, string name)
    {
        var names = page.GetByLabel("Nom de la collection");
        var count = await names.CountAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nouvelle collection" }).ClickAsync();
        await Assertions.Expect(names).ToHaveCountAsync(count + 1);
        await names.Last.FillAsync(name);
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private async Task<PublisherForm> GetAsync(Guid id)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<PublisherForm>($"/admin/publishers/{id}"))!;
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
