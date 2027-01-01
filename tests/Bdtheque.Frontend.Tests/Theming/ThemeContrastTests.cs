using System.Globalization;
using System.Text.RegularExpressions;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Frontend.Theming;

namespace Bdtheque.Frontend.Tests.Theming;

/// <summary>
/// Every pair of colors of the contracts meant to be read together reaches its contrast, in every offered theme: 4.5:1
/// for a text, 3:1 for a large text and for the border of a control (WCAG 2.2, 1.4.3 and 1.4.11), never stricter than the
/// norm. A theme only redefines the contracts of the base theme (choix-implementation/socle/themes.md), so its colors are
/// those of the base theme overlaid with its own.
/// </summary>
public sealed partial class ThemeContrastTests
{
    private const double Text = 4.5;
    private const double LargeText = 3;
    private const double NonText = 3;

    // The pairs of colors of its identity for which a theme departs from the contrast of a text, decided by the user, pair
    // by pair (choix-implementation/socle/composants-et-contrastes-des-themes.md): the threshold of a large text then stands in for it, whatever the size
    // of the text and whatever the contract that lays it. « Le fanzine en risographie » lays white on its pink and its pink
    // on its paper (#807).
    private static readonly Dictionary<string, (string Foreground, string Background)[]> Derogations = new()
    {
        ["fanzine"] = [("#FFFFFF", "#F044A6"), ("#F044A6", "#F4EFE4")],
    };

