using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>A schema of the advanced search as the API describes it, reduced to a data of each type.</summary>
internal static class SearchSchemas
{
    public static readonly SearchFieldDescription Record = new("record", SearchDataType.Record, false, [Is, IsNot, IsOneOf, IsNoneOf], [Is, IsNot], Record: EntityKind.Album);

    public static readonly SearchFieldDescription Title =
        new("title", SearchDataType.Text, true, [Contains, DoesNotContain, StartsWith, EqualTo, NotEqualTo, IsSet, IsNotSet], []);

    public static readonly SearchFieldDescription FirstPublication = new(
        "firstPublicationDate", SearchDataType.Date, true, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween, IsSet, IsNotSet],
        [], DatePrecision: SearchDatePrecision.Month);

    public static readonly SearchFieldDescription Rating = new(
        "rating", SearchDataType.Enumeration, true, [Is, IsNot, IsOneOf, IsNoneOf, IsSet, IsNotSet], [],
        Enumeration: nameof(AlbumRating), Members: Enum.GetNames<AlbumRating>());

    public static readonly SearchFieldDescription Possession = new(
        "possession", SearchDataType.Enumeration, false, [Is, IsNot, IsOneOf, IsNoneOf], [],
        Enumeration: "AlbumCollectionState", Members: ["InCollection", "PurchaseIntent", "OutsideCollection"]);

    public static readonly SearchFieldDescription VolumeNumber =
        new("volumeNumber", SearchDataType.Number, false, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween], []);

    public static readonly SearchFieldDescription SpecialIssue = new("specialIssue", SearchDataType.Boolean, true, [Is, IsNot, IsSet, IsNotSet], []);

    public static readonly SearchFieldDescription CreatedAt = new(
        "createdAt", SearchDataType.Date, false, [EqualTo, NotEqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Between, NotBetween], [],
        DatePrecision: SearchDatePrecision.Day);

    public static readonly SearchEntityDescription Albums = new(
        EntityKind.Album, [Record, CreatedAt, Title, FirstPublication, Rating, Possession, VolumeNumber, SpecialIssue],
        [new("series", EntityKind.Series, false, IsOptional: true), new("editions", EntityKind.Edition, true), new("genres", EntityKind.Genre, true)]);

    public static readonly SearchEntityDescription Series = new(
        EntityKind.Series, [Record with { Record = EntityKind.Series }, new("title", SearchDataType.Text, false, [Contains, EqualTo], [])], []);

    public static readonly SearchFieldDescription PublicationYear = new(
        "publicationYear", SearchDataType.Date, true, [EqualTo, LessThan, Between, IsSet, IsNotSet], [], DatePrecision: SearchDatePrecision.Year);

    public static readonly SearchFieldDescription AcquisitionPrice = new("acquisitionPrice", SearchDataType.Amount, true, [IsSet, IsNotSet], []);

    public static readonly SearchEntityDescription Editions = new(
        EntityKind.Edition, [Record with { Record = EntityKind.Edition }, PublicationYear, AcquisitionPrice], [new("album", EntityKind.Album, false)]);

    public static readonly SearchEntityDescription Genres = new(
        EntityKind.Genre, [Record with { Record = EntityKind.Genre }, new("label", SearchDataType.Text, false, [Contains, EqualTo], [])], []);

    public static readonly SearchSchema Schema = new([Albums, Series, Editions, Genres]);
}
