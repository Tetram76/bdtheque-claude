using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Formatting;
using Bdtheque.Frontend.Lists;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Components.Lists;

/// <summary>
/// An album of the list of the albums of the administration, as a row and the dialogs that choose another album present it: the
/// merge of two albums (visuel/liste-albums/contenu.md, fusion) and the move of an edition
/// (fonctionnel/regles-metier/deplacement-d-une-edition.md), which choose it the same way.
/// </summary>
public sealed class AlbumCandidates(IStringLocalizer<AlbumCandidates> texts, RecordLabels labels, DisplayFormatter format)
{
    /// <summary>
    /// « 2 éditions · 1 intention »: an intent is never one of the editions (fonctionnel/regles-metier/intention-d-acquisition.md); a
    /// zero says nothing, and is left out beside the other number (« 1 intention »).
    /// </summary>
    public string Editions(AlbumAdminListItem row) =>
        ListCounts.Join(Counted("Editions", row.EditionCount), Counted("Intents", row.PurchaseIntentCount)) ?? texts["Editions.None"];

    /// <summary>The album as a dialog proposes it: its label, then its authors, its first publication and its editions.</summary>
    public MergeDialog.MergeCandidate Of(AlbumAdminListItem row, AlbumLabelFormat labelFormat) => new(
        row.Album.Id,
        labels.Album(row.Album, labelFormat),
        string.Join(" · ", new[]
        {
            RecordSearch.AuthorNames(row.Authors) is { Length: > 0 } authors ? authors : null,
            row.FirstPublicationYear is { } year ? format.PartialDate(year, row.FirstPublicationMonth) : null,
            Editions(row),
        }.OfType<string>()));

    private string? Counted(string name, int count) => count switch
    {
        0 => null,
        1 => texts[$"{name}.One"].Value,
        _ => texts[$"{name}.Other", format.Number(count)].Value,
    };
}
