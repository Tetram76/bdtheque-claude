namespace Bdtheque.EndToEnd.Tests.Theming;

/// <summary>
/// The pieces of tape that hold the covers in « Le fanzine en risographie » (visuel/dashboard/le-fanzine-en-risographie.md):
/// across the top edge of the cover, whatever its format.
/// </summary>
internal static class Tape
{
    /// <summary>Gives every cover the format to judge, that of the generic visual of an edition à l'italienne or of another.</summary>
    public static Task GiveCoversTheFormatAsync(IPage page, bool landscape) => page.EvaluateAsync("""
        landscape => {
            for (const cover of document.querySelectorAll('.cover')) {
                const visual = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
                // The scope of the isolated styles of the component, which the application writes on every cover.
                for (const { name } of cover.attributes)
                    if (name.startsWith('b-'))
                        visual.setAttribute(name, '');
                visual.setAttribute('class', landscape ? 'cover cover-generic cover-landscape' : 'cover cover-generic');
                cover.replaceWith(visual);
            }
        }
        """, landscape);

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
}
