using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>A schema of the advanced search as the API describes it, reduced to a data of each type.</summary>
internal static class SearchSchemas
{
    // The comparisons of a number or a date to another data, of a text, and of an identity (a boolean, an enumeration, a record).
    private static readonly SearchComparison[] Ordered = [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo];
    private static readonly SearchComparison[] Texts = [Contains, DoesNotContain, StartsWith, EqualTo, NotEqualTo];
    private static readonly SearchComparison[] Identities = [Is, IsNot];

    public static readonly SearchFieldDescription Record = new("record", SearchDataType.Record, false, [Is, IsNot, IsOneOf, IsNoneOf], Identities, Record: EntityKind.Album);

    public static readonly SearchFieldDescription Title =
        new("title", SearchDataType.Text, true, [Contains, DoesNotContain, StartsWith, EqualTo, NotEqualTo, IsSet, IsNotSet], Texts);

    public static readonly SearchFieldDescription FirstPublication = new(
        "firstPublicationDate", SearchDataType.Date, true, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween, IsSet, IsNotSet],
        Ordered, DatePrecision: SearchDatePrecision.Month);

    public static readonly SearchFieldDescription Rating = new(
        "rating", SearchDataType.Enumeration, true, [Is, IsNot, IsOneOf, IsNoneOf, IsSet, IsNotSet], Identities,
        Enumeration: nameof(AlbumRating), Members: Enum.GetNames<AlbumRating>());

    public static readonly SearchFieldDescription Possession = new(
        "possession", SearchDataType.Enumeration, false, [Is, IsNot, IsOneOf, IsNoneOf], Identities,
        Enumeration: "AlbumCollectionState", Members: ["InCollection", "PurchaseIntent", "OutsideCollection"]);

    public static readonly SearchFieldDescription VolumeNumber =
        new("volumeNumber", SearchDataType.Number, false, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween], Ordered);

    public static readonly SearchFieldDescription SpecialIssue = new("specialIssue", SearchDataType.Boolean, true, [Is, IsNot, IsSet, IsNotSet], Identities);

    public static readonly SearchFieldDescription CreatedAt = new(
        "createdAt", SearchDataType.Date, false, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween], Ordered,
        DatePrecision: SearchDatePrecision.Day);

    public static readonly SearchEntityDescription Albums = new(
        EntityKind.Album, [Record, CreatedAt, Title, FirstPublication, Rating, Possession, VolumeNumber, SpecialIssue],
        [new("series", EntityKind.Series, false, IsOptional: true), new("editions", EntityKind.Edition, true), new("genres", EntityKind.Genre, true)]);

    public static readonly SearchEntityDescription Series = new(
        EntityKind.Series, [Record with { Record = EntityKind.Series }, new("title", SearchDataType.Text, false, [Contains, EqualTo], Texts), CreatedAt], []);

    public static readonly SearchFieldDescription PublicationYear = new(
        "publicationYear", SearchDataType.Date, true, [EqualTo, LessThan, Between, IsSet, IsNotSet], Ordered, DatePrecision: SearchDatePrecision.Year);

    public static readonly SearchFieldDescription AcquisitionPrice = new("acquisitionPrice", SearchDataType.Amount, true, [IsSet, IsNotSet], []);

    public static readonly SearchEntityDescription Editions = new(
        EntityKind.Edition, [Record with { Record = EntityKind.Edition }, PublicationYear, AcquisitionPrice], [new("album", EntityKind.Album, false)]);

    public static readonly SearchEntityDescription Genres = new(
        EntityKind.Genre, [Record with { Record = EntityKind.Genre }, new("label", SearchDataType.Text, false, [Contains, EqualTo], Texts)], []);

    public static readonly SearchSchema Schema = new([Albums, Series, Editions, Genres]);
}
