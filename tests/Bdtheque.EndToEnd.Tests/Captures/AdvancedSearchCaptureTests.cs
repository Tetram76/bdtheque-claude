extern alias frontend;

using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using frontend::Bdtheque.Frontend.Search;

namespace Bdtheque.EndToEnd.Tests.Captures;

/// <summary>
/// The advanced search of the consultation (visuel/recherche-avancee/), captured in each offered theme on the application of the
/// records (<see cref="RecordsApplication"/>), whose records are fixed: the blank screen; albums published before 1965 and none of
/// them rated, a group within the conditions, presented as the rows of their list; the universes, an entity without a list of
/// the consultation, one per line; the albums with none or at least two editions of more than 40 pages, a link to several
/// records; the editions published after the first publication of their album, a data compared to that of a linked record; the
/// data of linked records by their path, within a linked list; a value left empty, refused under the criteria; and, opened by a
/// click, the panel of a condition, its line highlighted under it, that of a linked list, its numbers each on a line, and that of a
/// condition, the menu of its data open (visuel/recherche-avancee/recherche-avancee.md, #768).
/// </summary>
[Collection(RecordsApplication.Name)]
public sealed class AdvancedSearchCaptureTests(RecordsApplication application) : BrowserTest<RecordsApplication>(application)
{
    private static readonly SearchCondition LongEditions =
        new SearchGroup(SearchOperator.And, [new SearchCriterion("pageCount", SearchComparison.GreaterThan, ["40"])]);

    private static readonly Dictionary<string, AdvancedSearchAddress> States = new()
    {
        ["blank"] = new(),
        ["results"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("firstPublicationDate", SearchComparison.LessThan, ["1965"]),
            new SearchNot(new SearchGroup(SearchOperator.Or, [new SearchCriterion("rating", SearchComparison.IsSet)])),
        ])),
        ["records"] = new(EntityKind.Universe, new SearchGroup(SearchOperator.And, [])),
        ["days"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And, [new SearchCriterion("createdAt", SearchComparison.NotBetween, ["2026-01-15", "2026-12-04"])])),
        ["nested"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And,
        [
            new SearchCriterion("title", SearchComparison.Contains, ["Kirk"]),
            new SearchGroup(SearchOperator.Or,
            [
                new SearchGroup(SearchOperator.And, [new SearchCriterion("rating", SearchComparison.IsNotSet), new SearchCriterion("volumeNumber", SearchComparison.LessThan, ["4"])]),
                new SearchCriterion("firstPublicationDate", SearchComparison.LessThan, ["1956"]),
            ]),
        ])),
        // A link to several records: its name, two numbers of which one will do, the second between two bounds, then the conditions on
        // its records.
        ["links"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And,
        [
            new SearchGroup(SearchOperator.Or,
            [
                new SearchLink("editions", LongEditions, new SearchQuantifier(SearchQuantifierKind.Count, SearchComparison.EqualTo, ["1"])),
                new SearchLink("editions", LongEditions, new SearchQuantifier(SearchQuantifierKind.Count, SearchComparison.Between, ["3", "5"])),
            ]),
        ])),
        // A data compared to that of a linked record: the editions published after the first publication of their album.
        ["compared"] = new(EntityKind.Edition, new SearchGroup(SearchOperator.And,
        [
            new SearchDataComparison("publicationYear", SearchComparison.GreaterThan, new SearchOperand("firstPublicationDate", ["album"]), DatePrecision: SearchDatePrecision.Year),
        ])),
        // The data of linked records by their path, one within a linked list (« Série › Titre », « Éditeur › Nom »).
        ["paths"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And,
        [
            new SearchLink("series", new SearchCriterion("title", SearchComparison.Contains, ["Kirk"])),
            new SearchLink("editions", new SearchGroup(SearchOperator.And,
                [new SearchLink("publisher", new SearchCriterion("name", SearchComparison.Contains, ["a"]))]), new SearchQuantifier(SearchQuantifierKind.Any)),
        ])),
        // A yes or no, chosen in a toggle of two segments in its panel (decision of the user, #768).
        ["flags"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And, [new SearchCriterion("specialIssue", SearchComparison.Is, ["true"])])),
        ["error"] = new(EntityKind.Album, new SearchGroup(SearchOperator.And, [new SearchCriterion("title", SearchComparison.Contains, [""])])),
    };

    // The states a click opens, which no address carries: the panel of the first condition of a state, its line highlighted under
    // it; the same, the menu of its data open under its field. The line « … » of a condition added would grow the page under the
    // panel, whose window a capture never changes then (choix-implementation/outillage/captures-de-reference.md): the tests of the component fix it.
    private static readonly Dictionary<string, (string State, Func<IPage, Task> Open)> Opened = new()
    {
        ["panel"] = ("nested", page => page.Locator(".criteria-sentence").First.ClickAsync()),
        // The panel of a linked list: its numbers, each on a line of its own (decision of the user, #768).
        ["counts"] = ("links", page => page.Locator(".criteria-head .criteria-hole").First.ClickAsync()),
        ["yesno"] = ("flags", page => page.Locator(".criteria-sentence").First.ClickAsync()),
        // Two dates at the month, each bound in one piece, its month and its year side by side, the precision on a line of its own.
        ["bounds"] = ("days", async page =>
        {
            await page.Locator(".criteria-sentence").First.ClickAsync();
            await page.Locator("#criteria-panel-precision").GetByText("au mois", new() { Exact = true }).ClickAsync();
        }),
        ["menu"] = ("nested", async page =>
        {
            await page.Locator(".criteria-sentence").First.ClickAsync();
            await page.Locator("#criteria-panel-data").ClickAsync();
            await page.Locator("#criteria-data-menu:popover-open").WaitForAsync();
        }),
    };

    public static TheoryData<string, string, string> Captures
    {
        get
        {
            var captures = new TheoryData<string, string, string>();
            foreach (var theme in TestThemes.Covered)
            foreach (var state in States.Keys.Concat(Opened.Keys))
            foreach (var viewport in ScreenCaptureTests.Viewports.Keys)
                captures.Add(theme.Key, state, viewport);
            return captures;
        }
    }

    [LinuxTheory, EachTheme]
    [MemberData(nameof(Captures))]
    public async Task Screen_LooksLikeItsReference(string theme, string state, string viewport)
    {
        var page = await NewCapturePageAsync(theme, ScreenCaptureTests.Viewports[viewport]);
        var opened = Opened.GetValueOrDefault(state);
        await PageReadiness.GotoAsync(page, States[opened.State ?? state].Href());
        // The criteria, an interactive island, once its circuit has rendered them.
        await page.Locator("form.criteria[data-interactive]").WaitForAsync();
        if (opened.Open is { } open)
        {
            // The window as high as the page before the panel, a modal dialog, opens over it.
            await ScreenCaptureTests.FitWindowToPageAsync(page);
            await open(page);
            await page.Locator("dialog.side-panel[open]").WaitForAsync();
        }

        CaptureStore.Verify(theme, $"advanced-search-{state}.{viewport}", await ScreenCaptureTests.CaptureAsync(page));
    }
}