    private static readonly (string Foreground, string Background, double Minimum)[] Pairs =
    [
        ("text", "background", Text),
        ("text", "surface", Text),
        ("text", "surface-raised", Text),
        ("text-secondary", "background", Text),
        ("text-secondary", "surface", Text),
        ("text-muted", "background", Text),
        ("text-muted", "surface", Text),
        ("text-muted", "surface-raised", Text),
        ("text-on-inverse", "surface-inverse", Text),
        ("accent-text", "background", Text),
        ("accent-text", "surface", Text),
        ("accent-text", "surface-raised", Text),
        ("text-secondary", "surface-raised", Text),
        // A text set apart in a second ink, on the background or the surface (the edition in the spotlight of the fanzine).
        ("text-accented", "background", Text),
        ("text-accented", "surface", Text),
        ("text-on-accent", "accent", Text),
        ("text-on-alert", "alert", Text),
        ("text-on-info", "info", Text),
        ("text-on-delete", "delete", Text),
        ("text-on-tag", "tag", Text),
        // An album of the collection, a series complete.
        ("text-on-possession", "possession", Text),
        // What a page features (visuel/dashboard/le-sommaire-de-magazine.md): the text of a tag laid on a picture, and a figure
        // in the feature color on the inverse surface (the counters on the cover of a magazine).
        ("text-on-feature", "feature", Text),
        ("feature", "surface-inverse", Text),
        // The line of the festival (visuel/dashboard/le-festival-en-metro.md): the « N » of a terminus, read on its disk.
        ("text-on-line", "line", Text),
        // What the pointer or the keyboard designates: the active entry of a list of options, which alone tells the entry
        // that Enter chooses, on the floating surface of the list; a quiet control hovered or open, on the surface.
        ("text-on-highlight", "highlight", Text),
        ("highlight", "surface-raised", NonText),
        ("highlight", "surface", NonText),
        ("control-border", "background", NonText),
        ("control-border", "surface", NonText),
        ("control-border", "surface-raised", NonText),
        // A control: its text, its placeholder (visuel/liste-albums/controles.md) and the border of a control in error.
        ("text", "control-background", Text),
        ("text-muted", "control-background", Text),
        ("placeholder", "control-background", Text),
        ("control-border", "control-background", NonText),
        ("alert", "surface", NonText),
        ("alert", "surface-raised", NonText),
        ("alert", "control-background", NonText),
        // The color of deletion: an item of a menu that deletes, on the menu (visuel/liste-albums/contenu.md); the operation
        // « Suppression » of the change log and the removal of a collection of a publisher, laid on the surface, whatever
        // the tint of their block; a visual refused, on the background of the controls.
        ("delete", "surface-raised", Text),
        ("delete", "surface", Text),
        ("delete", "control-background", Text),
        .. Enumerable.Range(1, 7).Select(index => ("text-on-palette", $"palette-{index}", Text)),
        .. Enumerable.Range(1, 7).Select(index => ($"text-on-monogram-{index}", $"monogram-{index}", Text)),
        // The links of an empty collection to its lists, each on its own tint in a theme that draws them as pills
        // (visuel/dashboard/la-couverture-du-jour.md).
        ("text-albums-link", "palette-2", Text),
        ("text-series-link", "palette-4", Text),
        ("text-authors-link", "palette-5", Text),
        // The header: its texts, its search field, the tag of the administration and the help button.
        ("text-on-header", "header", Text),
        ("text-on-header-field", "header-field", Text),
        ("header-placeholder", "header-field", Text),
        // The cross that clears its search, a control drawn in the color of its magnifier (visuel/liste-albums/controles.md);
        // that of the fields of the page, in the muted text, is read as a text on the control above.
        ("header-icon", "header-field", NonText),
        ("header-field-border", "header", NonText),
        ("text-on-header-tag", "header-tag", Text),
        ("text-on-help", "help", Text),
        ("text-on-help-hover", "help-hover", Text),
        // The value a merge retains (visuel/fusion/fusion-de-deux-fiches.md): the value, its record, « Lire la suite ».
        ("text", "merge-retained", Text),
        ("text-muted", "merge-retained", Text),
        ("accent-text", "merge-retained", Text),
        // A notice within a block (e.g. the authors of an album taken from its series): what tells it from the block is checked
        // apart (Notice_IsToldFromItsBlock).
        ("text-on-notice", "notice", Text),
        // What the user had entered before the record was reloaded, under a datum: its text and actions on its own tint, and its frame,
        // which sets it apart from the block that holds it, whatever its tint.
        ("text-on-redo", "redo", Text),
        ("redo-border", "redo", NonText),
        ("redo-border", "surface", NonText),
        .. Enumerable.Range(1, 14).Select(index => ("redo-border", $"block-tint-{index}", NonText)),
        // A datum the user changed (#355): its pill, which must stand out from what holds it, and the ring of a tag added.
        ("text-on-modified", "modified", Text),
        ("modified-border", "surface", NonText),
        ("modified-border", "background", NonText),
        ("modified-border", "tag", NonText),
        ("modified", "tag", NonText),
        .. Enumerable.Range(1, 14).Select(index => ("modified-border", $"block-tint-{index}", NonText)),
        // The row of the record just saved in its list (visuel/listes/principes-communs.md, fiche enregistrée, #346): the texts,
        // links and controls of a row on its tint, and the bar that sets it apart from that tint and from the surface.
        ("text", "saved-row", Text),
        ("text-secondary", "saved-row", Text),
        ("text-muted", "saved-row", Text),
        ("accent-text", "saved-row", Text),
        ("control-border", "saved-row", NonText),
        ("saved-row-mark", "saved-row", NonText),
        // The tile of a type of record of the home page of the administration: its name, detail and links.
        ("text", "tile", Text),
        ("text-muted", "tile", Text),
        ("accent-text", "tile", Text),
        // The genres and the universes of a record, each in colors of their own.
        ("text-on-genre", "genre", Text),
        ("text-on-universe", "universe", Text),
        // The record of an author: each role in a colour of its own; the box of the albums of an unfolded series, which holds
        // their titles, what places them and the links to their records.
        ("text-on-role-scenarist", "role-scenarist", Text),
        ("text-on-role-illustrator", "role-illustrator", Text),
        ("text-on-role-colorist", "role-colorist", Text),
        ("text", "nest", Text),
        ("text-muted", "nest", Text),
        ("accent-text", "nest", Text),
        // The line of a condition of the advanced search hovered or open in its panel, its conjunction and what it says in text
        // only in the secondary colour (visuel/recherche-avancee/recherche-avancee.md).
        ("text-secondary", "nest", Text),
        // A block of its own tint holds what a surface holds: texts, links and the borders of its controls. The border of a
        // control in error is read against the inside of the control (alert on control-background, above), which suffices.
        .. Enumerable.Range(1, 14).SelectMany(index => new[]
        {
            ("text", $"block-tint-{index}", Text),
            ("text-secondary", $"block-tint-{index}", Text),
            ("text-muted", $"block-tint-{index}", Text),
            ("accent-text", $"block-tint-{index}", Text),
            ("control-border", $"block-tint-{index}", NonText),
        }),
    ];

    // The placeholder of a field, and the one of the search field of the header, against the text typed into that field,
    // from which it stands apart whatever the color of that text (visuel/liste-albums/controles.md).
    private static readonly (string Placeholder, string Text)[] PlaceholderPairs =
    [
        ("placeholder", "text"),
        ("header-placeholder", "text-on-header-field"),
    ];

    // No standard measures how far a placeholder stands apart from the text: the smallest gap the themes already validated
    // keep between them (1.59:1, white text on the header of « La couverture du jour »), rounded down.
    private const double PlaceholderApart = 1.5;

