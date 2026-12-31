namespace Bdtheque.Frontend.Theming;

/// <summary>
/// The themes the application offers, among which the theme of a visit is drawn. The base theme is not one of them: it
/// only gives its contracts to every theme (visuel/charte-graphique/theme-de-base.md), its stylesheet,
/// <c>themes/base.css</c>, being loaded under each of them.
/// </summary>
public static class ThemeCatalog
{
    /// <summary>« La planche encrée », a page of comic (visuel/dashboard/la-planche-encree.md).</summary>
    public static readonly Theme Planche = new("planche", "themes/planche.css", "themes/planche.js", "fonts/delius/delius-latin-400-normal.woff2");

    /// <summary>« La gazette », the front page of a newspaper (visuel/dashboard/la-gazette.md).</summary>
    public static readonly Theme Gazette = new("gazette", "themes/gazette.css", Script: null, "fonts/dm-sans/dm-sans-latin-wght-normal.woff2");

    /// <summary>
    /// « La couverture du jour », whose colours are those of the cover of the edition in the spotlight
    /// (visuel/dashboard/la-couverture-du-jour.md).
    /// </summary>
    public static readonly Theme Couverture = new(
        "couverture", "themes/couverture.css", Script: null, "fonts/inter-tight/inter-tight-latin-wght-normal.woff2", PaintedByTheDay: true);

    /// <summary>« Le sommaire de magazine », the cover and the contents of a magazine (visuel/dashboard/le-sommaire-de-magazine.md).</summary>
    public static readonly Theme Magazine = new("magazine", "themes/magazine.css", Script: null, "fonts/libre-franklin/libre-franklin-latin-wght-normal.woff2");

    /// <summary>« Le festival en métro », a festival of comics served by a metro line (visuel/dashboard/le-festival-en-metro.md).</summary>
    public static readonly Theme Festival = new(
        "festival", "themes/festival.css", Script: null, "fonts/bricolage-grotesque/bricolage-grotesque-latin-wght-normal.woff2");

    /// <summary>« Le fanzine en risographie », a fanzine printed in risography (visuel/dashboard/le-fanzine-en-risographie.md).</summary>
    public static readonly Theme Fanzine = new("fanzine", "themes/fanzine.css", "themes/fanzine.js", "fonts/space-grotesk/space-grotesk-latin-wght-normal.woff2");

    /// <summary>« La vitrine de librairie », a bookshop of comics, its front and its shelves (visuel/dashboard/la-vitrine-de-librairie.md).</summary>
    public static readonly Theme Librairie = new("librairie", "themes/librairie.css", Script: null, "fonts/karla/karla-latin-wght-normal.woff2");

    /// <summary>« L'album de vignettes », an album of stickers to collect, page by page (visuel/dashboard/l-album-de-vignettes.md).</summary>
    public static readonly Theme Vignettes = new("vignettes", "themes/vignettes.css", Script: null, "fonts/nunito/nunito-latin-wght-normal.woff2");

    /// <summary>The themes offered. The reference captures of the screens are taken in each of them.</summary>
    public static readonly IReadOnlyList<Theme> Offered = [Planche, Gazette, Couverture, Magazine, Festival, Fanzine, Librairie, Vignettes];
}
