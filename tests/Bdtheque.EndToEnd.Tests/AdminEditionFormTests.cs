extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using frontend::Bdtheque.Frontend.Navigation;
using SkiaSharp;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The entry form of an edition and of an edition targeted by a purchase intent (visuel/saisie-edition/contenu.md), on the
/// application shared by the tests: each test creates its own album and publisher, named with a marker of its own. Each journey
/// of the administrator, through the browser: a new edition from the page of the editions of its album, its modification, a new
/// purchase intent on a new edition and its modification, the check of an ISBN, and the error of a saving.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminEditionFormTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task NewEdition_FromThePageOfTheEditions_IsCreated_AndLeadsBackToIt(string theme)
    {
        var publisher = await CreatePublisherAsync();
        var collection = await PostAsync<PublisherCollectionForm>(
            $"/admin/publishers/{publisher.Id}/collections", new CreatePublisherCollectionRequest($"Collection{_marker}", publisher.Version));
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle édition" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewAlbumEdition(album.Id)));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Nouvelle édition");
        // The first field gets the focus on arrival, once the circuit has rendered the form (choix-implementation/socle/frontend/
        // structure.md, decision of the user, #716).
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Éditeur{_marker}", Exact = true }).ClickAsync();
        var collectionField = page.GetByRole(AriaRole.Combobox, new() { Name = "Collection" });
        await Assertions.Expect(collectionField).ToBeEnabledAsync();
        await collectionField.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = $"Collection{_marker}", Exact = true }).ClickAsync();
        await Assertions.Expect(collectionField).ToHaveTextAsync($"Collection{_marker}");
        await page.GetByLabel("Année d'édition").FillAsync("1963");
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Achat" });
        await page.GetByLabel("Montant").First.FillAsync("10,95");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        // A record created leads back to where it was opened: the page of the editions of its album, which signals it
        // (visuel/saisie-edition/contenu.md, #715).
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var edition = Assert.Single((await GetEditionsPageAsync(album.Id)).Editions).Edition;
        var saved = await GetEditionAsync(album.Id, edition.Id);
        Assert.Equal((collection.Id, 1963, AcquisitionMode.Purchase, 10.95m, "EUR"),
            (saved.Content.PublisherCollectionId, saved.Content.PublicationYear, saved.Content.AcquisitionMode, saved.Content.AcquisitionAmount,
                saved.Content.AcquisitionCurrency));
    }

    // The field of the personal reference is wide enough for its placeholder (visuel/saisie-edition/contenu.md, #822).
    [Theory, InEachTheme]
    public async Task PersonalReference_ShowsItsWholePlaceholder(string theme)
    {
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await PlaceholderFit.AssertWholeAsync(page.GetByPlaceholder("N° de rangement…"), theme);
    }

    [Theory, InEachTheme]
    public async Task NewEdition_WithItsPublisherAddedOnTheSpot_CreatesBoth(string theme)
    {
        // visuel/saisie-edition/contenu.md (decision of the user, #414): its name alone, the publisher created only with the edition.
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var publisher = page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true });
        await publisher.PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer l'éditeur « Éditeur{_marker} »" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvel éditeur" });
        await Assertions.Expect(dialog.GetByLabel("Nom")).ToHaveValueAsync($"Éditeur{_marker}");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter l'éditeur" }).ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);
        await Assertions.Expect(publisher).ToHaveValueAsync($"Éditeur{_marker}");
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Achat" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var edition = Assert.Single((await GetEditionsPageAsync(album.Id)).Editions).Edition;
        var saved = await GetEditionAsync(album.Id, edition.Id);
        Assert.Equal($"Éditeur{_marker}", saved.References.Publisher!.Name);
    }

    [Theory, InEachTheme]
    public async Task NewEdition_WithItsCollectionAddedOnTheSpot_ToItsPublisherAddedOnTheSpot_CreatesBoth(string theme)
    {
        // visuel/saisie-edition/contenu.md (decision of the user, #414): « Nouvelle collection… » ends the list of the collections
        // of the publisher chosen, even one added on the spot; both are created with the edition.
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Créer l'éditeur « Éditeur{_marker} »" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvel éditeur" }).GetByRole(AriaRole.Button, new() { Name = "Ajouter l'éditeur" }).ClickAsync();

        var collection = page.GetByRole(AriaRole.Combobox, new() { Name = "Collection" });
        await collection.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = "Nouvelle collection…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle collection" });
        await dialog.GetByLabel("Nom").FillAsync($"Collection{_marker}");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter la collection" }).ClickAsync();
        await Assertions.Expect(collection).ToHaveTextAsync($"Collection{_marker}");
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Achat" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var edition = Assert.Single((await GetEditionsPageAsync(album.Id)).Editions).Edition;
        var saved = await GetEditionAsync(album.Id, edition.Id);
        Assert.Equal(($"Collection{_marker}", saved.References.Publisher!.Id),
            (saved.References.PublisherCollection!.Name, saved.References.PublisherCollection.PublisherId));
    }

    [Theory, InEachTheme]
    public async Task Edition_Modified_FreeOnceGiven_IsSaved(string theme)
    {
        var publisher = await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var edition = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 1963, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Purchase, false, null, 10m, "EUR", false, null, null, null, null),
            album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminEditEdition(album.Id, edition.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await Assertions.Expect(page.GetByText("Prix d'achat", new() { Exact = true })).ToBeVisibleAsync();
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Offerte" });
        // The labels follow the mode (fonctionnel/presentation/libelles-contextuels-sur-l-edition.md).
        await Assertions.Expect(page.GetByText("Valeur d'acquisition", new() { Exact = true })).ToBeVisibleAsync();
        await page.GetByLabel("Gratuite").CheckAsync();
        await Assertions.Expect(page.GetByLabel("Montant").First).ToBeDisabledAsync();
        await Assertions.Expect(page.GetByLabel("Montant").First).ToHaveValueAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var saved = await GetEditionAsync(album.Id, edition.Id);
        Assert.Equal((AcquisitionMode.Gift, true, null), (saved.Content.AcquisitionMode, saved.Content.IsFree, saved.Content.AcquisitionAmount));
    }

    [Theory, InEachTheme]
    public async Task NewPurchaseIntent_OnANewEdition_IsCreated_ThenModifiedFromItsMenu(string theme)
    {
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = "Nouvelle intention d'acquisition" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Sur une nouvelle édition…" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewPurchaseIntent(album.Id)));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        // The minimum of fields: neither copy nor value (fonctionnel/regles-metier/intention-d-acquisition.md#réalisation-dune-intention).
        await Assertions.Expect(page.GetByLabel("Mode d'acquisition")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Éditeur{_marker}", Exact = true }).ClickAsync();
        await page.GetByLabel("Année d'édition").FillAsync("2013");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'intention d'acquisition" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".intent-row")).ToContainTextAsync($"Éditeur{_marker} [2013]");

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur l'intention : « Éditeur{_marker} [2013]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Modifier l'intention" }).ClickAsync();
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Modifier l'intention d'acquisition");
        await page.GetByLabel("Année d'édition").FillAsync("2014");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".intent-row")).ToContainTextAsync($"Éditeur{_marker} [2014]");
        // The row of the intent saved signalled, as the record saved of a list (visuel/editions-album/contenu.md, #715).
        await Assertions.Expect(page.Locator(".intent-row").Filter(new() { Has = page.Locator(".saved-mark") })).ToContainTextAsync($"Éditeur{_marker} [2014]");
    }

    [Theory, InEachTheme]
    public async Task Isbn_Inconsistent_IsAWarning_AndTheEditionIsSavedWithIt(string theme)
    {
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Éditeur{_marker}", Exact = true }).ClickAsync();
        var isbn = page.GetByLabel("ISBN");
        await isbn.FillAsync("978-2-203-00120-6");
        await Assertions.Expect(page.Locator("#edition-isbn-help")).ToHaveTextAsync("Chiffre de contrôle correct.");
        await isbn.FillAsync("978-2-203-00120-7");
        await Assertions.Expect(page.Locator("#edition-isbn-help")).ToContainTextAsync("Chiffre de contrôle incohérent");
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Échange" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var edition = Assert.Single((await GetEditionsPageAsync(album.Id)).Editions).Edition;
        Assert.Equal("978-2-203-00120-7", edition.Isbn);
    }

    [Theory, InEachTheme]
    public async Task Save_WithoutModeOfAcquisition_IsToCorrect_OnTheMode_WhichGetsTheFocus(string theme)
    {
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Éditeur{_marker}", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Saisie à corriger");
        var mode = page.GetByLabel("Mode d'acquisition");
        await Assertions.Expect(mode).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(mode).ToBeFocusedAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminNewAlbumEdition(album.Id)));
    }

    // An amount and its currency are side by side, whatever the width of the font of the theme (visuel/saisie-edition/contenu.md,
    // Valeur, #857).
    [Theory, InEachTheme(1440), InEachTheme(414)]
    public async Task Amount_AndItsCurrency_AreSideBySide(string theme, int width)
    {
        var album = await CreateAlbumAsync();
        var page = await NewPageInThemeAsync(theme, new() { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitAsync(page);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        foreach (var id in new[] { "edition-price", "edition-initial" })
        {
            var amount = (await page.Locator($"#{id}").BoundingBoxAsync())!;
            var currency = (await page.Locator($"#{id}-currency").BoundingBoxAsync())!;
            Assert.True(currency.X >= amount.X + amount.Width && Math.Abs(currency.Y - amount.Y) < 1,
                $"{theme}, {id}: the amount is at ({amount.X}, {amount.Y}), its currency at ({currency.X}, {currency.Y}).");
        }
    }

    [Theory, InEachTheme(1440), InEachTheme(414)]
    public async Task Choices_AreLevelWithTheFieldBesideThem_AndHaveNoRoomAboveThemWhenAlone(string theme, int width)
    {
        var album = await CreateAlbumAsync();
        var page = await NewPageInThemeAsync(theme, new() { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitAsync(page);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await ChoicesLayout.AssertInPlaceAsync(page);
    }

    [Theory, InEachTheme]
    public async Task Amount_ATextThatIsNoAmount_ShowsAgainTheAmountThatWillBeSaved(string theme)
    {
        // The field shows what will be saved: a text that is no amount is not kept on screen while the previous amount is sent.
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        var price = page.Locator("#edition-price");
        await price.FillAsync("douze");
        await price.PressAsync("Tab");
        await Assertions.Expect(price).ToHaveValueAsync("");

        await price.FillAsync("12,5");
        await price.PressAsync("Tab");
        await Assertions.Expect(price).ToHaveValueAsync("12,50");
        await price.FillAsync("douze");
        await price.PressAsync("Tab");

        await Assertions.Expect(price).ToHaveValueAsync("12,50");
    }

    [Theory, InEachTheme]
    public async Task Amount_TakesNoMoreDecimalsThanItsCurrencyAdmits_WhichChangesWithIt(string theme)
    {
        // fonctionnel/valorisation/gestion-des-devises.md, précision d'un montant: the field itself keeps the decimals beyond those of
        // the currency from being typed (wwwroot/amount-field.js), two for the euro, none for the yen, three for the Kuwaiti dinar.
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        var price = page.Locator("#edition-price");

        await price.PressSequentiallyAsync("12,345");
        await Assertions.Expect(price).ToHaveValueAsync("12,34");

        await page.Locator("#edition-price-currency").SelectOptionAsync("other");
        await page.Locator("#edition-price-code").FillAsync("JPY");
        await page.Locator("#edition-price-code").PressAsync("Tab");
        await Assertions.Expect(price).ToHaveAttributeAsync("data-decimals", "0");
        await price.FillAsync("");
        // The separator let in, the digit after it kept out, rather than joining the units (15005).
        await price.PressSequentiallyAsync("1500,5");
        await Assertions.Expect(price).ToHaveValueAsync("1500,");
        await price.PressAsync("Tab");
        await Assertions.Expect(price).ToHaveValueAsync("1500");

        await page.Locator("#edition-price-code").FillAsync("KWD");
        await page.Locator("#edition-price-code").PressAsync("Tab");
        await Assertions.Expect(price).ToHaveAttributeAsync("data-decimals", "3");
        await price.FillAsync("");
        await price.PressSequentiallyAsync("1,2345");
        await Assertions.Expect(price).ToHaveValueAsync("1,234");
    }

    [Theory, InEachTheme]
    public async Task Visuals_Added_Refused_Retyped_Reordered_AndDeleted_SavedWithTheForm(string theme)
    {
        // visuel/saisie-edition/contenu.md, Les visuels: a block of the form, saved with it.
        var publisher = await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var edition = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 1963, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Gift, false, null, null, null, false, null, null, null, null),
            album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminEditEdition(album.Id, edition.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        var visuals = page.Locator("form .edition-visuals");
        // The mark each thumbnail shows, its full name or its short mark as the theme says.
        var marks = visuals.Locator(".edition-visual-mark > :visible");

        // Three plates, sent one at a time to the waiting area; a file that is no image, refused with its reason.
        await page.GetByLabel("Ajoutés comme").SelectOptionAsync(new SelectOptionValue { Label = "Planche" });
        await visuals.GetByLabel("Choisir des images à ajouter").SetInputFilesAsync(
        [
            Png("planche-01.png", SKColors.SteelBlue), Png("planche-02.png", SKColors.IndianRed), Png("planche-03.png", SKColors.Goldenrod),
            new FilePayload { Name = "notes.txt", MimeType = "text/plain", Buffer = "pas une image"u8.ToArray() },
        ]);
        await Assertions.Expect(visuals.Locator(".edition-visuals-count")).ToHaveTextAsync("3 visuels");
        await Assertions.Expect(visuals.Locator(".edition-visuals-upload[data-refused] .edition-visuals-upload-reason"))
            .ToContainTextAsync("n'est pas une image lisible");
        await AssertRemoveIconKeepsItsSizeAsync(page, visuals.Locator(".edition-visuals-upload-remove"));
        await Assertions.Expect(marks).ToHaveTextAsync(["Planche 1", "Planche 2", "Planche 3"]);
        await AssertEachTypeShowsWhatHoldsAsync(visuals);
        // Nothing saved yet: the form says so.
        Assert.Empty((await GetVisualsAsync(album.Id, edition.Id)).Visuals);
        await Assertions.Expect(page.Locator(".save-bar-state-long")).ToHaveTextAsync("Modifications non enregistrées");

        // The first plate becomes the cover, which comes first; the last plate dragged onto the first takes its place.
        await visuals.GetByRole(AriaRole.Button, new() { Name = "Actions sur Planche 1" }).ClickAsync();
        await page.Locator(".actions-menu-panel:popover-open").GetByRole(AriaRole.Button, new() { Name = "Couverture", Exact = true }).ClickAsync();
        await Assertions.Expect(marks).ToHaveTextAsync(["Couverture", "Planche 1", "Planche 2"]);
        var third = await visuals.Locator(".edition-visual img").Nth(2).GetAttributeAsync("src");
        await visuals.Locator(".edition-visual").Nth(2).DragToAsync(visuals.Locator(".edition-visual").Nth(1));
        await Assertions.Expect(visuals.Locator(".edition-visual img").Nth(1)).ToHaveAttributeAsync("src", third!);

        // The plate now second deleted once confirmed, then the whole form saved.
        await visuals.GetByRole(AriaRole.Button, new() { Name = "Actions sur Planche 2" }).ClickAsync();
        await page.Locator(".actions-menu-panel:popover-open").GetByRole(AriaRole.Button, new() { Name = "Supprimer le visuel…" }).ClickAsync();
        await page.Locator("dialog[open]").GetByRole(AriaRole.Button, new() { Name = "Supprimer", Exact = true }).ClickAsync();
        await Assertions.Expect(visuals.Locator(".edition-visuals-count")).ToHaveTextAsync("2 visuels");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        Assert.Equal([VisualType.Cover, VisualType.Plate], (await GetVisualsAsync(album.Id, edition.Id)).Visuals.Select(v => v.Type));
    }

    [Theory, InEachTheme]
    public async Task Visuals_OnASmartphone_ArePlacedAnywhereByALongPress_WhileAFingerThatMovesScrolls(string theme)
    {
        // visuel/saisie-edition/contenu.md, Les visuels (#821): the finger, which browsers disagree on, raises the events of the mouse.
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await NewPageAsync(theme, new BrowserNewContextOptions
        {
            ViewportSize = new() { Width = 414, Height = 896 }, HasTouch = true, IsMobile = true, Locale = "fr-FR", ReducedMotion = ReducedMotion.Reduce,
        });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitAsync(page);
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await page.GetByLabel("Choisir des images à ajouter").SetInputFilesAsync(Png("couverture.png", SKColors.SteelBlue));
        await Assertions.Expect(page.Locator(".edition-visuals-count")).ToHaveTextAsync("1 visuel");
        await page.GetByLabel("Ajoutés comme").SelectOptionAsync(new SelectOptionValue { Label = "Planche" });
        await page.GetByLabel("Choisir des images à ajouter").SetInputFilesAsync(
            [Png("1.png", SKColors.IndianRed), Png("2.png", SKColors.Goldenrod), Png("3.png", SKColors.SeaGreen)]);
        await Assertions.Expect(page.Locator(".edition-visuals-count")).ToHaveTextAsync("4 visuels");
        // What is done with a finger alone is said: images are chosen, not dropped.
        await Assertions.Expect(page.GetByText("Appuyez longuement sur un visuel")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Choisissez des images", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Déposez des images ici")).ToBeHiddenAsync();

        var items = page.Locator(".edition-visuals-grid > .edition-visual");
        var lifted = page.Locator(".edition-visual[data-lifted]");
        var sources = await items.Locator("img").EvaluateAllAsync<string[]>("images => images.map(i => i.getAttribute('src'))");
        await items.Last.EvaluateAsync("e => e.scrollIntoView({ block: 'center', behavior: 'instant' })");
        var session = await page.Context.NewCDPSessionAsync(page);
        async Task<(double X, double Y)> CenterAsync(int index)
        {
            var box = (await items.Nth(index).BoundingBoxAsync())!;
            return (box.X + box.Width / 3, box.Y + box.Height / 2);
        }
        Task TouchAsync(string type, (double X, double Y)? at) => session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = at is { } point ? new[] { new Dictionary<string, object> { ["x"] = point.X, ["y"] = point.Y } } : [],
        });

        // The finger that moves at once lifts nothing.
        var first = await CenterAsync(1);
        await TouchAsync("touchStart", first);
        await TouchAsync("touchMove", (first.X, first.Y - 40));
        await TouchAsync("touchEnd", null);
        await Assertions.Expect(items.Nth(1)).ToHaveAttributeAsync("draggable", "true");
        await Assertions.Expect(lifted).ToHaveCountAsync(0);

        // Lifted onto the cover, of another type, which it does not take the place of; then onto the last plate, which it does.
        await items.Last.EvaluateAsync("e => e.scrollIntoView({ block: 'center', behavior: 'instant' })");
        await TouchAsync("touchStart", await CenterAsync(1));
        await Assertions.Expect(lifted).ToBeVisibleAsync();
        await Assertions.Expect(items.Nth(1)).ToHaveCSSAsync("opacity", "0.5");
        await TouchAsync("touchMove", await CenterAsync(2));
        await Assertions.Expect(items.Nth(2)).ToHaveAttributeAsync("data-target", "");
        await TouchAsync("touchMove", await CenterAsync(0));
        await Assertions.Expect(page.Locator(".edition-visual[data-target]")).ToHaveCountAsync(0);
        await TouchAsync("touchMove", await CenterAsync(3));
        await Assertions.Expect(items.Nth(3)).ToHaveAttributeAsync("data-target", "");
        await TouchAsync("touchEnd", null);

        await Assertions.Expect(lifted).ToHaveCountAsync(0);
        await Assertions.Expect(items.Nth(3).Locator("img")).ToHaveAttributeAsync("src", sources[1]);
        Assert.Equal([sources[0], sources[2], sources[3], sources[1]],
            await items.Locator("img").EvaluateAllAsync<string[]>("images => images.map(i => i.getAttribute('src'))"));
        await Assertions.Expect(page.Locator(".edition-visual[data-target], .edition-visual[data-dragged]")).ToHaveCountAsync(0);
    }

    [Theory, InEachTheme]
    public async Task Visuals_OfANewEdition_AreCreatedWithIt(string theme)
    {
        await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var page = await OpenAsync(theme, AppPaths.AdminNewAlbumEdition(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Éditeur(obligatoire)", Exact = true }).PressSequentiallyAsync($"Éditeur{_marker}");
        await page.GetByRole(AriaRole.Option, new() { Name = $"Éditeur{_marker}", Exact = true }).ClickAsync();
        await page.GetByLabel("Mode d'acquisition").SelectOptionAsync(new SelectOptionValue { Label = "Offerte" });
        await page.GetByLabel("Choisir des images à ajouter").SetInputFilesAsync(Png("couverture.png", SKColors.SteelBlue));
        await Assertions.Expect(page.Locator(".edition-visuals-count")).ToHaveTextAsync("1 visuel");
        // Its original, as uploaded, relayed to the administrator before the edition is saved.
        var original = await page.Locator(".edition-visual a.menu-item", new() { HasText = "Ouvrir l'original" }).GetAttributeAsync("href");
        var response = await page.APIRequest.GetAsync(new Uri(new Uri(page.Url), original).ToString());
        Assert.Equal((200, "image/png"), (response.Status, response.Headers["content-type"]));
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer l'édition" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(album.Id)));
        var created = Assert.Single((await GetEditionsPageAsync(album.Id)).Editions).Edition;
        Assert.Equal([VisualType.Cover], (await GetVisualsAsync(album.Id, created.Id)).Visuals.Select(v => v.Type));
    }

    [Theory, InEachTheme]
    public async Task Visuals_DroppedAnywhereOnTheirZone_AreAdded(string theme)
    {
        // visuel/saisie-edition/contenu.md, Les visuels: the dashed zone takes the files dropped on it, wherever they are dropped.
        var publisher = await CreatePublisherAsync();
        var album = await CreateAlbumAsync();
        var edition = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 1963, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Gift, false, null, null, null, false, null, null, null, null),
            album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminEditEdition(album.Id, edition.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        var drop = page.Locator(".edition-visuals-drop");
        await drop.ScrollIntoViewIfNeededAsync();
        var zone = await drop.BoundingBoxAsync();
        var file = Path.Combine(Path.GetTempPath(), $"couverture-{_marker}.png");
        await File.WriteAllBytesAsync(file, Png("couverture.png", SKColors.SteelBlue).Buffer);
        try
        {
            // A drop of the operating system, as the browser receives it: near a corner of the zone, away from its text.
            await DropFileAsync(page, file, zone!.X + 12, zone.Y + zone.Height - 12);

            await Assertions.Expect(page.Locator(".edition-visuals-count")).ToHaveTextAsync("1 visuel");
            await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminEditEdition(album.Id, edition.Id)));
        }
        finally
        {
            File.Delete(file);
        }
    }

    // Playwright drops no file of the system; the protocol of Chromium does, as a user would (Input.dispatchDragEvent).
    // Type by type, in the theme of the test, a thumbnail shows the full name of its type where it holds on one line in the
    // narrowest thumbnail of the grid, 7rem, a plate's with a number of three digits, and its short mark otherwise, which holds
    // (visuel/saisie-edition/contenu.md, #469): measured on a copy of a mark, which keeps its styles, so that a thumbnail wider
    // than the narrowest one does not hide a name too long, nor a theme that shows a name which does not hold.
    private static async Task AssertEachTypeShowsWhatHoldsAsync(ILocator visuals)
    {
        string[][] types =
        [
            ["Cover", "Couverture", "Couv."], ["Dedication", "Dédicace", "Déd."], ["Endpaper", "Page de garde", "Garde"],
            ["Plate", "Planche 999", "999"], ["BackCover", "4e de couverture", "4e de couv."],
        ];
        var wrong = await visuals.Locator(".edition-visual").First.EvaluateAsync<string[]>("""
            (thumbnail, types) => {
                const narrowest = 7 * parseFloat(getComputedStyle(document.documentElement).fontSize);
                const copy = thumbnail.querySelector('.edition-visual-mark').cloneNode(true);
                const [full, short] = [copy.querySelector('.edition-visual-mark-full'), copy.querySelector('.edition-visual-mark-short')];
                thumbnail.append(copy);
                const holds = () => copy.offsetWidth + 2 * copy.offsetLeft <= narrowest;
                try {
                    return types.flatMap(([type, fullName, shortMark]) => {
                        copy.dataset.type = type;
                        full.textContent = fullName;
                        short.textContent = shortMark;
                        const showsFull = getComputedStyle(full).display !== 'none';
                        const showsShort = getComputedStyle(short).display !== 'none';
                        short.style.display = 'none';
                        full.style.display = 'inline';
                        const fullHolds = holds();
                        full.style.display = 'none';
                        short.style.display = 'inline';
                        const shortHolds = holds();
                        full.style.display = short.style.display = '';
                        const shown = showsFull === fullHolds && showsShort === !fullHolds && (fullHolds || shortHolds);
                        return shown ? [] : [`${type}: ${showsFull ? fullName : shortMark}, full name ${fullHolds ? 'holds' : 'does not hold'}`];
                    });
                } finally {
                    copy.remove();
                }
            }
            """, types);
        Assert.Empty(wrong);
    }

    private static async Task DropFileAsync(IPage page, string file, float x, float y)
    {
        var session = await page.Context.NewCDPSessionAsync(page);
        try
        {
            var data = new Dictionary<string, object> { ["items"] = Array.Empty<object>(), ["files"] = new[] { file }, ["dragOperationsMask"] = 1 };
            foreach (var type in new[] { "dragEnter", "dragOver", "drop" })
                await session.SendAsync("Input.dispatchDragEvent", new Dictionary<string, object> { ["type"] = type, ["x"] = x, ["y"] = y, ["data"] = data });
        }
        finally
        {
            await session.DetachAsync();
        }
    }

    // The cross of a refused file keeps its size whatever the target of its button, larger on a smartphone.
    private static async Task AssertRemoveIconKeepsItsSizeAsync(IPage page, ILocator remove)
    {
        var desktop = page.ViewportSize!;
        var wide = (await remove.Locator(".icon").BoundingBoxAsync())!.Width;
        await page.SetViewportSizeAsync(390, 900);
        var button = (await remove.BoundingBoxAsync())!;
        var narrow = (await remove.Locator(".icon").BoundingBoxAsync())!.Width;
        await page.SetViewportSizeAsync(desktop.Width, desktop.Height);

        Assert.True(button.Width >= 40, $"The button is a target of {button.Width} px.");
        Assert.Equal(wide, narrow, 1);
        Assert.InRange(narrow, 12, 20);
    }

    // A small image of one color, a scan as far as api is concerned.
    private static FilePayload Png(string name, SKColor color)
    {
        using var bitmap = new SKBitmap(60, 80);
        bitmap.Erase(color);
        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return new FilePayload { Name = name, MimeType = "image/png", Buffer = data.ToArray() };
    }

    private async Task<EditionVisualsForm> GetVisualsAsync(Guid albumId, Guid editionId)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<EditionVisualsForm>($"/admin/albums/{albumId}/editions/{editionId}/visuals"))!;
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private Task<PublisherForm> CreatePublisherAsync() =>
        PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Éditeur{_marker}", null, []));

    private Task<AlbumForm> CreateAlbumAsync() =>
        PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Les Bijoux de la Castafiore {_marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [],
            [], []));

    private async Task<AlbumEditionsPage> GetEditionsPageAsync(Guid albumId)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<AlbumEditionsPage>($"/admin/albums/{albumId}/editions-and-purchase-intents"))!;
    }

    private async Task<EditionForm> GetEditionAsync(Guid albumId, Guid id)
    {
        using var api = Application.CreateApiClient();
        return (await api.GetFromJsonAsync<EditionForm>($"/admin/albums/{albumId}/editions/{id}"))!;
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
