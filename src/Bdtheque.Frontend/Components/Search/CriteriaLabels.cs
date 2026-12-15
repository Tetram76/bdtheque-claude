using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Formatting;

namespace Bdtheque.Frontend.Components.Search;

/// <summary>
/// The labels of the records the criteria designate, by their identifiers, which are all the criteria carry: those of the address,
/// read from the API in the format of the settings, then those chosen on the screen, presented as the choice proposed them.
/// </summary>
public sealed class CriteriaLabels(RecordLabels records)
{
    private readonly Dictionary<Guid, string> _labels = [];

    /// <summary>The label of a record; its identifier while it has none.</summary>
    public string Of(Guid record) => _labels.GetValueOrDefault(record) ?? record.ToString();

    /// <summary>Whether a record has a label: one that no longer exists has none from the API.</summary>
    public bool Knows(Guid record) => _labels.ContainsKey(record);

    public void Set(Guid record, string label) => _labels[record] = label;

    /// <summary>
    /// A record chosen, labelled as the address presents it: an album in the format of the settings, its series beside it, as the
    /// choice proposed it; a collection with its publisher.
    /// </summary>
    public void Designate(RecordOption option, EntityKind entity) =>
        _labels[option.Id] = entity == EntityKind.PublisherCollection && option.Detail is { } publisher
            // The format of an album is not that of a collection, labelled the same way whatever it is.
            ? records.Record(new Contracts.Admin.PublisherCollectionLabel(option.Label, publisher), AlbumLabelFormat.TitleSeriesVolume)
            : option.Label;
}
