using System.Globalization;
using System.Text.Json;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Navigation;
using Microsoft.AspNetCore.WebUtilities;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// The replay of a saved search in the consultation, which its address carries (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md):
/// the saved search, the values given to its variable conditions, and the page of its results. The page renders the results
/// statically from it, so that a replay, as any search, is kept by the history of the browser, reloaded, and shared by its address.
/// </summary>
/// <param name="Saved">The saved search replayed.</param>
/// <param name="Values">
/// The values of its variable conditions, by their JSON pointers (choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md,
/// Rejeu); <c>null</c> as long as they have not been given, the search then not launched if it has variable conditions.
/// </param>
/// <param name="Page">The page of the results, from 1.</param>
/// <param name="Template">
/// Whether the address is that of « Utiliser comme modèle », which leads on to the screen of the advanced search with the criteria
/// of the saved search and these values.
/// </param>
public sealed record SavedSearchReplayAddress(
    Guid Saved, IReadOnlyDictionary<string, IReadOnlyList<string>>? Values = null, int Page = 1, bool Template = false)
{
    internal const string ValuesName = "values";
    internal const string PageName = "page";
    internal const string TemplateName = "template";
    internal const string Yes = "yes";

    /// <summary>The address of the replay.</summary>
    public string Href()
    {
        var parameters = new List<string>();
        if (Values is not null)
            parameters.Add($"{ValuesName}={Encode(Values)}");
        if (Page > 1)
            parameters.Add($"{PageName}={Page.ToString(CultureInfo.InvariantCulture)}");
        if (Template)
            parameters.Add($"{TemplateName}={Yes}");
        var path = AppPaths.SavedSearchReplay(Saved);
        return parameters.Count == 0 ? path : $"{path}?{string.Join('&', parameters)}";
    }

    /// <summary>The route of the replay in the API, at the page of the address, its dates in the time zone of the browser.</summary>
    /// <param name="timeZone">The IANA name of the time zone of the browser; universal time as long as the browser has not given it.</param>
    public string ApiPath(string? timeZone)
    {
        var path = $"/catalog/saved-searches/{Saved}/results?page={Page.ToString(CultureInfo.InvariantCulture)}"
                   + $"&pageSize={AdvancedSearchAddress.PageSize.ToString(CultureInfo.InvariantCulture)}";
        return timeZone is null ? path : $"{path}&{Contracts.Search.AdvancedSearchQuery.TimeZoneParameter}={Uri.EscapeDataString(timeZone)}";
    }

    /// <summary>
    /// The action the request of this address records for the audience measurement (fonctionnel/mesure-audience.md), with the search
    /// and the values of its variables for parameters (fonctionnel/mesure-audience.md, variables du rejeu d'une recherche enregistrée);
    /// none while the values of the variable conditions of the search are not given, nothing being launched.
    /// </summary>
    /// <param name="launched">Whether the search is launched: it has no variable conditions, or their values are given.</param>
    public (AudienceFunction Function, string Parameters)? Action(bool launched)
    {
        var parameters = Values is null ? $"saved={Saved}" : $"saved={Saved}&{ValuesName}={Encode(Values)}";
        return this switch
        {
            { Template: true } => (AudienceFunctions.SavedSearchTemplate, $"saved={Saved}"),
            _ when !launched => null,
            { Page: > 1 } => (AudienceFunctions.SavedSearchReplayPage, parameters),
            _ => (AudienceFunctions.SavedSearchReplayQuery, parameters),
        };
    }

    /// <summary>
    /// The replay its address carries (its query, with or without its <c>?</c>): values or a page it cannot read, which only an
    /// address written by hand carries, are left out, as for any list.
    /// </summary>
    public static SavedSearchReplayAddress Parse(Guid saved, string query)
    {
        var values = QueryHelpers.ParseQuery(query);
        string? Text(string name) => values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.ToString().Trim() : null;

        var page = int.TryParse(Text(PageName), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : 1;
        return new SavedSearchReplayAddress(saved, Decode(Text(ValuesName)), page, Text(TemplateName) == Yes);
    }

    // The values in JSON, then in base64url, as the criteria of the advanced search: a single parameter, never escaped.
    private static string Encode(IReadOnlyDictionary<string, IReadOnlyList<string>> values) =>
        Base64UrlTextEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(values, JsonSerializerOptions.Web));

    private static Dictionary<string, IReadOnlyList<string>>? Decode(string? text)
    {
        if (text is null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, IReadOnlyList<string>>>(Base64UrlTextEncoder.Decode(text), JsonSerializerOptions.Web);
        }
        catch (Exception exception) when (exception is FormatException or JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
