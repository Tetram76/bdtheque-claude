using System.Globalization;
using System.Text.Json;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;
using Microsoft.AspNetCore.WebUtilities;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// A search of the screen of the advanced search, which its address carries (fonctionnel/recherche-avancee/recherche-avancee.md):
/// the entity searched, its criteria, and the page of its results. The page renders the results statically from it, so that a
/// search, as any list, is kept by the history of the browser, reloaded, and shared by its address.
/// </summary>
/// <param name="Entity">The entity searched; the albums by default, the first of the consultation.</param>
/// <param name="Criteria">
/// The criteria searched, written as the contract writes them (<see cref="SearchCondition"/>); <c>null</c> as long as nothing has
/// been searched, an empty group for every record.
/// </param>
/// <param name="Page">The page of the results, from 1.</param>
public sealed record AdvancedSearchAddress(EntityKind Entity = EntityKind.Album, SearchCondition? Criteria = null, int Page = 1)
{
    /// <summary>The number of records of a page of the results: that of the lists of the consultation.</summary>
    public const int PageSize = 50;

    internal const string EntityName = "entity";
    internal const string CriteriaName = "criteria";
    internal const string PageName = "page";

    // The routes of the API, which name the entities in the address too.
    private static readonly IReadOnlyDictionary<EntityKind, string> Routes = new Dictionary<EntityKind, string>
    {
        [EntityKind.Album] = "albums",
        [EntityKind.Series] = "series",
        [EntityKind.Edition] = "editions",
        [EntityKind.Author] = "authors",
        [EntityKind.Publisher] = "publishers",
        [EntityKind.PublisherCollection] = "publisher-collections",
        [EntityKind.Genre] = "genres",
        [EntityKind.Universe] = "universes",
        [EntityKind.EditionVisual] = "edition-visuals",
        [EntityKind.PurchaseIntent] = "purchase-intents",
        [EntityKind.Contribution] = "contributions",
    };

    /// <summary>The entities the advanced search returns, in their single order (fonctionnel/presentation/ordre-des-types-de-fiche.md).</summary>
    public static IReadOnlyList<EntityKind> Entities { get; } = [.. Routes.Keys.OrderBy(EntityKindOrder.Of)];

    /// <summary>Whether a search has been launched, its results then presented.</summary>
    public bool IsSearched => Criteria is not null;

    /// <summary>The address of the search.</summary>
    public string Href()
    {
        var parameters = new List<string> { $"{EntityName}={Routes[Entity]}" };
        if (Criteria is not null)
            parameters.Add($"{CriteriaName}={Encode(Criteria)}");
        if (Page > 1)
            parameters.Add($"{PageName}={Page.ToString(CultureInfo.InvariantCulture)}");
        return $"{AppPaths.AdvancedSearch}?{string.Join('&', parameters)}";
    }

    /// <summary>
    /// The route of the search in the API, at the page of the address, its dates in the time zone of the browser
    /// (<paramref name="timeZone"/>, its IANA name), universal time as long as the browser has not given it.
    /// </summary>
    public string ApiPath(string? timeZone)
    {
        var path = $"/catalog/search/{Routes[Entity]}?page={Page.ToString(CultureInfo.InvariantCulture)}&pageSize={PageSize.ToString(CultureInfo.InvariantCulture)}";
        return timeZone is null ? path : $"{path}&{AdvancedSearchQuery.TimeZoneParameter}={Uri.EscapeDataString(timeZone)}";
    }

    /// <summary>
    /// The action the request of this address records for the audience measurement (fonctionnel/mesure-audience.md), with its
    /// entity as its parameter, never its criteria, which may hold what the user typed; none before any search.
    /// </summary>
    public (AudienceFunction Function, string Parameters)? Action => (Criteria, Page) switch
    {
        (null, _) => null,
        (_, > 1) => (AudienceFunctions.AdvancedSearchPage, $"{EntityName}={Routes[Entity]}"),
        _ => (AudienceFunctions.AdvancedSearchQuery, $"{EntityName}={Routes[Entity]}"),
    };

    /// <summary>
    /// The search its address carries (its query, with or without its <c>?</c>): an entity, criteria or a page it cannot read,
    /// which only an address written by hand carries, is left out, as for any list.
    /// </summary>
    public static AdvancedSearchAddress Parse(string query)
    {
        var values = QueryHelpers.ParseQuery(query);
        string? Text(string name) => values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.ToString().Trim() : null;

        var entity = Routes.FirstOrDefault(route => route.Value == Text(EntityName)) is { Value: not null } found ? found.Key : EntityKind.Album;
        var page = int.TryParse(Text(PageName), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : 1;
        return new AdvancedSearchAddress(entity, Decode(Text(CriteriaName)), page);
    }

    // The criteria in JSON, as the API reads them, then in base64url: an address that a search of any depth keeps in a single
    // parameter, never escaped.
    private static string Encode(SearchCondition criteria) =>
        Base64UrlTextEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(criteria, JsonSerializerOptions.Web));

    private static SearchCondition? Decode(string? text)
    {
        if (text is null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<SearchCondition>(Base64UrlTextEncoder.Decode(text), JsonSerializerOptions.Web);
        }
        catch (Exception exception) when (exception is FormatException or JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
