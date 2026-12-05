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
/// The criteria of the screen, written as the contract writes them (<see cref="SearchCondition"/>), searched unless
/// <paramref name="Searched"/> says otherwise; <c>null</c> as long as nothing has been searched nor saved, an empty group for
/// every record.
/// </param>
/// <param name="Page">The page of the results, from 1.</param>
/// <param name="Variables">
/// For the administrator, the variable conditions of the criteria, by their JSON pointers (fonctionnel/recherche-avancee/recherches-enregistrees.md):
/// kept by the address as the criteria are, until the search is saved.
/// </param>
/// <param name="Saved">
/// In the administration, the saved search the criteria are those of, which their saving modifies, carried by the path of the
/// screen; none for a new one.
/// </param>
/// <param name="Saving">For the administrator, whether the panel of the saving of the search is open over the page.</param>
/// <param name="Administration">
/// Whether the screen is that of the administration, where a saved search is created and modified
/// (visuel/listes/liste-par-liste.md, Recherches enregistrées), rather than that of the consultation.
/// </param>
/// <param name="Stored">
/// Whether the address is that of the saved search as it is stored, which its list opens, without entity: the screen then
/// presents its criteria. Every address the screen writes carries its entity, criteria or not, so that the blank screen of a
/// saved search (« Tout effacer ») is never taken for the saved search itself.
/// </param>
/// <param name="Version">
/// In the administration, the version of the saved search <paramref name="Saved"/> was read at along with its criteria, which
/// their saving is written under: modified meanwhile, the search is then a conflict, never overwritten by criteria read before.
/// </param>
/// <param name="Searched">
/// Whether the criteria are those searched, their results then presented; not those the saving of the search carries to its
/// panel without their having been searched, which the screen presents again once the panel is closed, without searching them
/// (fonctionnel/recherche-avancee/recherches-enregistrees.md: a variable condition may have no value).
/// </param>
public sealed record AdvancedSearchAddress(
    EntityKind Entity = EntityKind.Album, SearchCondition? Criteria = null, int Page = 1, IReadOnlyList<string>? Variables = null,
    Guid? Saved = null, bool Saving = false, bool Administration = false, bool Stored = false, bool Searched = true, uint? Version = null)
{
    /// <summary>The number of records of a page of the results: that of the lists of the consultation.</summary>
    public const int PageSize = 50;

    internal const string EntityName = "entity";
    internal const string CriteriaName = "criteria";
    internal const string PageName = "page";
    internal const string VariableName = "variable";
    internal const string SavingName = "save";
    internal const string VersionName = "version";
    internal const string SearchedName = "searched";
    internal const string NotSearched = "no";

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
    public bool IsSearched => Criteria is not null && Searched;

    /// <summary>The address of the search.</summary>
    public string Href()
    {
        var parameters = new List<string> { $"{EntityName}={Routes[Entity]}" };
        if (Criteria is not null)
            parameters.Add($"{CriteriaName}={Encode(Criteria)}");
        if (Page > 1)
            parameters.Add($"{PageName}={Page.ToString(CultureInfo.InvariantCulture)}");
        parameters.AddRange((Variables ?? []).Select(pointer => $"{VariableName}={Uri.EscapeDataString(pointer)}"));
        if (this is { Administration: true, Saved: not null, Version: { } version })
            parameters.Add($"{VersionName}={version.ToString(CultureInfo.InvariantCulture)}");
        if (Criteria is not null && !Searched)
            parameters.Add($"{SearchedName}={NotSearched}");
        if (Saving)
            parameters.Add($"{SavingName}={AppPaths.RecordEntryOpen}");
        return $"{Path}?{string.Join('&', parameters)}";
    }

    // The screen: that of the consultation, or that of the administration, of the saved search modified or of a new one.
    private string Path => (Administration, Saved) switch
    {
        (false, _) => AppPaths.AdvancedSearch,
        (true, { } saved) => AppPaths.AdminEditSavedSearch(saved),
        _ => AppPaths.AdminNewSavedSearch,
    };

    /// <summary>The parameter of an action of the audience measurement that names the entity searched, never the criteria.</summary>
    public static string EntityParameter(EntityKind entity) => $"{EntityName}={Routes[entity]}";

    /// <summary>The address without the panel of the saving: where its closing leads.</summary>
    public AdvancedSearchAddress WithoutSaving => this with { Saving = false };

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
    /// <remarks>
    /// For the administrator, the panel of the saving opened, with the entity searched, or a saved search opened to be
    /// modified, with the search.
    /// </remarks>
    public (AudienceFunction Function, string Parameters)? Action => this switch
    {
        { Saving: true } => (AudienceFunctions.AdvancedSearchSaving, $"{EntityName}={Routes[Entity]}"),
        { Stored: true, Saved: { } saved } => (AudienceFunctions.AdvancedSearchSavedSearch, $"saved={saved}"),
        { IsSearched: false } => null,
        { Page: > 1 } => (AudienceFunctions.AdvancedSearchPage, $"{EntityName}={Routes[Entity]}"),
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
        List<string> variables = values.TryGetValue(VariableName, out var pointers)
            ? [.. pointers.OfType<string>().Where(p => p.StartsWith('/'))]
            : [];
        return new AdvancedSearchAddress(
            entity, Decode(Text(CriteriaName)), page, variables.Count > 0 ? variables : null, Saving: Text(SavingName) == AppPaths.RecordEntryOpen,
            Stored: !values.ContainsKey(EntityName), Searched: Text(SearchedName) != NotSearched,
            Version: uint.TryParse(Text(VersionName), NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : null);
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
