extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The page of the editions and purchase intents of an album (visuel/editions-album/contenu.md), on the application shared by
/// the tests: each test creates its own album, named with a marker of its own. The paths of the user: from the list of the
/// albums to the page and back, an intent set on the whole album, an intent on an edition modified, an edition deleted, an intent
/// removed.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class AdminAlbumEditionsTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    // Under its album, which the fil d'Ariane names without leading anywhere, then back to the list of the albums
    // (visuel/editions-album/contenu.md, #616).
    public async Task ListOfTheAlbums_LeadsToThePage_WhoseFilDArianeNamesTheAlbumAndLeadsToTheListOfTheAlbums(string theme)
    {
        await CreateAlbumAsync($"Le Château des étoiles {_marker}");
        var page = await OpenAsync(theme, $"{AppPaths.AdminAlbums}?q={_marker}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Éditions et intentions d'acquisition de « Le Château des étoiles {_marker}" }).ClickAsync();

        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Éditions et intentions d'acquisition");
        var breadcrumb = page.GetByRole(AriaRole.Navigation, new() { Name = "Fil d'Ariane" });
        await Assertions.Expect(breadcrumb).ToContainTextAsync($"Le Château des étoiles {_marker}");
        await Assertions.Expect(breadcrumb.GetByRole(AriaRole.Link, new() { Name = $"Le Château des étoiles {_marker}" })).ToHaveCountAsync(0);
        await breadcrumb.GetByRole(AriaRole.Link, new() { Name = "Albums" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.OfPath(AppPaths.AdminAlbums));
    }

    [Theory, InEachTheme]
    // An edition is entered from its album: a row of the list of the editions leads to its page (visuel/listes/principes-communs.md).
    public async Task ListOfTheEditions_LeadsToThePageOfTheAlbumOfAnEdition(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Delcourt {_marker}", null, []));
        var album = await CreateAlbumAsync($"Aldébaran {_marker}");
        await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 1994, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Purchase, false, null, null, null, false, null, null, null, null),
            album.Version));
        var page = await OpenAsync(theme, $"{AppPaths.AdminEditions}?albumId={album.Id}");

        await page.GetByRole(AriaRole.Link, new() { Name = $"Éditions et intentions d'acquisition de « Aldébaran {_marker}" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".album-brief-label")).ToHaveTextAsync($"Aldébaran {_marker}");
    }

    [Theory, InEachTheme]
    // Nothing is entered for an intent on the whole album: choosing it sets it at once (visuel/editions-album/contenu.md).
    public async Task IntentOnTheAlbum_Chosen_IsSetAtOnce_AndNoOtherIntentIsOffered(string theme)
    {
        var album = await CreateAlbumAsync($"Blacksad {_marker}");
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = "Nouvelle intention d'acquisition" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Sur l'album…" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".intent-row")).ToContainTextAsync("toute édition");
        await Assertions.Expect(page.Locator(".album-brief .tag")).ToHaveTextAsync("Intention");
        // An album itself targeted: neither a new edition nor another intent; its first edition comes with the purchase.
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle édition" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Nouvelle intention d'acquisition" })).ToHaveCountAsync(0);
    }

    [Theory, InEachTheme]
    public async Task Deletion_OfTheOnlyOwnedEdition_AnnouncesTheAlbumLeavingTheCollection_AndLeavesNoEdition(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Casterman {_marker}", null, []));
        var album = await CreateAlbumAsync($"Les Bijoux de la Castafiore {_marker}");
        await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 1963, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Purchase, false, null, null, null, false, null, null, null, null),
            album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « Casterman {_marker} [1963]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer l'édition…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Supprimer cette édition ?" });
        await Assertions.Expect(dialog).ToContainTextAsync("Sortie de la collection de 1 album");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".album-editions-count").First).ToHaveTextAsync("Aucune édition dans la collection.");
        await Assertions.Expect(page.Locator(".album-brief .tag")).ToHaveTextAsync("Catalogué");
    }

    [Theory, InEachTheme]
    // « Modifier », the main action of an intent on an edition, opens its form, as that of an edition does (#444).
    public async Task IntentOnAnEdition_Modified_OpensItsForm(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Lombard {_marker}", null, []));
        var album = await CreateAlbumAsync($"Thorgal {_marker}");
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{album.Id}/purchase-intents", new CreatePurchaseIntentRequest(
            new PurchaseIntentEditionContent(publisher.Id, null, 1980, null, null, null, null, null, null, null, true), album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Link, new() { Name = $"Modifier l'intention : « Lombard {_marker} [1980]" }).ClickAsync();

        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Modifier l'intention d'acquisition");
    }

    [Theory, InEachTheme]
    public async Task Removal_OfAnIntentOnAnEdition_DoesNotAnnounceTheEditionTargeted_AndOffersBothTargetsAgain(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Dupuis {_marker}", null, []));
        var album = await CreateAlbumAsync($"Buddy Longway {_marker}");
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{album.Id}/purchase-intents", new CreatePurchaseIntentRequest(
            new PurchaseIntentEditionContent(publisher.Id, null, 1974, null, null, null, null, null, null, null, true), album.Version));
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur l'intention : « Dupuis {_marker} [1974]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Retirer l'intention…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Retirer cette intention d'acquisition ?" });
        // The edition targeted is the intent itself, which is not counted in what it takes along
        // (fonctionnel/regles-metier/suppression-des-entites.md); without visuals, nothing else is concerned.
        await Assertions.Expect(dialog).ToContainTextAsync("Aucune autre fiche n'est concernée.");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".album-editions-count").Last).ToHaveTextAsync("Aucune intention d'acquisition.");
        // Without any edition again, the album itself may be targeted: the choice of the two targets is back.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Nouvelle intention d'acquisition" })).ToBeVisibleAsync();
    }

    [Theory, InEachTheme]
    public async Task Removal_OfAnIntent_AfterTheDeletionOfTheOwnedEdition_LeavesTheAlbumWithoutEither(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Lagune {_marker}", null, []));
        var album = await CreateAlbumAsync($"Brouillard sur Ombrelune {_marker}");
        var owned = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 2008, null, null, null, null, null, null, null, false, true, null,
                AcquisitionMode.Gift, false, null, null, null, true, null, null, null, null),
            album.Version));
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{album.Id}/purchase-intents", new CreatePurchaseIntentRequest(
            new PurchaseIntentEditionContent(publisher.Id, null, 2023, null, null, null, null, null, null, null, true), owned.AlbumVersion));
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur « Lagune {_marker} [2008]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer l'édition…" }).ClickAsync();
        await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Supprimer définitivement" }).ClickAsync();
        await Assertions.Expect(page.Locator(".edition-row")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur l'intention : « Lagune {_marker} [2023]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Retirer l'intention…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Retirer cette intention d'acquisition ?" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminAlbumEditions(album.Id)));
        await Assertions.Expect(page.Locator(".album-editions-count")).ToHaveTextAsync(["Aucune édition dans la collection.", "Aucune intention d'acquisition."]);
    }

    // The edition targeted leaves with its intent, which withdraws the intent on the whole album of destination, said in the
    // confirmation; done, the move leads to the page of the album of destination, the intent signalled
    // (fonctionnel/regles-metier/deplacement-d-une-edition.md).
    [Theory, InEachTheme]
    public async Task Move_OfAnIntent_ToAnAlbumTargetedAsAWhole_WithdrawsItsIntent_AndLeadsToThePageOfThatAlbum(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Dupuis {_marker}", null, []));
        var album = await CreateAlbumAsync($"Buddy Longway {_marker}");
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{album.Id}/purchase-intents", new CreatePurchaseIntentRequest(
            new PurchaseIntentEditionContent(publisher.Id, null, 1974, null, null, null, null, null, null, null, true), album.Version));
        var other = await CreateAlbumAsync($"Buddy Longway intégrale {_marker}");
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{other.Id}/purchase-intents", new CreatePurchaseIntentRequest(null, other.Version));
        var page = await OpenAsync(theme, AppPaths.AdminAlbumEditions(album.Id));

        await page.GetByRole(AriaRole.Button, new() { Name = $"Autres actions sur l'intention : « Dupuis {_marker} [1974]" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Déplacer vers un autre album…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Déplacer vers un autre album" });
        await dialog.GetByRole(AriaRole.Searchbox, new() { Name = "Rechercher l'album de destination" }).FillAsync($"intégrale {_marker}");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Rechercher" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Radio)).ToHaveCountAsync(1);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        var confirmation = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Déplacer vers cet album ?" });
        await Assertions.Expect(confirmation).ToContainTextAsync("l'album aura des éditions");
        await confirmation.GetByRole(AriaRole.Button, new() { Name = "Déplacer l'intention" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminAlbumEditions(other.Id)));
        var row = page.Locator(".intent-row").Filter(new() { Has = page.Locator(".saved-mark") });
        await Assertions.Expect(row).ToContainTextAsync($"Dupuis {_marker} [1974]");
        await Assertions.Expect(page.Locator(".intent-row")).ToHaveCountAsync(1);
    }

    [Theory]
    [InEachTheme(320)]
    [InEachTheme(360)]
    [InEachTheme(390)]
    [InEachTheme(414)]
    [InEachTheme(768)]
    [InEachTheme(1024)]
    [InEachTheme(1440)]
    public async Task Rows_AtEveryWidth_LeaveTheLabelItsRoom_WithoutThePageOverflowing(string theme, int width)
    {
        var publisher = await PostAsync<PublisherForm>(
            "/admin/publishers", new PublisherContent($"Les Éditions du Grand Large et des Archipels réunis {_marker}", null, []));
        var album = await CreateAlbumAsync($"Les Voyages extraordinaires du capitaine Archibald au-delà des mers {_marker}");
        var edition = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
            new EditionContent(publisher.Id, null, 2014, "978-2-7234-4567-1", BindingType.Hardcover, null, null, null, 62,
                EditionCategory.FirstEdition, false, true, null, AcquisitionMode.Purchase, false, new DateOnly(2015, 1, 2), null, null, false,
                null, null, null, null),
            album.Version));
        await PostAsync<PurchaseIntentsForm>($"/admin/albums/{album.Id}/purchase-intents", new CreatePurchaseIntentRequest(
            new PurchaseIntentEditionContent(publisher.Id, null, 2020, "978-2-7234-4568-8", BindingType.Hardcover, null, null, null, null,
                EditionCategory.LimitedEdition, true),
            edition.AlbumVersion));
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 900 });
        await ApplicationHost.SignInAsync(page, AppPaths.AdminAlbumEditions(album.Id));
        await PageReadiness.WaitAsync(page);

        var label = await page.Locator(".row-entry").EvaluateAsync<double>("label => label.getBoundingClientRect().width");
        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");

        Assert.True(label >= 120, $"{theme} at {width}px: the label is {label}px wide.");
        Assert.False(overflow, $"{theme} at {width}px: the page overflows sideways.");
        await RowIsbns.AssertClearOfTheActionsAsync(page, $"{theme} at {width}px");
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private Task<AlbumForm> CreateAlbumAsync(string title) =>
        PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            title, null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
