namespace Bdtheque.Frontend.Navigation;

/// <summary>
/// The dialog of the move of an edition to another album (fonctionnel/regles-metier/deplacement-d-une-edition.md), which the address
/// of the page it is opened from carries, the list of the editions or the page of the editions and purchase intents of an album, both
/// rendered statically: the edition, the search of the album of destination, then the album chosen, whose move the dialog confirms.
/// </summary>
/// <param name="Edition">The edition moved, owned or targeted by an intent.</param>
/// <param name="Text">The search of the album of destination; none before any search.</param>
/// <param name="To">The album of destination chosen, whose move the dialog confirms; none while it is being chosen.</param>
public sealed record EditionMove(Guid Edition, string? Text = null, Guid? To = null)
{
    internal const string EditionName = "move";
    internal const string TextName = "moveQ";
    internal const string ToName = "moveTo";

    /// <summary>
    /// The dialog read from the values of an address, if its edition is one; the address reads its values, a blank search being
    /// none.
    /// </summary>
    public static EditionMove? Of(Guid? edition, string? text, Guid? to) => edition is { } id ? new EditionMove(id, text, to) : null;

    /// <summary>The parameters of the address of the page with the dialog, in a fixed order.</summary>
    public IReadOnlyList<(string Name, string Value)> Parameters() =>
    [
        (EditionName, Edition.ToString()),
        .. Text is { } text ? [(TextName, text)] : Array.Empty<(string, string)>(),
        .. To is { } to ? [(ToName, to.ToString())] : Array.Empty<(string, string)>(),
    ];

    /// <summary>
    /// The parameters of the action the opening of the dialog records for the audience measurement (fonctionnel/mesure-audience.md,
    /// Fonctions suivies): the edition, the search of the album, as that of the other record of a merge, and the album chosen once
    /// it is.
    /// </summary>
    public string AudienceParameters => string.Join('&', new[]
    {
        $"edition={Edition}",
        Text is { } text ? $"q={Uri.EscapeDataString(text)}" : null,
        To is { } to ? $"album={to}" : null,
    }.OfType<string>());
}
