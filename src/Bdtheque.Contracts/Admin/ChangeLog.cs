using System.Text.Json.Serialization;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Contracts.Admin;

/// <summary>
/// An entry of the change log (modele-metier/entree-du-journal-des-modifications.md). It carries
/// data, never a text: the client builds the message in the display culture in force when it presents
/// it (fonctionnel/presentation/langue-et-culture-d-affichage.md), and always the same message for the same entry.
/// </summary>
/// <param name="Date">Date of the write.</param>
/// <param name="RecordId">Identifier of the record written, kept after its deletion.</param>
/// <param name="ParentId">
/// The record under which the page of this one is addressed: the album of an edition or of a purchase intent, the publisher of
/// a collection (visuel/administration/contenu.md, Dernières modifications). Read with the entry, for a record that still
/// exists; <c>null</c> for any other record.
/// </param>
/// <param name="RecordExists">
/// Whether the record still exists, that is has not been deleted since: only then does its entry lead to its entry form, or to the
/// consultation (visuel/journal/journal-des-modifications.md, Menu d'une entrée).
/// </param>
/// <param name="Label">What the label of the record was built from at the time of the write.</param>
/// <param name="Changes">For a modification only: each attribute changed.</param>
public sealed record ChangeLogEntryItem(
    Guid Id,
    DateTimeOffset Date,
    RecordType RecordType,
    Guid RecordId,
    Guid? ParentId,
    bool RecordExists,
    RecordLabel Label,
    ChangeLogOperation Operation,
    IReadOnlyList<ChangeLogChange> Changes);

/// <summary>
/// A page of the change log under its criteria (visuel/journal/journal-des-modifications.md).
/// </summary>
/// <param name="WholeCount">The number of entries of the whole change log, whatever its criteria: the total of its title.</param>
/// <param name="Record">
/// The record the change log is filtered on, by its latest entry, which the tag of its filter names; <c>null</c> without that
/// filter, or for a record no entry knows.
/// </param>
public sealed record ChangeLogList(Page<ChangeLogEntryItem> Entries, int WholeCount, ChangeLogRecord? Record);

/// <summary>A record, by its type and what its label was built from at its latest entry.</summary>
public sealed record ChangeLogRecord(RecordType RecordType, RecordLabel Label);

/// <summary>
/// One attribute changed by a modification: an element added (genre, contribution, visual…) has no
/// value before, an element removed none after.
/// </summary>
public sealed record ChangeLogChange(ChangeLogAttribute Attribute, ChangeLogValue? Before, ChangeLogValue? After);

/// <summary>A value of an attribute, as recorded in the record.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TextValue), "text")]
[JsonDerivedType(typeof(NumberValue), "number")]
[JsonDerivedType(typeof(FlagValue), "flag")]
[JsonDerivedType(typeof(DateValue), "date")]
[JsonDerivedType(typeof(PartialDateValue), "partialDate")]
[JsonDerivedType(typeof(AmountValue), "amount")]
[JsonDerivedType(typeof(EnumValue), "enum")]
[JsonDerivedType(typeof(ReferenceValue), "reference")]
[JsonDerivedType(typeof(ContributionValue), "contribution")]
[JsonDerivedType(typeof(VisualValue), "visual")]
[JsonDerivedType(typeof(SearchCriteriaValue), "searchCriteria")]
[JsonDerivedType(typeof(SearchVariablesValue), "searchVariables")]
public abstract record ChangeLogValue;

public sealed record TextValue(string Value) : ChangeLogValue;

public sealed record NumberValue(int Value) : ChangeLogValue;

public sealed record FlagValue(bool Value) : ChangeLogValue;

public sealed record DateValue(DateOnly Value) : ChangeLogValue;

/// <summary>A date known at year, or year and month, granularity.</summary>
public sealed record PartialDateValue(int Year, int? Month) : ChangeLogValue;

/// <summary>An amount in its own currency (ISO 4217 code, or <c>QZF</c> for the old franc).</summary>
public sealed record AmountValue(decimal Amount, string Currency) : ChangeLogValue;

/// <summary>A member of one of the enumerations of the contracts.</summary>
/// <param name="Type">Name of the enumeration, e.g. <c>BindingType</c>.</param>
/// <param name="Member">Name of the member, e.g. <c>Hardcover</c>.</param>
public sealed record EnumValue(string Type, string Member) : ChangeLogValue;

/// <summary>Another record (e.g. the series of an album), with what its label was built from.</summary>
public sealed record ReferenceValue(Guid Id, RecordLabel Label) : ChangeLogValue;

/// <summary>A role credited to an author on an album or a series.</summary>
public sealed record ContributionValue(Guid AuthorId, AuthorLabel Author, ContributionRole Role) : ChangeLogValue;

/// <summary>A visual of an edition, with its rank among the visuals of its type.</summary>
public sealed record VisualValue(Guid Id, VisualType Type, int DisplayOrder) : ChangeLogValue;

/// <summary>The criteria of a saved search.</summary>
public sealed record SearchCriteriaValue(SearchCondition Criteria) : ChangeLogValue;

/// <summary>The variable conditions of a saved search, each by its JSON pointer (RFC 6901) into the criteria.</summary>
public sealed record SearchVariablesValue(IReadOnlyList<string> Variables) : ChangeLogValue;

/// <summary>What the label of a record was built from at the time of the write.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(AlbumLabel), "album")]
[JsonDerivedType(typeof(EditionLabel), "edition")]
[JsonDerivedType(typeof(PurchaseIntentLabel), "purchaseIntent")]
[JsonDerivedType(typeof(AuthorLabel), "author")]
[JsonDerivedType(typeof(PublisherCollectionLabel), "publisherCollection")]
[JsonDerivedType(typeof(NameLabel), "name")]
[JsonDerivedType(typeof(ApplicationSettingsLabel), "applicationSettings")]
public abstract record RecordLabel;

/// <summary>What the label of an album is built from (fonctionnel/presentation/libelle-d-un-album.md).</summary>
public sealed record AlbumLabel(
    string? Title,
    string? SeriesTitle,
    AlbumType Type,
    bool IsSpecialIssue,
    int? VolumeNumber,
    int? StartVolumeNumber,
    int? EndVolumeNumber) : RecordLabel;

/// <summary>What the label of an edition is built from (fonctionnel/presentation/libelle-d-une-edition.md), with the label of its album.</summary>
public sealed record EditionLabel(
    AlbumLabel Album,
    string PublisherName,
    string? PublisherCollectionName,
    int? PublicationYear,
    string? Isbn) : RecordLabel;

/// <summary>The target of a purchase intent: its album as a whole, or one of its editions.</summary>
public sealed record PurchaseIntentLabel(AlbumLabel? Album, EditionLabel? Edition) : RecordLabel;

/// <summary>What the main identifier of an author is built from
/// (fonctionnel/presentation/tri-et-navigation-par-initiale.md#artistes).</summary>
public sealed record AuthorLabel(string? LastName, string? FirstName, string? Pseudonym) : RecordLabel;

/// <summary>A publisher collection, with its publisher.</summary>
public sealed record PublisherCollectionLabel(string Name, string PublisherName) : RecordLabel;

/// <summary>A record labelled by its name alone: series, publisher, genre, universe.</summary>
public sealed record NameLabel(string Name) : RecordLabel;

/// <summary>The single setting of the application, which its type of record suffices to label.</summary>
public sealed record ApplicationSettingsLabel : RecordLabel;
