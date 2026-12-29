extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests.Controls;

/// <summary>
/// The size of the buttons on a smartphone (visuel/charte-graphique/convivialite-et-efficacite.md, #825): none is smaller than
/// 40 px, which a finger touches without missing it, but the cross of a condition of the plan of the advanced search, which keeps
/// its 24 px in a compact line and only reaches 40 px by its touch area. On a wider screen, a pointer aims: each button keeps
/// its own size (ControlsTests, the cross of the choice of a record). Every screen captured is checked where it is captured
/// (<see cref="SmallButtons"/>); here are the states no capture shows.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class ButtonSizeTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly ViewportSize Smartphone = new() { Width = 414, Height = 896 };

    // The header of the consultation: the chevron of its menu, the arrow of the saved searches, the cross of its search.
    [Theory, InEachTheme]
    public async Task ConsultationHeader_OnASmartphone_HasNoButtonUnder40px(string theme)
    {
        await PostSavedSearchAsync($"Genres {Guid.NewGuid():N}"[..15]);
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, AppPaths.AudienceInformation);
        var header = page.Locator(".app-header");
        await header.GetByRole(AriaRole.Searchbox).FillAsync("Tintin");

        await Assertions.Expect(header.Locator(".scroll-row-chevron[data-direction='end']")).ToBeVisibleAsync();
        await Assertions.Expect(header.GetByRole(AriaRole.Button, new() { Name = "Recherches enregistrées", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(header.Locator(".search-clear")).ToBeVisibleAsync();
        await SmallButtons.AssertNoneAsync(page);
    }

    // The controls shared by the screens: the cross of the choice of a record, that of a removable tag, the menu of the actions.
    [Theory, InEachTheme]
    public async Task Controls_OnASmartphone_HaveNoButtonUnder40px(string theme)
    {
        var token = $"Lagaffe{Guid.NewGuid():N}"[..13];
        await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest(token));
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, ControlsPage.Path);
        await ControlsPage.WaitUntilInteractiveAsync(page);
        var input = page.GetByRole(AriaRole.Combobox, new() { Name = "Genre" });
        await input.PressSequentiallyAsync(token);
        await Assertions.Expect(page.GetByRole(AriaRole.Listbox, new() { Name = "Suggestions" }).GetByRole(AriaRole.Option).First).ToBeVisibleAsync();
        await input.PressAsync("ArrowDown");
        await input.PressAsync("Enter");

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « {token} »" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".tag-remove")).ToBeVisibleAsync();
        await SmallButtons.AssertNoneAsync(page);
    }

    // The actions written as links of an entry form (#856), in the states no capture shows: the restoring of a tag removed, the
    // reset of a sort key entered by hand, then what was entered, offered again after the reload of the record.
    [Theory, InEachTheme]
    public async Task EntryForm_OnASmartphone_HasNoActionWrittenAsALinkUnder40px(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Genre{marker}"));
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [genre.Id], [], []));
        var page = await NewPageAsync(theme, Smartphone);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
        await PageReadiness.WaitAsync(page);
        await ControlsPage.WaitUntilInteractiveAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « Genre{marker} »" }).ClickAsync();
        await page.GetByLabel("Clé de tri").FillAsync($"Clef {marker}");
        await Assertions.Expect(page.Locator(".tag-restore")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".sort-key-reset")).ToBeVisibleAsync();
        await SmallButtons.AssertNoneAsync(page);

        using (var api = Application.CreateApiClient())
        using (var response = await api.PutAsJsonAsync($"/admin/albums/{album.Id}",
            new UpdateAlbumRequest(album.Content with { Summary = "Modifié ailleurs" }, album.Version)))
            response.EnsureSuccessStatusCode();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Recharger la fiche" }).ClickAsync();
        await Assertions.Expect(page.Locator(".redo-line-action")).Not.ToHaveCountAsync(0);
        await SmallButtons.AssertNoneAsync(page);
    }

    // The reset of a sort key shows in its field (decision of the user, #856): entering a key by hand moves neither the label,
    // nor the field, nor the mode, « Manuelle » taking the place of « Auto » and « Modifié » coming after it; the text entered
    // stops before the button.
    [Theory, InEachTheme]
    public async Task ResetOfASortKey_ShowsInItsField_AndMovesNothing(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));
        foreach (var viewport in new[] { Smartphone, new ViewportSize { Width = 1440, Height = 1000 } })
        {
            var page = await NewPageAsync(theme, viewport);
            await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
            await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
            // The start, the top and the height of the label, of the mode and of the field.
            const string Places = """
                () => ['label[for=album-sort-key]', '.sort-key-mode', '.sort-key-input'].flatMap(selector => {
                    const box = document.querySelector(selector).getBoundingClientRect();
                    return [box.left, box.top + scrollY, box.height];
                })
                """;
            var before = await page.EvaluateAsync<double[]>(Places);

            await page.GetByLabel("Clé de tri").FillAsync($"Clef {marker}");
            var reset = page.GetByRole(AriaRole.Button, new() { Name = "Réinitialiser" });
            await Assertions.Expect(reset).ToBeVisibleAsync();

            var after = await page.EvaluateAsync<double[]>(Places);
            Assert.All(before.Zip(after), places => Assert.Equal(places.First, places.Second, 0.5));
            await Assertions.Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Clé de tri(obligatoire) Modifié" })).ToBeVisibleAsync();
            Assert.True(await page.Locator("label[for=album-sort-key] .modified-mark").EvaluateAsync<bool>(
                "mark => mark.getBoundingClientRect().left >= document.querySelector('.sort-key-mode').getBoundingClientRect().right"));
            var inside = await reset.EvaluateAsync<bool>("""
                reset => {
                    const input = document.querySelector('.sort-key-input'), field = input.getBoundingClientRect(), box = reset.getBoundingClientRect();
                    const end = field.right - parseFloat(getComputedStyle(input).borderRightWidth) - parseFloat(getComputedStyle(input).paddingRight);
                    return box.top >= field.top - 0.5 && box.bottom <= field.bottom + 0.5 && box.right <= field.right + 0.5 && end <= box.left + 0.5;
                }
                """);
            Assert.True(inside, $"The reset is not within the end of its field at {viewport.Width} px.");
            if (viewport == Smartphone)
                await SmallButtons.AssertNoneAsync(page);
        }
    }

    // A tag removed stays in its place, an arrow taking that of its cross (decision of the user, #856): neither the tags after it nor
    // the action that adds one move, when it is removed as when it is restored.
    [Theory, InEachTheme]
    public async Task TagRemoved_ThenRestored_MovesNothing(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var genres = new List<Guid>();
        foreach (var name in new[] { "Aventure", "Humour", "Policier" })
            genres.Add((await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"{name}{marker}"))).Id);
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, genres, [], []));
        foreach (var viewport in new[] { Smartphone, new ViewportSize { Width = 1440, Height = 1000 } })
        {
            var page = await NewPageAsync(theme, viewport);
            await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
            await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
            // Of each tag, of its button, then of the action that adds one: the text, the start, the top and the width.
            const string Places = """
                () => [...document.querySelector('.record-tags:has(.tag-text)').querySelectorAll('.tag, .tag button, :scope > button')].map(element => {
                    const box = element.getBoundingClientRect();
                    return [box.left, box.top + scrollY, box.width, box.height].map(Math.round).join(' ');
                })
                """;
            var before = await page.EvaluateAsync<string[]>(Places);
            Assert.Equal(7, before.Length);

            await page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « Aventure{marker} »" }).ClickAsync();
            var restore = page.GetByRole(AriaRole.Button, new() { Name = $"Rétablir « Aventure{marker} »" });
            await Assertions.Expect(restore).ToBeVisibleAsync();
            Assert.Equal(before, await page.EvaluateAsync<string[]>(Places));

            await restore.ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « Aventure{marker} »" })).ToBeVisibleAsync();
            Assert.Equal(before, await page.EvaluateAsync<string[]>(Places));
        }
    }

    // The arrow that restores a collection removed takes the place of the bin that removed it, at its size (decision of the user, #856).
    [Theory, InEachTheme]
    public async Task CollectionRemoved_ItsRestoringTakesThePlaceOfItsRemoval(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var publisher = await PostAsync<PublisherForm>("/admin/publishers",
            new PublisherContent($"Dargaud {marker}", null, [new PublisherCollectionContent(null, $"Pilote {marker}")]));
        foreach (var viewport in new[] { Smartphone, new ViewportSize { Width = 1440, Height = 1000 } })
        {
            var page = await NewPageAsync(theme, viewport);
            await ApplicationHost.SignInAsync(page, AppPaths.AdminEditPublisher(publisher.Id));
            await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
            const string Place = "e => { const b = e.getBoundingClientRect(); return [b.left, b.top + scrollY, b.width, b.height].map(Math.round).join(' '); }";
            var remove = page.GetByRole(AriaRole.Button, new() { Name = $"Retirer « Pilote {marker} »" });
            var before = await remove.EvaluateAsync<string>(Place);

            await remove.ClickAsync();
            var restore = page.GetByRole(AriaRole.Button, new() { Name = $"Rétablir « Pilote {marker} »" });
            await Assertions.Expect(restore).ToBeVisibleAsync();

            Assert.Equal(before, await restore.EvaluateAsync<string>(Place));
            if (viewport == Smartphone)
                await SmallButtons.AssertNoneAsync(page);
        }
    }

    // The step of the path that the menu of the data goes back by.
    [Theory, InEachTheme]
    public async Task MenuOfTheData_OnASmartphone_HasNoButtonUnder40px(string theme)
    {
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        await page.Locator("form.criteria[data-interactive]").WaitForAsync();
        await page.Locator(".criteria-sentence").First.ClickAsync();
        await page.Locator("#criteria-panel-data").ClickAsync();
        await page.Locator("#criteria-data-menu").GetByRole(AriaRole.Button, new() { Name = "Série", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator(".criteria-menu-back")).ToBeVisibleAsync();
        await SmallButtons.AssertNoneAsync(page);
    }

    // The cross of a condition keeps its 24 px, and its line its height; its touch area covers the end of the line over its whole
    // height, 40 px wide, and never the next line.
    [Theory, InEachTheme]
    public async Task CrossOfACondition_OnASmartphone_Keeps24px_ItsTouchArea40pxWide_WithinItsLine(string theme)
    {
        var page = await NewPageAsync(theme, Smartphone);
        await PageReadiness.GotoAsync(page, AppPaths.AdvancedSearch);
        // The criteria rendered by their circuit, which draws them anew once it starts: the prerendered cross would be gone.
        await page.Locator("form.criteria[data-interactive]").WaitForAsync();
        var cross = page.Locator(".criteria-plan .criteria-line .criteria-remove").First;
        await Assertions.Expect(cross).ToBeVisibleAsync();

        var hits = await cross.EvaluateAsync<double[]>("""
            cross => {
                const line = cross.closest('.criteria-line').getBoundingClientRect();
                const box = cross.getBoundingClientRect();
                // A pixel and a half from each edge: the browser hits whole pixels, and a line starts at a fraction of one.
                const hit = (x, y) => document.elementFromPoint(x, y) === cross ? 1 : 0;
                return [box.width, box.height,
                    hit(line.right - 38.5, line.top + 1.5), hit(line.right - 1.5, line.bottom - 1.5),
                    hit(line.right - 41.5, (line.top + line.bottom) / 2),
                    hit(line.right - 20, line.top - 1.5), hit(line.right - 20, line.bottom + 1.5)];
            }
            """);

        Assert.Equal([24, 24, 1, 1, 0, 0, 0], hits);
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }

    // A saved search, which the arrow of the entry « Recherche avancée » needs to be shown.
    private async Task PostSavedSearchAsync(string name)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync("/admin/saved-searches", new SavedSearchContent(
            name, null, EntityKind.Genre, new SearchGroup(SearchOperator.And, [new SearchCriterion("label", SearchComparison.Contains, ["x"])]), []));
        response.EnsureSuccessStatusCode();
    }
}
