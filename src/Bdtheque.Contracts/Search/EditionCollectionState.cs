using System.Text.Json.Serialization;

namespace Bdtheque.Contracts.Search;

/// <summary>
/// Where an edition stands with regard to the collection, as the advanced search queries it
/// (fonctionnel/regles-metier/appartenance-a-la-collection.md): owned, or targeted by a purchase intent, never only
/// catalogued. Its members are named as those of <see cref="Admin.AlbumCollectionState"/>, for the states to be
/// named the same wherever the possession is presented.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EditionCollectionState>))]
public enum EditionCollectionState
{
    /// <summary>Owned: its acquisition is known.</summary>
    InCollection = 0,

    /// <summary>Targeted by a purchase intent, not acquired yet.</summary>
    PurchaseIntent = 1,
}
