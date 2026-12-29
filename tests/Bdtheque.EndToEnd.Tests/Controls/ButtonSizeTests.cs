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

    // The reset of a sort key reaches 40 px without making its line taller: the label and its pills stay as close to their field as
    // those of the title above, and the touch area leaves both fields theirs. Where the font of a theme is too wide for one line,
    // the reset is under the label: it is its line then that stays as close to the field.
    [Theory, InEachTheme]
    public async Task ResetOfASortKey_OnASmartphone_LeavesItsLineAsCloseToItsFieldAsThatOfTheTitle(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {marker}", null, null, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));
        var page = await NewPageAsync(theme, Smartphone);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditAlbum(album.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await page.GetByLabel("Titre").FillAsync($"Autre {marker}");
        await Assertions.Expect(page.Locator("label[for=album-title] .modified-mark")).ToBeVisibleAsync();
        await page.GetByLabel("Clé de tri").FillAsync($"Clef {marker}");
        await Assertions.Expect(page.Locator(".sort-key-reset")).ToBeVisibleAsync();

        await SmallButtons.AssertNoneAsync(page);
        var measures = await page.Locator(".sort-key-reset").EvaluateAsync<double[]>("""
            reset => {
                const title = document.getElementById('album-title');
                const key = document.querySelector('.sort-key-input');
                const bottom = element => { const text = document.createRange(); text.selectNodeContents(element); return text.getBoundingClientRect().bottom; };
                const mark = input => document.querySelector(`label[for=${input.id}] .modified-mark`);
                const box = reset.getBoundingClientRect();
                const below = bottom(reset) > mark(key).getBoundingClientRect().bottom + 4;
                // The bottom of a text on the line of its label and that of the mark beside it differ by the size of their fonts.
                const gapOf = (input, last) => input.getBoundingClientRect().top - bottom(last);
                const x = (box.left + box.right) / 2;
                // Two pixels inside each field: the browser hits whole pixels, and a field starts at a fraction of one.
                const owns = (input, y) => document.elementFromPoint(x, y) === input ? 1 : 0;
                const label = input => document.querySelector(`label[for=${input.id}]`).firstChild;
                return [gapOf(key, below ? reset : label(key)) - gapOf(title, label(title)), owns(title, title.getBoundingClientRect().bottom - 2), owns(key, key.getBoundingClientRect().top + 2)];
            }
            """);

        Assert.InRange(measures[0], -0.5, 0.5);
        Assert.Equal([1, 1], measures[1..]);
    }

    // « Rétablir » of a collection removed is wider than the column of the actions: a smallest width of its own would let it shrink
    // under its text, which would then overflow the row.
    [Theory, InEachTheme]
    public async Task CollectionRemoved_OnASmartphone_ItsRestoringStaysWithinItsRow(string theme)
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var publisher = await PostAsync<PublisherForm>("/admin/publishers",
            new PublisherContent($"Dargaud {marker}", null, [new PublisherCollectionContent(null, $"Pilote {marker}")]));
        var page = await NewPageAsync(theme, Smartphone);
        await ApplicationHost.SignInAsync(page, AppPaths.AdminEditPublisher(publisher.Id));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        await page.Locator(".publisher-collection-remove").ClickAsync();
        await Assertions.Expect(page.Locator(".publisher-collection-restore")).ToBeVisibleAsync();

        await SmallButtons.AssertNoneAsync(page);
        var overflow = await page.EvaluateAsync<double>("""
            () => {
                const text = document.createRange();
                text.selectNodeContents(document.querySelector('.publisher-collection-restore'));
                return text.getBoundingClientRect().right - document.querySelector('.publisher-collection').getBoundingClientRect().right;
            }
            """);
        Assert.True(overflow <= 0, $"« Rétablir » overflows its row by {overflow} px.");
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
