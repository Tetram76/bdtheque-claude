extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.EndToEnd.Tests.Controls;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The entry form of an album (visuel/saisie-album/contenu.md), on the application shared by the tests: each test names its
/// records with a marker of its own. Each journey of the administrator, through the browser: creating an album and its
/// authors, modifying it, and the errors of its saving.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminAlbumFormTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task List_LeadsToTheFormOfAnAlbum_AndToANewOne(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Le Lotus bleu {_marker}"));
        var page = await OpenAsync(theme, $"{AppPaths.AdminAlbums}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier « Le Lotus bleu {_marker}" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminEditAlbum(album.Id)));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Modifier l'album");

        // Rendered by its circuit first: until then, the prerendered form answers no click, its breadcrumb's included.
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        // The first field gets the focus on arrival, once the circuit has rendered the form (choix-implementation/socle/frontend/
        // structure.md, decision of the user, #716).
        await Assertions.Expect(page.Locator("#album-series")).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Fil d'Ariane" }).GetByRole(AriaRole.Link, new() { Name = "Albums" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvel album" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewAlbum));
    }

    [Theory, InEachTheme]
    public async Task Create_WithItsSeriesAndAnAuthorFoundByTypingItsName_LeadsBackToTheList(string theme)
    {
        var series = await PostAsync<SeriesForm>("/admin/series", Series($"Série {_marker}", []));
        var author = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Auteur{_marker}", "Jean", null, null, null));
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbum);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Série" }).PressSequentiallyAsync($"Série {_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Série {_marker}", Exact = true }).ClickAsync();
        await page.GetByLabel("Titre").FillAsync($"Le Lotus bleu {_marker}");
        await Assertions.Expect(page.GetByLabel("Clé de tri")).ToHaveValueAsync($"Lotus bleu {_marker} [Le]");
        await page.GetByLabel("Tome", new() { Exact = true }).FillAsync("5");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un auteur au scénario" }).ClickAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Ajouter un auteur au scénario" }).PressSequentiallyAsync($"Auteur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Jean Auteur{_marker}" }).ClickAsync();
        await Assertions.Expect(page.Locator(".entry-form-subject")).ToHaveTextAsync($"Le Lotus bleu {_marker} (Série {_marker} - T. 5)");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'album" }).ClickAsync();

        // A record created leads back to the list (visuel/saisie-album/contenu.md).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums));
        using var api = Application.CreateApiClient();
        var created = Assert.Single((await api.GetFromJsonAsync<AlbumAdminList>($"/admin/albums?q={_marker}"))!.Albums.Items);
        var saved = await GetAsync(created.Album.Id);
        Assert.Equal(($"Le Lotus bleu {_marker}", series.Id, 5), (saved.Content.Title, saved.Content.SeriesId, saved.Content.VolumeNumber));
        Assert.Equal([new ContributionContent(author.Id, ContributionRole.Scenarist)], saved.Content.Contributions);
    }

    [Theory, InEachTheme]
    public async Task SortKey_ThatOfTheSeriesUntilATitleIsEntered_ThenEnteredByHand(string theme)
    {
        // Without a title, an album is sorted by the key of its series, which the field shows read-only, never by one entered
        // by hand (visuel/saisie-album/contenu.md, #465).
        await PostAsync<SeriesForm>("/admin/series", Series($"Les Marsupilamis {_marker}", []));
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbum);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        var sortKey = page.GetByLabel("Clé de tri");
        await Assertions.Expect(sortKey).Not.ToBeEditableAsync();
        await Assertions.Expect(sortKey).ToHaveValueAsync("");

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Série" }).PressSequentiallyAsync($"Les Marsupilamis {_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Les Marsupilamis {_marker}", Exact = true }).ClickAsync();
        await Assertions.Expect(sortKey).ToHaveValueAsync($"Marsupilamis {_marker} [Les]");
        await Assertions.Expect(sortKey).Not.ToBeEditableAsync();

        await page.GetByLabel("Titre").FillAsync($"Le Lotus bleu {_marker}");
        await Assertions.Expect(sortKey).ToHaveValueAsync($"Lotus bleu {_marker} [Le]");
        await Assertions.Expect(sortKey).ToBeEditableAsync();
        await sortKey.FillAsync($"Lotus {_marker}");
        await Assertions.Expect(page.GetByText("Manuelle", new() { Exact = true })).ToBeVisibleAsync();

        await page.GetByLabel("Titre").FillAsync("");
        await Assertions.Expect(sortKey).Not.ToBeEditableAsync();
    }

    [Theory, InEachTheme]
    public async Task Author_AddedOnTheSpot_IsCreatedAndCreditedWithTheAlbum(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un auteur au dessin" }).ClickAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Ajouter un auteur au dessin" }).PressSequentiallyAsync($"Jean Nouveau{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer l'auteur « Jean Nouveau{_marker} »" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvel auteur" });
        await Assertions.Expect(dialog.GetByLabel("Nom", new() { Exact = true })).ToHaveValueAsync($"Nouveau{_marker}");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter l'auteur" }).ClickAsync();

        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        // A modification saved leads back to the list (visuel/saisie-album/contenu.md).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums));
        var credited = Assert.Single((await GetAsync(album.Id)).Content.Contributions);
        Assert.Equal(ContributionRole.Illustrator, credited.Role);
    }

    [Theory, InEachTheme]
    public async Task UniverseAndGenre_AddedOnTheSpot_AreCreatedWithTheAlbum(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un genre" }).ClickAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Ajouter un genre" }).PressSequentiallyAsync($"Genre{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer le genre « Genre{_marker} »" }).ClickAsync();
        // Enter adds the genre, rather than sending the form of the album behind the dialog.
        var genreDialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouveau genre" });
        await genreDialog.GetByRole(AriaRole.Textbox, new() { Name = "Libellé" }).PressAsync("Enter");
        await Assertions.Expect(genreDialog).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un univers" }).ClickAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Ajouter un univers" }).PressSequentiallyAsync($"Quartier{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer l'univers « Quartier{_marker} »" }).ClickAsync();
        // Its name alone, never its parent (choix-implementation/socle/frontend/fiches-de-saisie.md, création sur place, #414).
        var universeDialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvel univers" });
        await Assertions.Expect(universeDialog.GetByRole(AriaRole.Combobox)).ToHaveCountAsync(0);
        await universeDialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter l'univers" }).ClickAsync();
        await Assertions.Expect(universeDialog).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".classification-tags").Nth(1)).ToContainTextAsync($"Quartier{_marker}");
        // Created only with the album, when it is saved.
        Assert.Empty((await GetAsync(album.Id)).References.Genres);
        using (var api = Application.CreateApiClient())
            Assert.Empty((await api.GetFromJsonAsync<Page<GenreListItem>>($"/catalog/genres?q=Genre{_marker}"))!.Items);

        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        // A modification saved leads back to the list (visuel/saisie-album/contenu.md).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums));
        var saved = (await GetAsync(album.Id)).References;
        Assert.Equal($"Genre{_marker}", Assert.Single(saved.Genres).Label);
        // At the top of the hierarchy, attached to a parent from its own panel.
        var universe = Assert.Single(saved.Universes);
        Assert.Equal(($"Quartier{_marker}", null), (universe.Universe.Name, universe.Universe.ParentId));
    }

    [Theory, InEachTheme]
    public async Task Series_AddedOnTheSpot_IsCreatedWithTheAlbum(string theme)
    {
        // visuel/saisie-album/contenu.md (decision of the user, #414): its title alone, the series created only with the album.
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbum);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Série" }).PressSequentiallyAsync($"Fourneaux{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer la série « Fourneaux{_marker} »" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle série" });
        await Assertions.Expect(dialog.GetByLabel("Titre")).ToHaveValueAsync($"Fourneaux{_marker}");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter la série" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Série" })).ToHaveValueAsync($"Fourneaux{_marker}");
        using (var api = Application.CreateApiClient())
            Assert.Empty((await api.GetFromJsonAsync<SeriesCatalogList>($"/catalog/series?q=Fourneaux{_marker}"))!.Series.Items);
        await page.GetByLabel("Titre").FillAsync($"Album {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'album" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums));
        using var client = Application.CreateApiClient();
        var series = Assert.Single((await client.GetFromJsonAsync<SeriesCatalogList>($"/catalog/series?q=Fourneaux{_marker}"))!.Series.Items);
        var created = Assert.Single((await client.GetFromJsonAsync<AlbumAdminList>($"/admin/albums?q=Album {_marker}"))!.Albums.Items);
        Assert.Equal(series.Id, (await GetAsync(created.Album.Id)).Content.SeriesId);
    }

    [Theory, InEachTheme]
    public async Task Save_WithAGenreCreatedOnTheSpotAlreadyTaken_DesignatesItsTag_WhichGetsTheFocus(string theme)
    {
        // visuel/saisie-album/contenu.md (decision of the user, #413): the case does not tell two genres apart.
        await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Polar{_marker}"));
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un genre" }).ClickAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Ajouter un genre" }).PressSequentiallyAsync($"polar{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer le genre « polar{_marker} »" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouveau genre" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter le genre" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Saisie à corriger");
        // Its removal, the only thing to act on in the tag, gets the focus, described by the message of the list of the genres.
        var removal = page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « polar{_marker} »" });
        await Assertions.Expect(removal).ToBeFocusedAsync();
        await Assertions.Expect(removal).ToBeInViewportAsync();
        await Assertions.Expect(removal).ToHaveAccessibleDescriptionAsync(
            $"« polar{_marker} » est déjà pris : deux libellés qui ne diffèrent que par la casse ou les accents désignent le même genre.");
        Assert.Empty((await GetAsync(album.Id)).References.Genres);
    }

    // visuel/saisie-album/contenu.md, rien à enregistrer (#909): accessible while a datum differs from what was read, as soon as
    // it is typed, so that the first click, from the field itself, saves.
    [Theory, InEachTheme]
    public async Task Save_IsAccessible_OnlyWhileSomethingDiffers_AndSavesByTheFirstClick(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" });
        await Assertions.Expect(save).ToBeDisabledAsync();

        await page.GetByLabel("Notes").PressSequentiallyAsync("À relire");
        await Assertions.Expect(save).ToBeEnabledAsync();
        await page.GetByLabel("Notes").FillAsync("");
        await Assertions.Expect(save).ToBeDisabledAsync();

        await page.GetByLabel("Notes").PressSequentiallyAsync("À relire");
        await save.ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums, album.Id));
        Assert.Equal("À relire", (await GetAsync(album.Id)).Content.PersonalNotes);
    }

    [Theory, InEachTheme]
    public async Task Save_WithoutTitleNorSeries_IsToCorrect_OnTheTitle_WhichGetsTheFocus(string theme)
    {
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbum);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        // Something entered, without which there is nothing to create, then from the bottom of the form, where the title is out of
        // sight.
        await page.GetByLabel("Notes").FillAsync("À compléter.");
        await page.Mouse.WheelAsync(0, 10_000);
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'album" }).ClickAsync();

        var error = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(error).ToContainTextAsync("Saisie à corriger");
        await Assertions.Expect(page.GetByLabel("Titre")).ToHaveAttributeAsync("aria-invalid", "true");
        // The field to correct gets the focus, scrolled into view.
        await Assertions.Expect(page.GetByLabel("Titre")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByLabel("Titre")).ToBeInViewportAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewAlbum));
    }

    [Theory, InEachTheme]
    public async Task Save_OfAnAlbumModifiedMeanwhile_OverwritesNothing_ShowsTheChanges_AndReloads(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);
        await UpdateAsync(album, album.Content with { Summary = "Modifié ailleurs" });

        await page.GetByLabel("Titre").FillAsync($"Autre titre {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        var error = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(error).ToContainTextAsync("Fiche modifiée entre-temps");
        await error.GetByRole(AriaRole.Button, new() { Name = "Voir mes changements" }).ClickAsync();
        var changes = page.GetByRole(AriaRole.Dialog, new() { Name = "Mes changements" });
        await Assertions.Expect(changes).ToContainTextAsync($"Autre titre {_marker}");
        Assert.True(await changes.EvaluateAsync<bool>("dialog => dialog.matches(':modal')"));
        await changes.GetByRole(AriaRole.Button, new() { Name = "Fermer" }).ClickAsync();
        Assert.Equal($"Album {_marker}", (await GetAsync(album.Id)).Content.Title);

        await error.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Résumé")).ToHaveValueAsync("Modifié ailleurs");
        await Assertions.Expect(page.GetByLabel("Titre")).ToHaveValueAsync($"Album {_marker}");

        // What was entered, offered again under its field (visuel/saisie-album/contenu.md, #329), then taken: the field is marked.
        var entered = page.Locator("#album-title-redo");
        await Assertions.Expect(entered).ToContainTextAsync($"Votre saisie : Autre titre {_marker}");
        await entered.GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Titre")).ToHaveValueAsync($"Autre titre {_marker}");
        await Assertions.Expect(entered).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("label[for=album-title] .modified-mark")).ToHaveTextAsync("Modifié");
    }

    // visuel/saisie-album/contenu.md, Tomaison (#929): the four fields of an omnibus on a single line on a wide screen, every mark
    // shown, and the box that makes the volumes covered appear where it was.
    [Theory, InEachTheme]
    public async Task Volume_OfAnOmnibus_HoldsOnASingleLine_EveryDatumModified_TheBoxCheckedStayingInPlace(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await NewPageInThemeAsync(theme, new() { Width = 1440, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
        await PageReadiness.WaitAsync(page);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        const string Place = "box => { const place = box.getBoundingClientRect(); return [place.left, place.top + scrollY]; }";
        var omnibus = page.GetByRole(AriaRole.Checkbox, new() { Name = "Intégrale" });
        var before = await omnibus.EvaluateAsync<double[]>(Place);
        const string Height = "block => block.getBoundingClientRect().height";
        var volume = page.Locator(".album-volume");
        var height = await volume.EvaluateAsync<double>(Height);

        await omnibus.CheckAsync();
        await page.GetByLabel("Du tome").FillAsync("1");
        await page.GetByLabel("Au tome").FillAsync("12");
        // More figures than its field shows are entered all the same, as the user types them.
        await page.GetByLabel("Numéro").ClearAsync();
        await page.GetByLabel("Numéro").PressSequentiallyAsync("12345");
        await Assertions.Expect(page.GetByLabel("Numéro")).ToHaveValueAsync("12345");
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Hors-série" }).CheckAsync();
        await Assertions.Expect(page.Locator(".album-volume .modified-mark")).ToHaveCountAsync(4);

        var after = await omnibus.EvaluateAsync<double[]>(Place);
        Assert.Equal(before[0], after[0], 0.5);
        Assert.Equal(before[1], after[1], 0.5);
        // The help of the volumes covered and every mark beside them: nothing below moves (#932).
        Assert.Equal(height, await volume.EvaluateAsync<double>(Height), 0.5);
        var tops = await page.Locator(".album-volume").EvaluateAsync<double[]>(
            "line => [...line.children].map(field => field.getBoundingClientRect().top)");
        Assert.Equal(4, tops.Length);
        Assert.All(tops, top => Assert.Equal(tops[0], top, 0.5));
        // As on the narrowest screen where the form has its full width in every theme.
        await page.SetViewportSizeAsync(1200, 900);
        await PageReadiness.WaitAsync(page);
        Assert.Equal(height, await volume.EvaluateAsync<double>(Height), 0.5);

        // Where the line wraps, the box stays level with the number beside it, its mark under it taking no height of it.
        await page.SetViewportSizeAsync(768, 900);
        await PageReadiness.WaitAsync(page);
        var (number, box) = (await page.GetByLabel("Numéro").BoundingBoxAsync(), await omnibus.BoundingBoxAsync());
        Assert.Equal(number!.Y + number.Height / 2, box!.Y + box.Height / 2, 1.5);
    }

    // What was entered in a box, offered again under it, makes it higher than the fields beside it: it stays in place.
    [Theory, InEachTheme(1440), InEachTheme(414)]
    public async Task Choices_AreLevelWithTheFieldBesideThem_AndHaveNoRoomAboveThemWhenAlone_OnceReloadedToo(string theme, int width)
    {
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await NewPageInThemeAsync(theme, new() { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
        await PageReadiness.WaitAsync(page);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        await UpdateAsync(album, album.Content with { Summary = "Modifié ailleurs" });
        await ChoicesLayout.AssertInPlaceAsync(page);

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Intégrale" }).CheckAsync();
        await Assertions.Expect(page.GetByLabel("Du tome")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Hors-série" }).CheckAsync();
        await ChoicesLayout.AssertInPlaceAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GetByRole(AriaRole.Alert).GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();
        await Assertions.Expect(page.Locator("#album-omnibus-redo")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#album-special-issue-redo")).ToBeVisibleAsync();
        await ChoicesLayout.AssertInPlaceAsync(page);
    }

    [Theory, InEachTheme]
    public async Task Series_WithAuthors_ChosenForAnAlbumWithout_GivesThemAtOnce_AndSaysSo(string theme)
    {
        var author = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Auteur{_marker}", null, null, null, null));
        await PostAsync<SeriesForm>("/admin/series", Series($"Série {_marker}", [new ContributionContent(author.Id, ContributionRole.Scenarist)]));
        var album = await CreateAlbumAsync(Content($"Album {_marker}"));
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Série" }).PressSequentiallyAsync($"Série {_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Série {_marker}", Exact = true }).ClickAsync();

        // As soon as the series is chosen, before any saving.
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Auteurs repris de la série" })).ToContainTextAsync($"Série {_marker}");
        await Assertions.Expect(page.Locator(".role-credits-line").First).ToContainTextAsync($"Auteur{_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbums));
        Assert.Equal([new ContributionContent(author.Id, ContributionRole.Scenarist)], (await GetAsync(album.Id)).Content.Contributions);
    }

    [Theory, InEachTheme]
    public async Task NewAlbum_SeriesChangedThroughNone_ReplacesTheAuthorsTakenFromTheFirst(string theme)
    {
        // fonctionnel/regles-metier/initialisation-des-contributions-depuis-la-serie.md: the authors are still those of the
        // first series, even once the cross has detached the album from it.
        var first = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Premier{_marker}", null, null, null, null));
        var second = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Second{_marker}", null, null, null, null));
        await PostAsync<SeriesForm>("/admin/series", Series($"Série A {_marker}", [new ContributionContent(first.Id, ContributionRole.Scenarist)]));
        await PostAsync<SeriesForm>("/admin/series", Series($"Série B {_marker}", [new ContributionContent(second.Id, ContributionRole.Scenarist)]));
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbum);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        var series = page.GetByRole(AriaRole.Combobox, new() { Name = "Série" });
        var scenario = page.Locator(".role-credits-line").First;

        await series.PressSequentiallyAsync($"Série A {_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Série A {_marker}", Exact = true }).ClickAsync();
        await Assertions.Expect(scenario).ToContainTextAsync($"Premier{_marker}");
        await page.Locator(".record-picker-clear").First.ClickAsync();
        // The field emptied by the circuit before typing: otherwise the typing could reach it before the clearing.
        await Assertions.Expect(series).ToHaveValueAsync("");
        await Assertions.Expect(page.Locator(".record-picker-clear")).ToHaveCountAsync(0);
        await series.PressSequentiallyAsync($"Série B {_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Série B {_marker}", Exact = true }).ClickAsync();

        await Assertions.Expect(scenario).ToContainTextAsync($"Second{_marker}");
        await Assertions.Expect(scenario).Not.ToContainTextAsync($"Premier{_marker}");
    }

    // visuel/charte-graphique/convivialite-et-efficacite.md (requirement of the user, #821): similar, without being identical; and
    // never dashed, as « Ajouter » is.
    [Theory, InEachTheme]
    public async Task Genre_OfTheSeries_IsPresentedAsAPalerTag_NeitherThatOfTheAlbumNorTheActionThatAddsOne(string theme)
    {
        var own = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Propre{_marker}"));
        var inherited = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Hérité{_marker}"));
        var series = await PostAsync<SeriesForm>("/admin/series", Series($"Série {_marker}", []) with { GenreIds = [inherited.Id] });
        var album = await CreateAlbumAsync(Content($"Album {_marker}") with { SeriesId = series.Id, GenreIds = [own.Id] });
        var page = await OpenAsync(theme, AppPaths.AdminEditAlbum(album.Id));
        // Rendered by its circuit first: the prerendered tags it replaces have no style any more.
        await ControlsPage.WaitUntilInteractiveAsync(page);

        const string Look = "e => { const s = getComputedStyle(e); return [s.backgroundColor, s.borderTopStyle, s.borderTopLeftRadius]; }";
        var ownLook = await page.Locator(".tag", new() { HasText = $"Propre{_marker}" }).EvaluateAsync<string[]>(Look);
        var inheritedLook = await page.Locator(".tag", new() { HasText = $"Hérité{_marker}" }).EvaluateAsync<string[]>(Look);

        Assert.Equal(ownLook[1..], inheritedLook[1..]);
        Assert.Equal("solid", inheritedLook[1]);
        Assert.NotEqual(ownLook[0], inheritedLook[0]);
    }

    // Back from the saving of an album renamed, the list browsed by initial, as the user left it, is placed under the entry of
    // its new title, on its page, its row signalled and brought into view (visuel/listes/principes-communs.md, fiche
    // enregistrée, #346).
    [Theory, InEachTheme]
    public async Task Saved_ListBrowsedByInitial_IsPlacedOnTheAlbumUnderItsNewEntry_ItsRowSignalledInView(string theme)
    {
        var album = await CreateAlbumAsync(Content($"Alpha {_marker}"));
        var page = await OpenAsync(theme, $"{AppPaths.AdminAlbums}?entry=A");
        await page.GotoAsync(AppPaths.AdminEditAlbum(album.Id));
        await PageReadiness.WaitAsync(page);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByLabel("Titre").FillAsync($"Zèbre {_marker}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(
            $@"^[a-z]+://[^/]+{AppPaths.AdminAlbums}\?entry=Z(&page=\d+)?&saved={album.Id}$"));
        var row = page.Locator("[role='row']").Filter(new() { Has = page.Locator(".saved-mark") });
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToContainTextAsync($"Zèbre {_marker}");
        await Assertions.Expect(row.Locator(".saved-mark")).ToHaveTextAsync("Enregistré");
        await Assertions.Expect(row).ToBeInViewportAsync();
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private static AlbumContent Content(string title) =>
        new(title, null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []);

    private static SeriesContent Series(string title, IReadOnlyList<ContributionContent> contributions) =>
        new(title, null, null, null, false, false, false, null, null, new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null),
            [], [], contributions);

    private Task<AlbumForm> CreateAlbumAsync(AlbumContent content) => PostAsync<AlbumForm>("/admin/albums", content);

    private async Task<AlbumForm> GetAsync(Guid id)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<AlbumForm>($"/admin/albums/{id}"))!;
    }

    private async Task UpdateAsync(AlbumForm album, AlbumContent content)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PutAsJsonAsync($"/admin/albums/{album.Id}", new UpdateAlbumRequest(content, album.Version));
        response.EnsureSuccessStatusCode();
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
