extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The part « dont… » of the phrase of the albums in the collection, on its own line in a column cell whose row is already high
/// enough for it, on one line otherwise (visuel/listes/principes-communs.md, partie « dont… » à la ligne), in each list that
/// says the phrase: the series and the authors, of the administration and of the consultation. Measured on the rendering,
/// never presumed from the content of the row: each row is measured as it is, then with the part on the other side of the
/// line, which must not make a row that holds it on its own line any higher, and makes a row that does not hold it higher.
/// </summary>
[Collection(ApplicationCollection.Name)]
public sealed class CollectionShareLineTests(ApplicationHost application) : BrowserTest<ApplicationHost>(application)
{
    private static readonly SeriesEditionTemplate NoTemplate = new(null, null, null, null, null, null, null, null, null);

    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    // Each row of the list, measured as it is and with its part « dont… » moved across the line, put back at once.
    private const string MeasureRows =
        """
        ([rows, cell]) => [...document.querySelectorAll(rows)].flatMap(row => {
            const share = row.querySelector(`${cell} .collection-share`);
            if (!share) return [];
            const own = getComputedStyle(share).display === 'block';
            const height = row.getBoundingClientRect().height;
            share.style.display = own ? 'inline' : 'block';
            const moved = row.getBoundingClientRect().height;
            share.style.display = '';
            return [{ entry: row.querySelector('.row-entry').textContent.trim(), column: getComputedStyle(row.parentElement.querySelector('[role=row]')).display !== 'none', own, height, moved }];
        })
        """;

    // Read from the page by Playwright, which fills the properties of a new instance.
    public sealed class RowMeasure
    {
        public string Entry { get; set; } = "";
        public bool Column { get; set; }
        public bool Own { get; set; }
        public double Height { get; set; }
        public double Moved { get; set; }
    }

    [Theory]
    [InEachTheme("admin-series", 414)]
    [InEachTheme("admin-series", 768)]
    [InEachTheme("admin-series", 1024)]
    [InEachTheme("admin-series", 1440)]
    [InEachTheme("admin-authors", 414)]
    [InEachTheme("admin-authors", 768)]
    [InEachTheme("admin-authors", 1024)]
    [InEachTheme("admin-authors", 1440)]
    [InEachTheme("series", 414)]
    [InEachTheme("series", 768)]
    [InEachTheme("series", 1024)]
    [InEachTheme("series", 1440)]
    [InEachTheme("authors", 414)]
    [InEachTheme("authors", 768)]
    [InEachTheme("authors", 1024)]
    [InEachTheme("authors", 1440)]
    public async Task PartDont_OnItsOwnLine_InAColumnCell_WhereTheRowIsAlreadyHighEnough(string theme, string list, int width)
    {
        var (path, rows, cell) = await CreateAsync(list);
        var page = await NewPageInThemeAsync(theme, new ViewportSize { Width = width, Height = 900 });
        if (list.StartsWith("admin-", StringComparison.Ordinal))
            await ApplicationHost.SignInAsync(page, path);
        else
            await PageReadiness.GotoAsync(page, path);
        await PageReadiness.WaitAsync(page);

        var measures = await page.EvaluateAsync<RowMeasure[]>(MeasureRows, new[] { rows, cell });

        Assert.Equal(2, measures.Length);
        var report = string.Join("; ", measures.Select(m => $"{m.Entry}: column {m.Column}, own line {m.Own}, {m.Height}px, moved {m.Moved}px"));
        foreach (var measure in measures)
        {
            // The row keeps its height with the part « dont… » on its own line: it already had the height for it.
            var highEnough = measure.Own ? measure.Moved >= measure.Height : measure.Moved <= measure.Height;
            Assert.True(measure.Own == (measure.Column && highEnough), $"{theme}, {list} at {width}px: {report}.");
        }
    }

    // A series, or an author, credited on three albums of which one is in the collection; an author under a pseudonym too, whose
    // row has its first and last name under the entry.
    private async Task<(string Path, string Rows, string Cell)> CreateAsync(string list)
    {
        switch (list)
        {
            case "admin-series" or "series":
                await CreateSeriesAsync($"Barracuda {_marker}");
                await CreateSeriesAsync($"Blacksad {_marker}");
                return (list == "series" ? $"{AppPaths.Series}?q={_marker}" : $"{AppPaths.AdminSeries}?q={_marker}", ".series-row:not(.series-row-head)", ".series-albums");
            default:
                await CreateAuthorAsync(new CreateAuthorRequest($"Gibrat {_marker}", "Jean-Pierre", null, null, "Française"));
                await CreateAuthorAsync(new CreateAuthorRequest($"Gotlieb {_marker}", "Marcel", $"Gotlib {_marker}", null, "Française"));
                return (list == "authors" ? $"{AppPaths.Authors}?q={_marker}" : $"{AppPaths.AdminAuthors}?q={_marker}", ".author-row:not(.author-row-head)", ".author-albums");
        }
    }

    private async Task CreateSeriesAsync(string title)
    {
        var series = await PostAsync<SeriesForm>("/admin/series", new SeriesContent(title, null, null, null, false, false, false, null, null, NoTemplate, [], [], []));
        await CreateAlbumsAsync(series.Id, []);
    }

    private async Task CreateAuthorAsync(CreateAuthorRequest request)
    {
        var author = await PostAsync<AuthorForm>("/admin/authors", request);
        await CreateAlbumsAsync(null, [new(author.Id, ContributionRole.Scenarist)]);
    }

    // Three albums, the first of them in the collection.
    private async Task CreateAlbumsAsync(Guid? seriesId, ContributionContent[] contributions)
    {
        var publisher = await PostAsync<PublisherForm>("/admin/publishers", new PublisherContent($"Éditeur {Guid.NewGuid():N}", null, []));
        for (var volume = 1; volume <= 3; volume++)
        {
            var album = await PostAsync<AlbumForm>("/admin/albums", new AlbumContent(
                seriesId is null ? $"Album {Guid.NewGuid():N}" : null, null, seriesId, AlbumType.Regular, false, seriesId is null ? null : volume,
                null, null, null, null, null, null, null, [], [], contributions));
            if (volume == 1)
                await PostAsync<EditionForm>($"/admin/albums/{album.Id}/editions", new CreateEditionRequest(
                    new EditionContent(
                        publisher.Id, null, 2001, null, null, null, null, null, null, null, false, true, null,
                        AcquisitionMode.Purchase, false, null, null, null, false, null, null, null, null),
                    album.Version));
        }
    }

    private async Task<TForm> PostAsync<TForm>(string path, object request)
    {
        using var api = Application.CreateApiClient();
        using var response = await api.PostAsJsonAsync(path, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TForm>())!;
    }
}
