using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;
using Bdtheque.Frontend.Api;
using Bdtheque.Frontend.Formatting;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// The labels of the records criteria designate, which carry only their identifiers
/// (choix-implementation/recherche-avancee/ecran-de-la-recherche-avancee-mise-en-oeuvre.md, fiches désignées présentées par leur
/// libellé): asked of the API with the conditions that designate them only, an album in the format of the settings.
/// </summary>
public static class DesignationLabels
{
    /// <summary>
    /// The labels of the records <paramref name="root"/> designates, by their identifiers; a record that no longer exists has none.
    /// </summary>
    /// <exception cref="ApiProblemException">The API could not answer.</exception>
    public static async Task<Dictionary<Guid, string>> OfAsync(ApiClient api, RecordLabels records, EntityKind entity, CriteriaNode root)
    {
        var labels = new Dictionary<Guid, string>();
        if (CriteriaDesignations.Of(root) is not { } designating)
            return labels;

        var format = (await api.GetAsync<ApplicationSettings>("/catalog/settings")).AlbumLabelFormat;
        var designations = await api.PostAsync<SearchDesignationsRequest, List<SearchDesignation>>(
            "/catalog/search/designations", new SearchDesignationsRequest(entity, designating));
        foreach (var designation in designations)
            labels[designation.Id] = records.Record(designation.Label, format);
        return labels;
    }
}