    // The muted text (a datum absent, a detail) is attenuated from the text (visuel/charte-graphique/convivialite-et-efficacite.md),
    // while legible as a text on every block: the tints of the cases of « La planche encrée » leave room only for its black,
    // lightened to 1.28:1, the smallest gap of the themes, rounded down.
    private const double MutedApart = 1.25;

    // A frameless notice is no control, and no standard measures how far its fill stands apart from its block: that of « L'album
    // de vignettes », its light blue on cream (CIE76 ΔE*ab 27.7), rounded down to the ten.
    private const double FillApart = 20;

    // The tag of the possession of an album (« Possédé ») stands apart from the chips of colour presented beside it:
    // the roles of an author, the genres and the universes of a record. Measured as a colour difference (CIE76 ΔE*ab), the
    // contrast ratio telling nothing of two hues of the same lightness: at least the smallest gap the validated themes keep
    // between two chips meant to be told apart (49.7, the amber and the rust of the roles of « La gazette »), rounded down to the ten, the gap DayPalette keeps between the accent and the tint.
    private static readonly string[] ChipsBesideThePossession = ["role-scenarist", "role-illustrator", "role-colorist", "genre", "universe"];
    private const double ChipsApart = DayPalette.ChipsApart;

    // A theme painted by the day: the stage of the home page, of the deep colour (surface-inverse), white texts and their
    // light version, on the deep colour, on the reflection of the accent in a corner of the stage, and on a field of the header.
    private static readonly (string Foreground, string Background, double Minimum)[] DayPairs =
    [
        ("text-on-inverse", "day-reflection", Text),
        ("day-light-on-deep", "surface-inverse", Text),
        ("day-light-on-deep", "day-reflection", Text),
        ("day-light-on-deep", "header-field", Text),
        // The call to the administration of an empty collection, on a field of the header, and the pill of the advanced search.
        ("text-on-inverse", "header-field", Text),
        ("day-deep-text", "day-tint", Text),
    ];

    // A theme that lays the foot of the pages on a band of its own: the dot of the audience measurement, active or refused, whose
    // colours are chosen for the page, not for that band. On the background of the page, the dot is not held to this
    // threshold: the state is written beside it, which spares it the contrast of the norm.
    private static readonly (string Foreground, string Background, double Minimum)[] FooterPairs =
    [
        ("state-on", "footer", NonText),
        ("state-off", "footer", NonText),
    ];

    // Covers of every kind (visuel/dashboard/la-couverture-du-jour.md, Lisibilité): none (the theme's own colours), pale
    // (yellow, white), of middle tone, dark, grey, saturated, and a deep colour the API would have left too light.
    private static readonly Dictionary<string, CoverPalette?> Covers = new()
    {
        ["none"] = null,
        ["blue"] = new("#2F5BA8", "#14295A", "#D8342B"),
        ["pale yellow"] = new("#F5E663", "#5C5208", "#F2D23C"),
        ["white"] = new("#FFFFFF", "#383838", "#FAFAFA"),
        ["middle tone"] = new("#7A7A7A", "#383838", "#7A7A7A"),
        ["black"] = new("#000000", "#000000", "#000000"),
        ["red"] = new("#FF0000", "#700000", "#00FF00"),
        ["cyan"] = new("#00FFFF", "#007070", "#FF00FF"),
        ["light deep"] = new("#F5E663", "#F5E663", "#2F5BA8"),
    };

