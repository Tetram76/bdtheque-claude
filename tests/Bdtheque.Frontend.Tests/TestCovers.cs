using Bdtheque.Contracts.Catalog;

namespace Bdtheque.Frontend.Tests;

/// <summary>Covers for a test where their colours play no part.</summary>
internal static class TestCovers
{
    /// <summary>The colours of a blue cover, with a red accent.</summary>
    public static readonly CoverPalette Palette = new("#2F5BA8", "#14295A", "#D8342B");

    /// <summary>The generic visual of an upright edition without cover, or of an album without edition.</summary>
    public static readonly AlbumCover Generic = new(null, null);

    /// <summary>The generic visual of an edition à l'italienne without cover.</summary>
    public static readonly AlbumCover LandscapeGeneric = new(null, null, IsLandscapeGeneric: true);
}
