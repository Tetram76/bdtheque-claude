using System.Globalization;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Components.Merge;

/// <summary>
/// The texts every merge shares (visuel/fusion/fusion-de-deux-fiches.md), written once, so that they cannot diverge from one type
/// of records to another: what is linked to each record in its head, what is left to choose, the saved searches that pass to the
/// record, and the confirmation, in the future, the confirmation preceding what it says.
/// </summary>
public sealed class MergeTexts(IStringLocalizer<MergeTexts> localizer, Citation citation)
{
    /// <summary>
    /// The head of a merged record (visuel/fusion/fusion-de-deux-fiches.md): its name, what is attached to it, as its list says it
    /// (« 12 séries · 48 albums »), and its last modification; the saved searches designating it are no records attached to it,
    /// said with what passes to the record only.
    /// </summary>
    /// <param name="attached">Each type of records linked to it, with their number, in the order of the entity types.</param>
    /// <param name="format">What the page says of them, when more than their numbers (« crédité sur {0} » for an author).</param>
    public MergeRecordHead Head(string name, IEnumerable<(EntityKind Kind, int Count)> attached, DateTimeOffset modifiedAt, string? format = null)
    {
        var counts = attached.Where(a => a.Count > 0 && a.Kind != EntityKind.SavedSearch).Select(a => Count(a.Kind, a.Count)).ToList();
        if (counts.Count == 0)
            return new MergeRecordHead(name, null, modifiedAt);
        var joined = string.Join(" · ", counts);
        return new MergeRecordHead(name, format is null ? joined : string.Format(CultureInfo.CurrentCulture, format, joined), modifiedAt);
    }

    /// <summary>What a type of linked records counts for one of the two merged records (<see cref="Head"/>).</summary>
    public static IEnumerable<(EntityKind Kind, int Count)> Of(IEnumerable<MergeLinkCount> links, MergeSide side) =>
        links.Select(l => (l.Kind, side == MergeSide.First ? l.First : l.Second));

    /// <summary>« 12 séries », « 1 recherche enregistrée ».</summary>
    public string Count(EntityKind kind, int count) =>
        count == 1 ? localizer[$"Count.One.{kind}"].Value : localizer[$"Count.Other.{kind}", count].Value;

    /// <summary>« 2 données restent à choisir », « Tout est choisi ».</summary>
    public string PendingText(int pending) => pending switch
    {
        0 => localizer["Pending.None"].Value,
        1 => localizer["Pending.One"].Value,
        _ => localizer["Pending.Other", pending].Value,
    };

    /// <summary>« 2 à choisir », on a smartphone.</summary>
    public string PendingShortText(int pending) => pending == 0 ? localizer["Pending.None"].Value : localizer["Pending.Short", pending].Value;

    /// <summary>« La fusion est définitive. », which opens the confirmation as it opens that of a deletion.</summary>
    public string Definitive => localizer["Definitive"].Value;

    /// <summary>« Les deux fiches n'en feront plus qu'une : « Gotlib ». », the name cited (fonctionnel/presentation/noms-cites-dans-un-message.md).</summary>
    public string OneRecord(string name) => localizer["OneRecord", citation.Of(name)].Value;

    /// <summary>« Fusionner définitivement ».</summary>
    public string ConfirmLabel => localizer["Confirm"].Value;

    /// <summary>
    /// What the merged record will be linked to, in the order of the entity types (« les 2 séries et les 26 albums des deux
    /// fiches », « les 3 séries, les 2 collections et l'édition des deux fiches »), none when nothing is linked to either record;
    /// the saved searches, which designate the record rather than being linked to it, are said apart (<see cref="Designating"/>).
    /// </summary>
    public string? Linked(IEnumerable<MergeLinkCount> links)
    {
        var parts = links.Where(l => l.Total > 0 && l.Kind != EntityKind.SavedSearch)
            .Select(l => l.Total == 1 ? localizer[$"Linked.One.{l.Kind}"].Value : localizer[$"Linked.Other.{l.Kind}", l.Total].Value)
            .ToList();
        return parts.Count == 0 ? null : localizer["Linked", Enumerate(parts)].Value;
    }

    /// <summary>
    /// « Les 3 recherches enregistrées des deux fiches désigneront « Gotlib ». », after what the record will be linked to, the saved
    /// searches coming last in the order of the entity types; none when no saved search designates either record.
    /// </summary>
    public string? Designating(IEnumerable<MergeLinkCount> links, string kept) =>
        links.FirstOrDefault(l => l.Kind == EntityKind.SavedSearch)?.Total switch
        {
            null or 0 => null,
            1 => localizer["Designating.One", citation.Of(kept)].Value,
            var total => localizer["Designating.Other", total, citation.Of(kept)].Value,
        };

    /// <summary>« a », « a et b », « a, b et c ».</summary>
    public string Enumerate(IReadOnlyList<string> parts) => parts.Count switch
    {
        0 => "",
        1 => parts[0],
        _ => localizer["Last", string.Join(localizer["Comma"].Value, parts.Take(parts.Count - 1)), parts[^1]].Value,
    };

    /// <summary>
    /// The elements of a list the merge discards, which the confirmation says it will delete (visuel/fusion/fusion-de-deux-fiches.md):
    /// a line per type, in the order of the entity types, and per record that held them, the first one first
    /// (« 1 contribution : « Albert Uderzo » (Dessin), de « Astérix » », « 2 genres : « Humour » et « Aventure », de « Asterix » »),
    /// each title or name cited (fonctionnel/presentation/noms-cites-dans-un-message.md).
    /// </summary>
    /// <param name="discarded">
    /// Each element discarded: its type (a genre, a universe or a contribution), the record that held it, its name, already cited
    /// (« « Humour » », « « Albert Uderzo » (Dessin) »).
    /// </param>
    /// <param name="recordName">The name of a merged record, which this cites.</param>
    public IEnumerable<string> Discarded(IEnumerable<(EntityKind Kind, MergeSide Holder, string Name)> discarded, Func<MergeSide, string> recordName) =>
        discarded
            .GroupBy(d => (d.Kind, d.Holder))
            .OrderBy(g => EntityKindOrder.Of(g.Key.Kind)).ThenBy(g => g.Key.Holder)
            .Select(g => DiscardedOfARecord(g.Key.Kind, [.. g.Select(d => d.Name)], recordName(g.Key.Holder)));

    private string DiscardedOfARecord(EntityKind kind, IReadOnlyList<string> names, string record)
    {
        var listed = Enumerate(names);
        return names.Count == 1
            ? localizer[$"Discarded.One.{kind}", listed, citation.Of(record)].Value
            : localizer[$"Discarded.Other.{kind}", names.Count, listed, citation.Of(record)].Value;
    }

    /// <summary>Whether a type of records is named by the texts of the merge (a test pins every type a merge links).</summary>
    public bool Names(EntityKind kind) =>
        !localizer[$"Count.One.{kind}"].ResourceNotFound && !localizer[$"Count.Other.{kind}"].ResourceNotFound
        && (kind == EntityKind.SavedSearch || !localizer[$"Linked.One.{kind}"].ResourceNotFound);
}
