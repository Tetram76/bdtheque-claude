namespace Bdtheque.EndToEnd.Tests.Controls;

/// <summary>
/// The buttons shown in a page smaller than the smallest size of a button on a smartphone
/// (visuel/charte-graphique/convivialite-et-efficacite.md, #825, #856): none is, the actions written as links included. Checked on
/// every screen captured on a smartphone, in each of its states and themes (<see cref="Captures.ScreenCaptureTests"/>), and by
/// <see cref="ButtonSizeTests"/> in the states no capture shows.
/// </summary>
internal static class SmallButtons
{
    // Each one smaller than 40 px in one of its dimensions, by its class and its name, but the parts of the plan of the criteria of
    // the advanced search, the only exception (decisions of the user, #768, #825, #856): its lines and their additions stay compact.
    private const string Find = """
        () => [...document.querySelectorAll('button, [role=button], a.button, summary')]
            .filter(element => !element.closest('.visually-hidden') && !element.closest('.criteria-plan'))
            .map(element => [element, element.getBoundingClientRect()])
            .filter(([element, box]) => box.width > 0 && box.height > 0 && getComputedStyle(element).visibility !== 'hidden')
            .filter(([, box]) => box.width < 39.5 || box.height < 39.5)
            .map(([element, box]) => `${element.className} « ${element.getAttribute('aria-label') ?? element.textContent.trim()} » ${box.width}x${box.height}`)
        """;

    public static async Task AssertNoneAsync(IPage page)
    {
        var found = await page.EvaluateAsync<string[]>(Find);
        // All of them, in full: the message of Assert.Empty cuts the list and its texts.
        Assert.True(found.Length == 0, $"Buttons under 40 px: {string.Join("; ", found)}.");
    }
}
