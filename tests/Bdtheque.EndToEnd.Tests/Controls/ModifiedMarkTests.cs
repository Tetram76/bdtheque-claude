extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using frontend::Bdtheque.Frontend.Navigation;
using SkiaSharp;

namespace Bdtheque.EndToEnd.Tests.Controls;

/// <summary>
/// The mark « Modifié » of every datum of every entry form (visuel/charte-graphique/convivialite-et-efficacite.md, marks, #856):
/// it stands beside the label it follows, never alone on a line, from the narrowest smartphone to a wide screen, and its coming
/// moves and resizes nothing; that of a box of an omnibus alone is right under its label where its line has no room beside it
/// (visuel/saisie-album/contenu.md, #929, #932). Each datum of the form is changed as the user changes it, the places compared before and after.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class ModifiedMarkTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly int[] Widths = [320, 414, 768, 1024, 1440];

    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task Album(string theme)
    {
        var (_, series, genre, universe, author) = await CreateCitedAsync();
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {_marker}", null, series.Id, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [genre.Id], [universe.Id],
            [.. Enum.GetValues<ContributionRole>().Select(role => new ContributionContent(author.Id, role))]));
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditAlbum(album.Id), 16);
    }

    [Theory, InEachTheme]
    public async Task Series(string theme)
    {
        var (_, series, _, _, _) = await CreateCitedAsync();
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditSeries(series.Id), 23);
    }

    [Theory, InEachTheme]
    public async Task Edition(string theme)
    {
        var (publisher, series, _, _, _) = await CreateCitedAsync();
        var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
            $"Album {_marker}", null, series.Id, AlbumType.Regular, false, null, null, null, null, null, null, null, null, [], [], []));
        var edition = await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(new EditionContent(
            publisher.Id, publisher.Collections[0].Id, null, null, null, null, null, null, null, null, false, false, null, AcquisitionMode.Gift, false,
            null, null, null, false, null, null, null, null), album.Version));
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditEdition(album.Id, edition.Id), 21);
    }

    [Theory, InEachTheme]
    public async Task Publisher(string theme)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers",
            new PublisherContent($"Dargaud {_marker}", null, [new PublisherCollectionContent(null, $"Pilote {_marker}")]));
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditPublisher(publisher.Id), 3);
    }

    [Theory, InEachTheme]
    public async Task Author(string theme)
    {
        var author = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Auteur{_marker}", "Jean", null, null, null));
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditAuthor(author.Id), 5);
    }

    [Theory, InEachTheme]
    public async Task Universe(string theme)
    {
        var parent = await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Parent {_marker}", null, null));
        var universe = await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Univers {_marker}", null, parent.Id));
        await AssertMarksMoveNothingAsync(theme, AppPaths.AdminEditUniverse(universe.Id), 3);
    }

    [Theory, InEachTheme]
    public Task Settings(string theme) => AssertMarksMoveNothingAsync(theme, AppPaths.AdminSettings, 1);

    private async Task AssertMarksMoveNothingAsync(string theme, string path, int expected)
    {
        var failures = new List<string>();
        foreach (var viewport in new[] { new ViewportSize { Width = 414, Height = 896 }, new ViewportSize { Width = 1440, Height = 1000 } })
        {
            var page = await NewPageAsync(theme, viewport);
            await ApplicationHost.SignInAsync(page, path);
            await PageReadiness.WaitAsync(page);
            await (await page.WaitForFunctionAsync(
                "() => document.querySelector(':is(.entry-form, .side-panel-form)[data-interactive]') !== null")).DisposeAsync();
            failures.AddRange((await ChangeEverythingAsync(page)).Select(what => $"{viewport.Width} px: {what}"));
            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(expected);
            foreach (var width in Widths)
            {
                await page.SetViewportSizeAsync(width, viewport.Height);
                await PageReadiness.WaitAsync(page);
                failures.AddRange((await page.EvaluateAsync<string[]>(Misplaced)).Select(what => $"{width} px: {what}"));
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Distinct()));
    }

    // Each datum of the form changed in turn, the fields a change makes appear included: what the mark of each one moves, as the
    // user sees it.
    private static async Task<List<string>> ChangeEverythingAsync(IPage page)
    {
        var moved = new List<string>();
        var form = page.Locator(".entry-form, .side-panel-form");
        while (await page.EvaluateAsync<string?>(NextDatum) is { } kind)
        {
            var target = form.Locator("[data-target]");
            var name = await page.EvaluateAsync<string>("() => document.querySelector('[data-datum]').dataset.datum");
            await page.EvaluateAsync(RememberPlaces);
            switch (kind)
            {
                case "click":
                    await target.EvaluateAsync("control => control.click()");
                    break;
                case "file":
                    await target.SetInputFilesAsync(Png());
                    break;
                case "select":
                    await target.SelectOptionAsync((await target.EvaluateAsync<string>(
                        "list => [...list.options].find(option => !option.selected && option.value !== '').value"))!);
                    break;
                default:
                    await target.FillAsync(kind switch { "date" => "2001-02-03", "number" => "7", _ => "Changé" });
                    await target.BlurAsync();
                    break;
            }
            // Named in the message of a mark that does not come.
            await Assertions.Expect(form.Locator($"[data-datum=\"{name}\"]").Locator(Marks)).Not.ToHaveCountAsync(0);
            // The answer of the check of an ISBN comes after its mark, and moves what follows it: awaited, for the next datum not to
            // be blamed for it.
            if (name == "edition-isbn")
                await Assertions.Expect(form.Locator("#edition-isbn-help")).ToBeVisibleAsync();
            if (!WithItsOwnEffect.Contains(name) && await page.EvaluateAsync<string?>(FirstMoved) is { } what)
                moved.Add(what);
        }
        return moved;
    }

    // The data whose change shows or removes something else than its mark: what the album displays through its series, the volumes an
    // omnibus covers, the opening of a website, the collections of a publisher, the check of an ISBN, the label of a date,
    // and the digits of a date, which the browser draws a pixel wider than its placeholder in some fonts.
    private static readonly string[] WithItsOwnEffect =
        ["Série", "Intégrale", "publisher-website", "Éditeur(obligatoire)", "edition-isbn", "edition-mode", "edition-date"];

    // The marks seen: that of a collection renamed is written twice, in its label for screen readers too.
    private const string Marks = ".modified-mark:not(.visually-hidden .modified-mark)";

    // Marks the next datum to change and the control that changes it; what the change does, null once each datum has its mark.
    private const string NextDatum = """
        () => {
            document.querySelectorAll('[data-target], [data-datum]').forEach(e => { delete e.dataset.target; delete e.dataset.datum; });
            const form = document.querySelector('.entry-form, .side-panel-form');
            const data = '.role-credits-line, .classification-tags, .edition-visuals, .field, fieldset, .choice';
            const controls = 'input, select, textarea, .tag-remove, .record-picker-clear';
            for (const control of form.querySelectorAll(controls)) {
                const datum = control.closest(data);
                // The type of the visuals to add is no datum of the edition.
                if (!datum || control.id === 'edition-visuals-type' || datum.querySelector('.modified-mark') || control.disabled || control.readOnly || control.type === 'hidden'
                    || control.role === 'combobox' || control.getClientRects().length === 0 && control.type !== 'file' && control.type !== 'radio')
                    continue;
                const button = control.localName === 'button';
                if (control.type === 'radio' && control.checked || control.localName === 'select' && control.options.length < 2)
                    continue;
                control.dataset.target = '';
                datum.dataset.datum = control.id || datum.querySelector('label, legend, span')?.textContent.trim().replace(/\s+/g, ' ') || control.className;
                return button || control.type === 'checkbox' || control.type === 'radio' ? 'click'
                    : control.localName === 'select' ? 'select' : control.type === 'file' || control.type === 'date' ? control.type
                    : control.inputMode === 'numeric' || control.inputMode === 'decimal' ? 'number' : 'text';
            }
            return null;
        }
        """;

    // The labels, the controls and the tags, each with its start, its top and, for a control, its size.
    private const string RememberPlaces = """
        () => {
            const shown = '.entry-form, .side-panel-form';
            window.placesOf = () => new Map([...document.querySelector(shown).querySelectorAll('label, legend, input, select, textarea, button, .tag, .role-credits-name, .classification-tags-name, h2')]
                .filter(element => element.getClientRects().length > 0 && !element.closest('.visually-hidden, .field-modified, .save-bar'))
                .map(element => {
                    const box = element.getBoundingClientRect(), sized = element.matches('input, select, textarea, button, .tag');
                    return [element, [box.left, box.top + scrollY, sized ? box.width : 0, box.height]];
                }));
            window.places = placesOf();
        }
        """;

    private const string FirstMoved = """
        () => {
            const now = placesOf();
            for (const [element, before] of places) {
                const after = now.get(element);
                if (after && before.some((value, i) => Math.abs(value - after[i]) > 0.5))
                    return `« ${document.querySelector('[data-datum]').dataset.datum} » moves ${element.localName}.${element.className} « ${element.textContent.trim().slice(0, 20)} » ${before.map(Math.round)} -> ${after.map(Math.round)}`;
            }
            return null;
        }
        """;

    // A mark on a line of its own, without a word of its label before it, or right above it for a box whose mark is under it; out of
    // the screen, or over something else of the form.
    private const string Misplaced = """
        () => [...document.querySelectorAll('.modified-mark')].filter(mark => !mark.closest('.visually-hidden')).flatMap(mark => {
            const datum = mark.closest('.role-credits-name, .classification-tags, .edition-visuals, .field, fieldset, .choice');
            const name = datum.textContent.trim().replace(/\s+/g, ' ').slice(0, 40);
            const box = mark.getBoundingClientRect();
            const middle = (box.top + box.bottom) / 2;
            const words = document.createTreeWalker(datum, NodeFilter.SHOW_TEXT);
            const under = mark.closest('.choices-mark-below') !== null && getComputedStyle(mark).position === 'absolute';
            let beside = datum.querySelector('.publisher-collection-input') !== null;
            while (!beside && words.nextNode() && !mark.contains(words.currentNode)) {
                const range = document.createRange();
                range.selectNodeContents(words.currentNode);
                beside = [...range.getClientRects()].some(line => line.width > 1 && (under
                    ? line.bottom <= box.top && box.top - line.bottom < 16 && Math.abs(line.left - box.left) < 1
                    : line.top < middle && line.bottom > middle && line.right <= box.left + 1));
            }
            const covered = [...mark.closest('.entry-form, .side-panel-form').querySelectorAll('label, legend, input, select, textarea, button, .tag, p, .modified-mark')]
                .filter(other => !other.contains(mark) && !other.closest('.visually-hidden, .save-bar') && other.getClientRects().length > 0)
                .find(other => {
                    const place = other.getBoundingClientRect();
                    return place.left < box.right - 1 && place.right > box.left + 1 && place.top < box.bottom - 1 && place.bottom > box.top + 1;
                });
            return [
                ...(beside ? [] : [`« ${name} »: its mark alone on its line`]),
                ...(covered ? [`« ${name} »: its mark over ${covered.localName} « ${covered.textContent.trim().slice(0, 20)} »`] : []),
                ...(box.right > document.documentElement.clientWidth ? [`« ${name} »: its mark out of the screen`] : []),
            ];
        })
        """;

    private async Task<(PublisherForm Publisher, SeriesForm Series, GenreForm Genre, UniverseForm Universe, AuthorForm Author)> CreateCitedAsync()
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers",
            new PublisherContent($"Dargaud {_marker}", null, [new PublisherCollectionContent(null, $"Pilote {_marker}")]));
        var genre = await PostAsync<GenreForm>("/admin/genres", new CreateGenreRequest($"Genre{_marker}"));
        var universe = await PostAsync<UniverseForm>("/admin/universes", new CreateUniverseRequest($"Univers{_marker}", null, null));
        var author = await PostAsync<AuthorForm>("/admin/authors", new CreateAuthorRequest($"Auteur{_marker}", null, null, null, null));
        var series = await PostAsync<SeriesForm>("/admin/series", new SeriesContent(
            $"Série {_marker}", null, null, null, false, false, false, null, null,
            new SeriesEditionTemplate(publisher.Id, publisher.Collections[0].Id, null, null, null, null, null, null, null), [genre.Id], [universe.Id],
            [.. Enum.GetValues<ContributionRole>().Select(role => new ContributionContent(author.Id, role))]));
        return (publisher, series, genre, universe, author);
    }

    private static FilePayload Png()
    {
        using var bitmap = new SKBitmap(60, 80);
        bitmap.Erase(SKColors.Teal);
        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return new FilePayload { Name = "Planche.png", MimeType = "image/png", Buffer = data.ToArray() };
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
