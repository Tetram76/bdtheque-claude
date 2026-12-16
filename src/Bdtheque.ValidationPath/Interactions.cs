using System.Text.RegularExpressions;

namespace Bdtheque.ValidationPath;

/// <summary>
/// The interactions a rule waits for, which no page shows by itself: the pointer over an element, the focus of the keyboard.
/// The measurement forces them on the elements of the rule (<c>CSS.forcePseudoState</c>), and the guide asks the user to bring
/// them about.
/// </summary>
public static partial class Interactions
{
    public const string Hover = "hover";
    public const string Keyboard = "keyboard";

    /// <summary>The interactions a selector waits for, in a stable order.</summary>
    public static IReadOnlyList<string> Of(string selector)
    {
        var classes = PseudoClassPattern().Matches(selector).Select(match => match.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);
        var interactions = new List<string>();
        if (classes.Contains("hover") || classes.Contains("active"))
            interactions.Add(Hover);
        if (classes.Overlaps(["focus", "focus-visible", "focus-within"]))
            interactions.Add(Keyboard);
        return interactions;
    }

    /// <summary>The pseudo-classes to force on the elements of a rule (<c>CSS.forcePseudoState</c>).</summary>
    public static IReadOnlyList<string> Forced(string selector) =>
        [.. PseudoClassPattern().Matches(selector).Select(match => match.Groups["name"].Value).Distinct()];

    /// <summary>
    /// The selector of the elements a rule styles once their interaction brought about: its interactions replaced by a
    /// condition every element meets, and its pseudo-elements, which no query finds, left out.
    /// </summary>
    public static string ElementsOf(string selector) =>
        PseudoElementPattern().Replace(PseudoClassPattern().Replace(selector, ":where(*)"), "");

    [GeneratedRegex(@"(?<!:):(?<name>hover|active|focus-visible|focus-within|focus)(?![\w-])")]
    private static partial Regex PseudoClassPattern();

    [GeneratedRegex(@"::[\w-]+(\([^)]*\))?|:(before|after|first-line|first-letter)(?![\w-])")]
    private static partial Regex PseudoElementPattern();
}
