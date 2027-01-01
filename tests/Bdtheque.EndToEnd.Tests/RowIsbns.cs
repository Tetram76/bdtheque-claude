namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The ISBNs of the rows of a list of the administration, which a line never breaks (fonctionnel/presentation/libelle-d-une-edition.md):
/// none of them is hidden under the actions of its row, beside which it may not hold.
/// </summary>
internal static class RowIsbns
{
    public static async Task AssertClearOfTheActionsAsync(IPage page, string where)
    {
        var hidden = await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('[role=row] .label-isbn, [role=row] .isbn-value')].filter(isbn => isbn.getClientRects().length > 0).flatMap(isbn => {
                const box = isbn.getBoundingClientRect();
                return [...isbn.closest('[role=row]').querySelectorAll('[class$="-actions"] :is(.button, .actions-menu-toggle)')]
                    .filter(action => action.getClientRects().length > 0)
                    .map(action => action.getBoundingClientRect())
                    .filter(action => box.right > action.left && box.left < action.right && box.bottom > action.top && box.top < action.bottom)
                    .map(action => `« ${isbn.textContent} », ${(box.right - action.left).toFixed(0)}px`);
            })
            """);
        Assert.True(hidden.Length == 0, $"{where}: under the actions, {string.Join(", ", hidden)}.");
    }
}