    public static TheoryData<string, string> OfferedThemes
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var theme in ThemeCatalog.Offered)
            foreach (var cover in theme.PaintedByTheDay ? [.. Covers.Keys] : (string[])["none"])
                data.Add(theme.Key, cover);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(OfferedThemes))]
    public void ColorsReadTogether_ReachTheirContrast(string themeKey, string cover)
    {
        var theme = ThemeCatalog.Offered.Single(theme => theme.Key == themeKey);
        var colors = ColorsOf(theme, theme.PaintedByTheDay ? DayPalette.Of(Covers[cover]) : null);

        var failures = Pairs.Concat(theme.PaintedByTheDay ? DayPairs : [])
            .Concat(Same(colors["footer"], colors["background"]) ? [] : FooterPairs)
            .Select(pair => pair.Minimum == Text && IsDerogated(theme, colors, pair) ? pair with { Minimum = LargeText } : pair)
            .Select(pair => (pair, ratio: ContrastRatio(colors[pair.Foreground], colors[pair.Background])))
            .Where(result => result.ratio < result.pair.Minimum)
            .Select(result => $"{result.pair.Foreground} on {result.pair.Background}: {result.ratio:0.00}:1 < {result.pair.Minimum}:1");

        Assert.Empty(failures);
    }

    // A derogation names a pair of colors that an offered theme lays as a text the test checks: one that names anything
    // else would outlive the pair or the theme it was decided for.
    [Fact]
    public void Derogations_NameAPairOfColorsOfATextOfAnOfferedTheme()
    {
        Assert.All(Derogations, derogation =>
        {
            var theme = Assert.Single(ThemeCatalog.Offered, theme => theme.Key == derogation.Key);
            var colors = ColorsOf(theme);
            Assert.All(derogation.Value, derogated => Assert.Contains(Pairs, pair =>
                pair.Minimum == Text && Same(colors[pair.Foreground], derogated.Foreground) && Same(colors[pair.Background], derogated.Background)));
        });
    }

    private static bool IsDerogated(Theme theme, Dictionary<string, string> colors, (string Foreground, string Background, double Minimum) pair) =>
        Derogations.GetValueOrDefault(theme.Key, []).Any(derogated =>
            Same(colors[pair.Foreground], derogated.Foreground) && Same(colors[pair.Background], derogated.Background));

    private static bool Same(string color, string other) => string.Equals(color, other, StringComparison.OrdinalIgnoreCase);

    [Theory]
    [MemberData(nameof(OfferedThemes))]
    public void Placeholder_StandsApartFromTheText(string themeKey, string cover)
    {
        var theme = ThemeCatalog.Offered.Single(theme => theme.Key == themeKey);
        var colors = ColorsOf(theme, theme.PaintedByTheDay ? DayPalette.Of(Covers[cover]) : null);

        var failures = PlaceholderPairs
            .Select(pair => (pair, ratio: ContrastRatio(colors[pair.Placeholder], colors[pair.Text])))
            .Where(result => result.ratio < PlaceholderApart)
            .Select(result => $"{result.pair.Placeholder} against {result.pair.Text}: {result.ratio:0.00}:1 < {PlaceholderApart}:1");

        Assert.Empty(failures);
    }

    [Theory]
    [MemberData(nameof(OfferedThemes))]
    public void MutedText_IsAttenuatedFromTheText(string themeKey, string cover)
    {
        var theme = ThemeCatalog.Offered.Single(theme => theme.Key == themeKey);
        var colors = ColorsOf(theme, theme.PaintedByTheDay ? DayPalette.Of(Covers[cover]) : null);

        var ratio = ContrastRatio(colors["text-muted"], colors["text"]);

        Assert.True(ratio >= MutedApart, $"text-muted against text: {ratio:0.00}:1 < {MutedApart}:1");
    }

    [Theory]
    [MemberData(nameof(OfferedThemes))]
    public void Possession_StandsApartFromTheChipsBesideIt(string themeKey, string cover)
    {
        var theme = ThemeCatalog.Offered.Single(theme => theme.Key == themeKey);
        var colors = ColorsOf(theme, theme.PaintedByTheDay ? DayPalette.Of(Covers[cover]) : null);

        var failures = ChipsBesideThePossession
            .Select(chip => (chip, difference: ColorDifference(colors["possession"], colors[chip])))
            .Where(result => result.difference < ChipsApart)
            .Select(result => $"possession against {result.chip}: ΔE {result.difference:0.0} < {ChipsApart}");

        Assert.Empty(failures);
    }

    // Its frame, or, for a theme whose notice has none to see, its fill, tells a notice from the block it lies in.
    [Theory]
    [MemberData(nameof(OfferedThemes))]
    public void Notice_IsToldFromItsBlock(string themeKey, string cover)
    {
        var theme = ThemeCatalog.Offered.Single(theme => theme.Key == themeKey);
        var colors = ColorsOf(theme, theme.PaintedByTheDay ? DayPalette.Of(Covers[cover]) : null);

        if (Same(colors["notice-border"], colors["notice"]))
        {
            var difference = ColorDifference(colors["notice"], colors["surface"]);
            Assert.True(difference >= FillApart, $"notice against surface: ΔE {difference:0.0} < {FillApart}");
        }
        else
        {
            var ratio = ContrastRatio(colors["notice-border"], colors["notice"]);
            Assert.True(ratio >= NonText, $"notice-border on notice: {ratio:0.00}:1 < {NonText}:1");
        }
    }

    // The base theme is never presented on its own (visuel/charte-graphique/theme-de-base.md): its contracts are checked for
    // what each offered theme inherits from them, a value for every color it does not redefine.
    [Fact]
    public void BaseTheme_GivesAValueToEveryColorOfThePairs()
    {
        var colors = ColorsOf(theme: null);

        Assert.All(Pairs.Concat(FooterPairs).SelectMany(pair => new[] { pair.Foreground, pair.Background }), name => Assert.True(colors.ContainsKey(name), name));
    }

    [Fact]
    public void ContrastRatio_IsTheOneOfWcag()
    {
        Assert.Equal(21, ContrastRatio("#000000", "#FFFFFF"), 2);
        Assert.Equal(4.54, ContrastRatio("#767676", "#FFFFFF"), 2);
    }

    // The values of CIELAB for sRGB (e.g. those of Bruce Lindbloom's calculator, D65): white 100, 0, 0; pure red 53.24,
    // 80.09, 67.20.
    [Fact]
    public void ColorDifference_IsTheOneOfCie76()
    {
        Assert.Equal(100, ColorDifference("#000000", "#FFFFFF"), tolerance: 0.1);
        Assert.Equal(Math.Sqrt(Math.Pow(100 - 53.24, 2) + Math.Pow(80.09, 2) + Math.Pow(67.20, 2)), ColorDifference("#FFFFFF", "#FF0000"), tolerance: 0.1);
    }

    // The colours of the day, set by the page on its root element, are read by the declarations of the theme: overlaid on
    // them, they keep their own names (day-…). Without a theme, the contracts of the base theme alone.
    private static Dictionary<string, string> ColorsOf(Theme? theme, DayPalette? day = null)
    {
        var declarations = Declarations("base.css");
        if (theme is not null)
        {
            foreach (var (name, value) in Declarations(Path.GetFileName(theme.Stylesheet)))
                declarations[name] = value;
        }

        foreach (var (name, value) in day?.Properties ?? new Dictionary<string, string>())
            declarations[name] = value;

        return declarations
            .Where(declaration => declaration.Key.StartsWith("color-", StringComparison.Ordinal) || declaration.Key.StartsWith("day-", StringComparison.Ordinal))
            .ToDictionary(
                declaration => declaration.Key.StartsWith("color-", StringComparison.Ordinal) ? declaration.Key["color-".Length..] : declaration.Key,
                declaration => Resolve(declarations, declaration.Value));
    }

    // The first declaration of a property is its default value; a later one only adapts it to a wider screen.
    private static Dictionary<string, string> Declarations(string fileName) =>
        CustomProperty().Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "themes", fileName)))
            .GroupBy(match => match.Groups["name"].Value)
            .ToDictionary(group => group.Key, group => group.First().Groups["value"].Value.Trim());

    private static string Resolve(Dictionary<string, string> declarations, string value) =>
        VarReference().Match(value) is { Success: true } reference ? Resolve(declarations, declarations[reference.Groups["name"].Value]) : value;

    private static double ContrastRatio(string first, string second)
    {
        var (lighter, darker) = (Luminance(first), Luminance(second)) is var (a, b) && a > b ? (a, b) : (b, a);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(string hex) => 0.2126 * Linear(hex, 1) + 0.7152 * Linear(hex, 3) + 0.0722 * Linear(hex, 5);

    // The euclidean distance of two colours in CIELAB (CIE76), under the white point D65 of sRGB.
    private static double ColorDifference(string first, string second)
    {
        var (l1, a1, b1) = Lab(first);
        var (l2, a2, b2) = Lab(second);
        return Math.Sqrt(Math.Pow(l1 - l2, 2) + Math.Pow(a1 - a2, 2) + Math.Pow(b1 - b2, 2));
    }

    private static (double L, double A, double B) Lab(string hex)
    {
        var (r, g, b) = (Linear(hex, 1), Linear(hex, 3), Linear(hex, 5));
        var x = Pivot((0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047);
        var y = Pivot(0.2126 * r + 0.7152 * g + 0.0722 * b);
        var z = Pivot((0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883);
        return (116 * y - 16, 500 * (x - y), 200 * (y - z));

        static double Pivot(double t) => t > 216d / 24389 ? Math.Cbrt(t) : (24389d / 27 * t + 16) / 116;
    }

    // A channel of an sRGB colour, linearized.
    private static double Linear(string hex, int start)
    {
        var value = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    [GeneratedRegex(@"--(?<name>[a-z0-9-]+)\s*:\s*(?<value>[^;]+);")]
    private static partial Regex CustomProperty();

    [GeneratedRegex(@"^var\(--(?<name>[a-z0-9-]+)\)$")]
    private static partial Regex VarReference();
}
