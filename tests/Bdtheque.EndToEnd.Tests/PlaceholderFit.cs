namespace Bdtheque.EndToEnd.Tests;

/// <summary>Whether the placeholder of a field is read whole, which nothing in the layout tells: a field cuts it silently.</summary>
internal static class PlaceholderFit
{
    /// <summary>Asserts that the placeholder, in the font of the field, holds between its inner margins.</summary>
    public static async Task AssertWholeAsync(ILocator field, string theme)
    {
        var widths = await field.EvaluateAsync<double[]>("""
            field => {
                const style = getComputedStyle(field);
                const context = document.createElement('canvas').getContext('2d');
                context.font = `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
                return [
                    context.measureText(field.placeholder).width,
                    field.getBoundingClientRect().width - ['paddingLeft', 'paddingRight', 'borderLeftWidth', 'borderRightWidth']
                        .reduce((sum, side) => sum + parseFloat(style[side]), 0),
                ];
            }
            """);

        Assert.True(widths[0] > 0 && widths[0] <= widths[1], $"{theme}: the placeholder takes {widths[0]}px, the field leaves it {widths[1]}px.");
    }
}
