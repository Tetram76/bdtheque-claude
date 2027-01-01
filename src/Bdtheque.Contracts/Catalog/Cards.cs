using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;

namespace Bdtheque.Contracts.Catalog;

/// <summary>
/// An album as a card, illustrated by its cover: in the record of a series, the bibliography of an author
/// and the works of a genre or of a universe.
/// </summary>
/// <param name="Cover">
/// That of the album (fonctionnel/regles-metier/couverture-d-un-album.md), among all its editions, owned or not.
/// </param>
/// <param name="State">
/// Where the album stands with regard to the collection (fonctionnel/regles-metier/appartenance-a-la-collection.md), computed
/// as in every list and record: the card presents it, without computing it.
/// </param>
public sealed record AlbumCard(AlbumSummary Album, AlbumRating? Rating, AlbumCover Cover, AlbumCollectionState State);

/// <summary>
/// What represents an edition, or an album by one of its editions: a visual of the edition, or, without cover, the generic
/// visual standing in for it (fonctionnel/regles-metier/visuel-par-defaut.md).
/// </summary>
/// <param name="VisualId">
/// The visual, whose media <c>api</c> serves (<see cref="VisualMediaRoutes"/>); <c>null</c> for the generic visual.
/// </param>
/// <param name="Palette">
/// The colours drawn from the visual, e.g. for the spine of the album shown as a book; <c>null</c> for the generic visual.
/// </param>
/// <param name="IsLandscapeGeneric">
/// Whether the generic visual has the shape of a horizontal cover, that of an edition à l'italienne, rather than that of an
/// upright one; <c>false</c> with a visual, which keeps its own proportions.
/// </param>
public sealed record AlbumCover(Guid? VisualId, CoverPalette? Palette, bool IsLandscapeGeneric = false);

/// <summary>
/// The three colours drawn from a cover (visuel/dashboard/la-couverture-du-jour.md), each in the hexadecimal notation
/// of CSS, <c>#RRGGBB</c>. Legibility of a text set on them is up to the theme that paints them.
/// </summary>
/// <param name="Dominant">The colour that most stands out on the cover.</param>
/// <param name="Deep">A deep version of <paramref name="Dominant"/>, on which white text is legible.</param>
/// <param name="Accent">A colour of the cover that sets itself apart from <paramref name="Dominant"/>.</param>
public sealed record CoverPalette(string Dominant, string Deep, string Accent);

/// <summary>
/// What represents a series: the number of its albums, and the covers of its first volumes, whether the
/// list presents them or not (e.g. a series an author is credited on itself only).
/// </summary>
/// <param name="AlbumCount">Every album of the series, omnibuses and special issues included.</param>
/// <param name="FirstVolumeCovers">
/// Those of its first <see cref="SeriesOverview.FirstVolumeCount"/> regular volumes at most — neither
/// omnibus nor special issue —, in the order of the series
/// (fonctionnel/regles-metier/ordre-des-albums-dans-une-serie.md), the generic visual for a volume without cover:
/// fewer for a series of fewer volumes, which nothing completes (visuel/fiche-serie/).
/// </param>
public sealed record SeriesOverview(int AlbumCount, IReadOnlyList<AlbumCover> FirstVolumeCovers)
{
    /// <summary>How many first volumes represent a series at most, in its pile of covers (visuel/fiche-serie/).</summary>
    public const int FirstVolumeCount = 3;
}
