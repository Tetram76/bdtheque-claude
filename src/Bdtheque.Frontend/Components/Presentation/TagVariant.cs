namespace Bdtheque.Frontend.Components.Presentation;

/// <summary>
/// The looks of a <see cref="Tag"/>. Possession and dashed say at first glance whether what it marks is there or only expected
/// (e.g. « Possédé », against « Catalogué » or « Intention », dashed, visuel/liste-albums/contenu.md);
/// accent and outlined tell apart what a purchase intent targets, the whole album or one edition
/// (visuel/listes/liste-par-liste.md).
/// </summary>
public enum TagVariant
{
    /// <summary>The ordinary tag: an active filter, a record an entry form cites.</summary>
    Filled,
    Dashed,

    /// <summary>
    /// Filled with the color of the possession, that of the ordinary tag unless the theme gives it its own: an album of the
    /// collection, a series complete, and nothing else (choix-implementation/socle/composants-et-contrastes-des-themes.md).
    /// </summary>
    Possession,

    /// <summary>Filled with the accent of the theme.</summary>
    Accent,

    /// <summary>Framed by a solid border of the color of the text, without fill.</summary>
    Outlined,

    /// <summary>Framed and written in the color of the deletions of the theme: a record deleted (the change log).</summary>
    Deletion,

    /// <summary>Dashed, muted and struck through: a record removed from a list of an entry form, until the saving.</summary>
    Removed,

    /// <summary>
    /// The filled tag, paler: a genre or a universe a record displays through another (its series), similar to those of its own
    /// without being identical (visuel/charte-graphique/convivialite-et-efficacite.md).
    /// </summary>
    Inherited,
}
