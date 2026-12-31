namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The pieces of tape that hold the covers in « Le fanzine en risographie » (visuel/dashboard/le-fanzine-en-risographie.md):
/// across the top edge of the cover, around its middle, whatever its format, each laid by hand (themes/fanzine.js).
/// </summary>
internal static class Tape
{
    /// <summary>
    /// How far the middle of a tape may be from that of its cover, as a share of the width of that cover: laid a little off
    /// it, never so far that it looks misplaced (decision of the user, #830).
    /// </summary>
    public const double FurthestFromTheMiddle = 0.1;

    /// <summary>Makes the random numbers of the page to come all the same, to judge the furthest a piece of tape is laid.</summary>
    public static Task DrawAlwaysAsync(IPage page, double number) =>
        page.AddInitScriptAsync($"Math.random = () => {number.ToString(System.Globalization.CultureInfo.InvariantCulture)};");

    /// <returns>For each element that carries a tape, how the tape is laid: its place, its length, its tilt and its outline.</returns>
    public static Task<string[]> LaidAsync(ILocator holders) => holders.EvaluateAllAsync<string[]>("""
        holders => holders.map(holder => {
            const { left, top, width, rotate, clipPath } = getComputedStyle(holder, '::after');
            return [left, top, width, rotate, clipPath].join(' ');
        })
        """);

    /// <summary>Gives every cover, or those of a selector, the format to judge, that of the generic visual of an edition à l'italienne or of another.</summary>
    public static Task GiveCoversTheFormatAsync(IPage page, bool landscape, string covers = ".cover") => page.EvaluateAsync("""
        ({ landscape, covers }) => {
            for (const cover of document.querySelectorAll(covers)) {
                const visual = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
                // The scope of the isolated styles of the component, which the application writes on every cover.
                for (const { name } of cover.attributes)
                    if (name.startsWith('b-'))
                        visual.setAttribute(name, '');
                visual.setAttribute('class', landscape ? 'cover cover-generic cover-landscape' : 'cover cover-generic');
                visual.setAttribute('viewBox', landscape ? '0 0 40 30' : '0 0 30 40');
                cover.replaceWith(visual);
            }
        }
        """, new { landscape, covers });

    /// <returns>
    /// For each element that carries a tape, how far under the top of the tape the edge of its highest cover is, as a share of the
    /// height of the tape: between 0 and 1, the tape is across that edge.
    /// </returns>
    public static Task<double[]> EdgesUnderAsync(ILocator holders) => holders.EvaluateAllAsync<double[]>("""
        holders => holders.map(holder => {
            const tape = getComputedStyle(holder, '::after');
            // The middle of the top edge of a cover, which its tilt around its centre leaves in place, to a hair.
            const edges = [...holder.querySelectorAll('.cover')].map(cover => {
                const box = cover.getBoundingClientRect();
                return box.top + box.height / 2 - parseFloat(getComputedStyle(cover).height) / 2;
            });
            // The tape is placed in the row of the visual of a record, under the mention of its kind; in the slot of a cover otherwise.
            const area = (holder.querySelector('.record-kind + *') ?? holder).getBoundingClientRect();
            return (Math.min(...edges) - area.top - parseFloat(tape.top)) / parseFloat(tape.height);
        })
        """);

    /// <returns>
    /// For each element that carries a tape, how far the middle of the tape is from that of its highest cover, as a share of the
    /// width of that cover.
    /// </returns>
    public static Task<double[]> OffsetsFromTheMiddleAsync(ILocator holders) => holders.EvaluateAllAsync<double[]>("""
        holders => holders.map(holder => {
            const tape = getComputedStyle(holder, '::after');
            const highest = [...holder.querySelectorAll('.cover')].map(cover => cover.getBoundingClientRect())
                .reduce((first, second) => second.top < first.top ? second : first);
            const area = (holder.querySelector('.record-kind + *') ?? holder).getBoundingClientRect();
            const middle = area.left + parseFloat(tape.left) + parseFloat(tape.width) / 2;
            return Math.abs(middle - highest.left - highest.width / 2) / highest.width;
        })
        """);
}
