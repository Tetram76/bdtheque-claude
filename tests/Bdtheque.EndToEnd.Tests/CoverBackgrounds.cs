using System.Text.RegularExpressions;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The background image a theme paints a cover without image with (--cover-generic, themes/base.css), as the browser computes
/// it: what tells the generic visual from a frame that wiped it out.
/// </summary>
internal static partial class CoverBackgrounds
{
    /// <summary>The grey diagonal stripes of the generic visual of an edition without cover.</summary>
    [GeneratedRegex("^repeating-linear-gradient")]
    public static partial Regex GenericVisual();
}
