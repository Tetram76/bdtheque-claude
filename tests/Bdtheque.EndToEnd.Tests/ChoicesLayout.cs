namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The place of the boxes to check of an entry form on their line of fields (visuel/saisie-edition/contenu.md,
/// visuel/saisie-album/contenu.md, #857): level with the control of a field beside them, and without any room above them when
/// no field is on their line. Which boxes are alone depends on the width and on the font of the theme: each is judged on the
/// line where it is.
/// </summary>
internal static class ChoicesLayout
{
    // Cells of a same line overlap in height; those of two lines never do, a gap keeping them apart.
    private const string MisplacedScript = """
        () => [...document.querySelectorAll('.choices-beside-fields')].flatMap(cell => {
            const own = cell.getBoundingClientRect();
            const choice = cell.querySelector('.choice').getBoundingClientRect();
            const field = [...cell.parentElement.children].find(other => {
                const box = other.getBoundingClientRect();
                return !other.matches('.choices-beside-fields') && box.top < own.bottom && box.bottom > own.top;
            });
            const name = cell.textContent.trim();
            if (!field) {
                const room = choice.top - own.top;
                return Math.abs(room) < 1 ? [] : [`${name}: alone, with ${room} px above it`];
            }
            const control = [...field.querySelectorAll('input, select')].find(input => input.offsetHeight > 1).getBoundingClientRect();
            const offset = (choice.top + choice.bottom - control.top - control.bottom) / 2;
            return Math.abs(offset) < 1.5 ? [] : [`${name}: ${offset} px off the control beside it`];
        })
        """;

    public static async Task AssertInPlaceAsync(IPage page)
    {
        await Assertions.Expect(page.Locator(".choices-beside-fields").First).ToBeVisibleAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>(MisplacedScript));
    }
}
