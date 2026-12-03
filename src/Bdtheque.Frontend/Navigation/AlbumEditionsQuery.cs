using Bdtheque.Frontend.Audience;
using Microsoft.AspNetCore.WebUtilities;

namespace Bdtheque.Frontend.Navigation;

/// <summary>
/// The dialog of the page of the editions and purchase intents of an album (visuel/editions-album/contenu.md) its address
/// carries, the page being rendered statically like the lists of the administration (choix-implementation/socle/frontend/listes-de-l-administration.md):
/// the deletion of an edition, the removal of an intent, the conversion of an intent on an edition into one on the whole
/// album, which deletes the edition, or the move of an edition, owned or targeted, to another album (<see cref="EditionMove"/>).
/// Each link of a row leads to the page with its dialog, and the closing of the dialog to the
/// page alone. A single dialog at a time. Back from the saving of an edition or of an intent opened from the page, its address
/// carries too the edition saved, which the page signals (visuel/editions-album/contenu.md, #715), as a list does
/// (<see cref="Lists.SavedRecordListQuery.WithSaved"/>), and which no link of the page carries.
/// </summary>
/// <param name="DeleteEdition">The edition whose deletion the dialog confirms.</param>
/// <param name="RemoveIntent">The intent whose removal the dialog confirms.</param>
/// <param name="IntentToAlbum">The intent on an edition whose conversion into an intent on the whole album the dialog confirms.</param>
/// <param name="Move">The move of an edition to another album, the edition of an intent included.</param>
public sealed record AlbumEditionsQuery(Guid? DeleteEdition = null, Guid? RemoveIntent = null, Guid? IntentToAlbum = null, EditionMove? Move = null)
{
    internal const string DeleteEditionName = "delete-edition";
    internal const string RemoveIntentName = "remove-intent";
    internal const string IntentToAlbumName = "intent-to-album";

    /// <summary>The edition, owned or targeted by an intent, just saved, whose entry form led back to the page.</summary>
    public Guid? Saved { get; init; }

    /// <summary>The page with the dialog of the deletion of an edition.</summary>
    public static AlbumEditionsQuery ForEditionDeletion(Guid edition) => new(DeleteEdition: edition);

    /// <summary>The page with the dialog of the removal of an intent.</summary>
    public static AlbumEditionsQuery ForIntentRemoval(Guid intent) => new(RemoveIntent: intent);

    /// <summary>The page with the dialog of the conversion of an intent on an edition into one on the whole album.</summary>
    public static AlbumEditionsQuery ForIntentToAlbum(Guid intent) => new(IntentToAlbum: intent);

    /// <summary>The page with the dialog of the move of an edition, owned or targeted by an intent, to another album.</summary>
    public static AlbumEditionsQuery ForEditionMove(EditionMove move) => new(Move: move);

    /// <summary>
    /// The dialog the address of the page carries (its query, with or without its <c>?</c>); what it cannot read, which only an
    /// address written by hand carries, is left out, and of several dialogs, only the first.
    /// </summary>
    public static AlbumEditionsQuery Parse(string query)
    {
        var values = QueryHelpers.ParseQuery(query);
        var saved = values.TryGetValue(Lists.SavedRecordListQuery.SavedName, out var savedValue) && Guid.TryParse(savedValue, out var savedId)
            ? savedId
            : (Guid?)null;
        return DialogOf(values) with { Saved = saved };
    }

    private static AlbumEditionsQuery DialogOf(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> values)
    {
        if (values.TryGetValue(DeleteEditionName, out var edition) && Guid.TryParse(edition, out var editionId))
            return ForEditionDeletion(editionId);
        if (values.TryGetValue(RemoveIntentName, out var intent) && Guid.TryParse(intent, out var intentId))
            return ForIntentRemoval(intentId);
        if (values.TryGetValue(IntentToAlbumName, out var converted) && Guid.TryParse(converted, out var convertedId))
            return ForIntentToAlbum(convertedId);
        // Read as the address of a list reads its values (ListQuery.Address): a blank value is none, a value is trimmed.
        string? Value(string name) => values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.ToString().Trim() : null;
        Guid? Id(string name) => Guid.TryParse(Value(name), out var id) ? id : null;
        if (EditionMove.Of(Id(EditionMove.EditionName), Value(EditionMove.TextName), Id(EditionMove.ToName)) is { } move)
            return ForEditionMove(move);
        return new AlbumEditionsQuery();
    }

    /// <summary>The address of the page of the album with this dialog.</summary>
    public string Href(Guid albumId) =>
        Parameters is { } parameters ? $"{AppPaths.AdminAlbumEditions(albumId)}?{parameters}" : AppPaths.AdminAlbumEditions(albumId);

    /// <summary>
    /// The action the request of this address records for the audience measurement (fonctionnel/mesure-audience.md, Fonctions
    /// suivies): the dialog opened, with what it is about as its parameters. None for the page alone.
    /// </summary>
    public (AudienceFunction Function, string Parameters)? Action(Guid albumId)
    {
        var function = this switch
        {
            { DeleteEdition: not null } => AudienceFunctions.AdminAlbumEditionsEditionDeletion,
            { RemoveIntent: not null } => AudienceFunctions.AdminAlbumEditionsIntentRemoval,
            { IntentToAlbum: not null } => AudienceFunctions.AdminAlbumEditionsIntentConversion,
            _ => null,
        };
        // The album of the page too, so that the same dialog on two albums reads as two parameters; that of the move, chosen, is
        // its destination.
        if (Move is { } move)
            return (AudienceFunctions.AdminAlbumEditionsEditionMove, $"from={albumId}&{move.AudienceParameters}");
        return function is null ? null : (function, $"album={albumId}&{Parameters}");
    }

    private string? Parameters => this switch
    {
        { DeleteEdition: { } edition } => $"{DeleteEditionName}={edition}",
        { RemoveIntent: { } intent } => $"{RemoveIntentName}={intent}",
        { IntentToAlbum: { } intent } => $"{IntentToAlbumName}={intent}",
        { Move: { } move } => string.Join('&', move.Parameters().Select(p => $"{p.Name}={Uri.EscapeDataString(p.Value)}")),
        _ => null,
    };
}
