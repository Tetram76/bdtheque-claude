using Bdtheque.Contracts.Catalog;

namespace Bdtheque.Contracts.Admin;

// The move of an edition to another album, outside any merge (fonctionnel/regles-metier/deplacement-d-une-edition.md): what its
// confirmation says, and what it sends back.

/// <summary>The move of an edition to an album, as its confirmation presents it.</summary>
/// <param name="Edition">The edition moved.</param>
/// <param name="IsTargeted">Whether the edition is targeted by a purchase intent, which moves with it.</param>
/// <param name="From">The album of the edition, which stays as it is.</param>
/// <param name="FromVersion">The version of <paramref name="From"/>, which the move sends back.</param>
/// <param name="To">The album of destination.</param>
/// <param name="ToVersion">The version of <paramref name="To"/>, which the move sends back.</param>
/// <param name="WithdrawsPurchaseIntent">Whether the intent on the whole album of destination is withdrawn by the move.</param>
/// <param name="LeavesCollection">Whether <paramref name="From"/> leaves the collection, the edition being its last owned one.</param>
public sealed record EditionMovePreview(
    EditionSummary Edition,
    bool IsTargeted,
    AlbumSummary From,
    uint FromVersion,
    AlbumSummary To,
    uint ToVersion,
    bool WithdrawsPurchaseIntent,
    bool LeavesCollection);

/// <summary>The move of an edition to <paramref name="To"/>, both albums at the versions the confirmation presented.</summary>
public sealed record EditionMoveRequest(uint FromVersion, Guid To, uint ToVersion);
