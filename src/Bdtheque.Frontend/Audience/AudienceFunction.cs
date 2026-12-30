namespace Bdtheque.Frontend.Audience;

/// <summary>A function of the web interface the audience measurement follows (fonctionnel/mesure-audience.md, Fonctions suivies).</summary>
public enum AudienceFunctionKind
{
    /// <summary>A screen displayed, with the record it presents, if any.</summary>
    Screen,

    /// <summary>An action triggered, with its parameters, if any.</summary>
    Action,
}

/// <param name="Key">
/// What the measurement records of the function, and counts it by: never renamed nor given to another function, its
/// usages being kept, and counted, under it.
/// </param>
public sealed record AudienceFunction(string Key, AudienceFunctionKind Kind);

/// <summary>
/// The functions the audience measurement follows: the screens and actions implemented, each screen's chantier adding its
/// own. The administration presents them all, a function never used with null indicators (fonctionnel/mesure-audience.md,
/// Indicateurs), the API knowing only the functions used.
/// </summary>
public static class AudienceFunctions
{
    /// <summary>The record of an album (visuel/fiche-album/), with the album it presents.</summary>
    public static readonly AudienceFunction AlbumRecord = new("album", AudienceFunctionKind.Screen);

    // The actions of the record, each a request of the record whose parameters are its state (Navigation/AlbumRecordQuery.cs).

    /// <summary>A visual shown in the viewer: the one of a thumbnail, the previous or the next.</summary>
    public static readonly AudienceFunction AlbumRecordVisual = new("album.visual", AudienceFunctionKind.Action);

    /// <summary>The list of the albums of the consultation, entry « Albums » of its menu.</summary>
    public static readonly AudienceFunction Albums = new("albums", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/CatalogAlbumListQuery.cs).

    public static readonly AudienceFunction AlbumsSearch = new("albums.search", AudienceFunctionKind.Action);

    /// <summary>The cross filters and the possession, which limits the list to the collection.</summary>
    public static readonly AudienceFunction AlbumsFilter = new("albums.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AlbumsInitial = new("albums.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AlbumsPage = new("albums.page", AudienceFunctionKind.Action);

    /// <summary>The record of a series (visuel/fiche-serie/), with the series it presents.</summary>
    public static readonly AudienceFunction SeriesRecord = new("series", AudienceFunctionKind.Screen);

    /// <summary>
    /// The list of the series of the consultation, entry « Séries » of its menu: its key apart from that of the record of a
    /// series, « series », which a list of series cannot share.
    /// </summary>
    public static readonly AudienceFunction SeriesList = new("series.list", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/CatalogSeriesListQuery.cs).

    public static readonly AudienceFunction SeriesListSearch = new("series.list.search", AudienceFunctionKind.Action);

    /// <summary>The cross filters and the possession, which limits the list to the collection.</summary>
    public static readonly AudienceFunction SeriesListFilter = new("series.list.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction SeriesListInitial = new("series.list.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction SeriesListPage = new("series.list.page", AudienceFunctionKind.Action);

    /// <summary>
    /// The record of an author (visuel/fiche-auteur/), with the author it presents. Unfolding its series, one or all, is no
    /// action: a disclosure of the page itself, showing what it already holds.
    /// </summary>
    public static readonly AudienceFunction AuthorRecord = new("author", AudienceFunctionKind.Screen);

    /// <summary>
    /// The record of a universe (visuel/fiche-univers/), with the universe it presents. Unfolding its series, one or all, is no
    /// action, as in the record of an author.
    /// </summary>
    public static readonly AudienceFunction UniverseRecord = new("universe", AudienceFunctionKind.Screen);

    /// <summary>The list of the authors of the consultation, entry « Auteurs » of its menu.</summary>
    public static readonly AudienceFunction Authors = new("authors", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/CatalogAuthorListQuery.cs).

    public static readonly AudienceFunction AuthorsSearch = new("authors.search", AudienceFunctionKind.Action);

    /// <summary>The possession, its only filter, which limits the list to the collection.</summary>
    public static readonly AudienceFunction AuthorsFilter = new("authors.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AuthorsInitial = new("authors.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AuthorsPage = new("authors.page", AudienceFunctionKind.Action);

    /// <summary>The public list of the purchase intents, entry « Intentions d'acquisition » of the menu of the consultation.</summary>
    public static readonly AudienceFunction PurchaseIntents = new("purchase-intents", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/CatalogPurchaseIntentListQuery.cs).

    public static readonly AudienceFunction PurchaseIntentsSearch = new("purchase-intents.search", AudienceFunctionKind.Action);

    /// <summary>The cross filters of the albums, applied to the album of each intent.</summary>
    public static readonly AudienceFunction PurchaseIntentsFilter = new("purchase-intents.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction PurchaseIntentsInitial = new("purchase-intents.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction PurchaseIntentsPage = new("purchase-intents.page", AudienceFunctionKind.Action);

    /// <summary>
    /// The simple search of the consultation, from its header (fonctionnel/structure-de-l-application.md): the page of its
    /// results, every type of record found.
    /// </summary>
    public static readonly AudienceFunction Search = new("search", AudienceFunctionKind.Screen);

    /// <summary>A search launched, from the header or from the page of its results, with its text.</summary>
    public static readonly AudienceFunction SearchQuery = new("search.query", AudienceFunctionKind.Action);

    /// <summary>
    /// The advanced search of the consultation (fonctionnel/recherche-avancee/recherche-avancee.md): the screen of its criteria
    /// and of its results.
    /// </summary>
    public static readonly AudienceFunction AdvancedSearch = new("advanced-search", AudienceFunctionKind.Screen);

    /// <summary>
    /// A search launched, with the entity searched, never its criteria: hardly two searches would be grouped with them, and the
    /// measure would lose its interest (fonctionnel/mesure-audience.md, decision of the user, #861).
    /// </summary>
    public static readonly AudienceFunction AdvancedSearchQuery = new("advanced-search.query", AudienceFunctionKind.Action);

    /// <summary>Another page of the results of a search, its criteria kept.</summary>
    public static readonly AudienceFunction AdvancedSearchPage = new("advanced-search.page", AudienceFunctionKind.Action);
    /// <summary>The criteria optimized, with the entity searched (fonctionnel/recherche-avancee/recherches-enregistrees.md).</summary>
    public static readonly AudienceFunction AdvancedSearchOptimized = new("advanced-search.optimized", AudienceFunctionKind.Action);

    /// <summary>The panel of the saving of the search opened, from « Enregistrer la recherche… », with the entity searched.</summary>
    public static readonly AudienceFunction AdvancedSearchSaving = new("advanced-search.saving", AudienceFunctionKind.Action);

    /// <summary>A saved search opened on the screen to be modified, from the « Modifier » of its row, with the search.</summary>
    public static readonly AudienceFunction AdvancedSearchSavedSearch = new("advanced-search.saved-search", AudienceFunctionKind.Action);

    /// <summary>
    /// The replay of a saved search in the consultation (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md), with the
    /// saved search it presents.
    /// </summary>
    public static readonly AudienceFunction SavedSearchReplay = new("saved-search", AudienceFunctionKind.Screen);

    /// <summary>
    /// A saved search replayed: at the opening of its screen without variable conditions, or from « Rechercher », with the search and
    /// the values of its variables (fonctionnel/mesure-audience.md, variables du rejeu d'une recherche enregistrée).
    /// </summary>
    public static readonly AudienceFunction SavedSearchReplayQuery = new("saved-search.replay", AudienceFunctionKind.Action);

    /// <summary>Another page of the results of a replay, its values kept.</summary>
    public static readonly AudienceFunction SavedSearchReplayPage = new("saved-search.page", AudienceFunctionKind.Action);

    /// <summary>« Utiliser comme modèle »: the screen of the advanced search opened with the criteria of the saved search.</summary>
    public static readonly AudienceFunction SavedSearchTemplate = new("saved-search.template", AudienceFunctionKind.Action);

    /// <summary>The screen of the advanced search in the administration where a saved search is modified, with the search it presents.</summary>
    public static readonly AudienceFunction AdminSavedSearch = new("admin.saved-search", AudienceFunctionKind.Screen);

    /// <summary>The screen of the advanced search in the administration where a new saved search is created.</summary>
    public static readonly AudienceFunction AdminNewSavedSearch = new("admin.saved-search.new", AudienceFunctionKind.Screen);

    /// <summary>A new saved search, once created.</summary>
    public static readonly AudienceFunction AdminSavedSearchCreated = new("admin.saved-search.created", AudienceFunctionKind.Action);

    /// <summary>The change of a saved search, once saved.</summary>
    public static readonly AudienceFunction AdminSavedSearchSaved = new("admin.saved-search.saved", AudienceFunctionKind.Action);

    /// <summary>
    /// The search of a record to modify, from the header of the administration (visuel/administration/en-tete-et-menu.md): the
    /// page of its results.
    /// </summary>
    public static readonly AudienceFunction AdminSearch = new("admin.search", AudienceFunctionKind.Screen);

    /// <summary>A search launched, from the header or from the page of its results, with its text.</summary>
    public static readonly AudienceFunction AdminSearchQuery = new("admin.search.query", AudienceFunctionKind.Action);

    /// <summary>The information of the visitor on the audience measurement, and their choice.</summary>
    public static readonly AudienceFunction AudienceInformation = new("audience", AudienceFunctionKind.Screen);

    /// <summary>
    /// The withdrawal of the opposition of a visitor, from which their visits are recorded again; the opposition itself is
    /// not recorded, the visitor refusing it.
    /// </summary>
    public static readonly AudienceFunction AudienceOppositionWithdrawn = new("audience.opposition-withdrawn", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminLogin = new("admin.login", AudienceFunctionKind.Screen);

    /// <summary>The login of the administrator, without any parameter: neither the login nor, above all, the password.</summary>
    public static readonly AudienceFunction AdminSignedIn = new("admin.signed-in", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSignedOut = new("admin.signed-out", AudienceFunctionKind.Action);

    /// <summary>The list of the albums of the administration (visuel/liste-albums/contenu.md).</summary>
    public static readonly AudienceFunction AdminAlbums = new("admin.albums", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/AlbumListQuery.cs).

    public static readonly AudienceFunction AdminAlbumsSearch = new("admin.albums.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminAlbumsFilter = new("admin.albums.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminAlbumsInitial = new("admin.albums.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminAlbumsPage = new("admin.albums.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of an album, opened from its row.</summary>
    public static readonly AudienceFunction AdminAlbumsDeletion = new("admin.albums.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of an album, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumsDeleted = new("admin.albums.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of an album, opened from its row, with the search of the other album.</summary>
    public static readonly AudienceFunction AdminAlbumsMerge = new("admin.albums.merge", AudienceFunctionKind.Action);

    /// <summary>The entry form of an album, with the album it presents (visuel/saisie-album/contenu.md).</summary>
    public static readonly AudienceFunction AdminAlbum = new("admin.album", AudienceFunctionKind.Screen);

    /// <summary>The entry form of a new album.</summary>
    public static readonly AudienceFunction AdminNewAlbum = new("admin.album.new", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The creation of an album, with the album created.</summary>
    public static readonly AudienceFunction AdminAlbumCreated = new("admin.album.created", AudienceFunctionKind.Action);

    /// <summary>The saving of the modification of an album, with the album saved.</summary>
    public static readonly AudienceFunction AdminAlbumSaved = new("admin.album.saved", AudienceFunctionKind.Action);

    /// <summary>The creation of an author on the spot, from the form of an album, with the author created.</summary>
    public static readonly AudienceFunction AdminAlbumAuthorCreated = new("admin.album.author-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a genre on the spot, from the form of an album, with the genre created.</summary>
    public static readonly AudienceFunction AdminAlbumGenreCreated = new("admin.album.genre-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a universe on the spot, from the form of an album, with the universe created.</summary>
    public static readonly AudienceFunction AdminAlbumUniverseCreated = new("admin.album.universe-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a series on the spot, from the form of an album, with the series created.</summary>
    public static readonly AudienceFunction AdminAlbumSeriesCreated = new("admin.album.series-created", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the album having been modified in the meantime.</summary>
    public static readonly AudienceFunction AdminAlbumChanges = new("admin.album.changes", AudienceFunctionKind.Action);

    /// <summary>The list of the series of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminSeries = new("admin.series", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/SeriesListQuery.cs).

    public static readonly AudienceFunction AdminSeriesSearch = new("admin.series.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSeriesFilter = new("admin.series.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSeriesInitial = new("admin.series.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSeriesPage = new("admin.series.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of a series, opened from its row.</summary>
    public static readonly AudienceFunction AdminSeriesDeletion = new("admin.series.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a series, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminSeriesDeleted = new("admin.series.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of a series, opened from its row, with the search of the other series.</summary>
    public static readonly AudienceFunction AdminSeriesMerge = new("admin.series.merge", AudienceFunctionKind.Action);

    /// <summary>The entry form of a series, with the series it presents (visuel/saisie-serie/contenu.md).</summary>
    public static readonly AudienceFunction AdminSeriesForm = new("admin.series-form", AudienceFunctionKind.Screen);

    /// <summary>The entry form of a new series.</summary>
    public static readonly AudienceFunction AdminNewSeriesForm = new("admin.series-form.new", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The creation of a series, with the series created.</summary>
    public static readonly AudienceFunction AdminSeriesCreated = new("admin.series-form.created", AudienceFunctionKind.Action);

    /// <summary>The saving of the modification of a series, with the series saved.</summary>
    public static readonly AudienceFunction AdminSeriesSaved = new("admin.series-form.saved", AudienceFunctionKind.Action);

    /// <summary>The creation of an author on the spot, from the form of a series.</summary>
    public static readonly AudienceFunction AdminSeriesAuthorCreated = new("admin.series-form.author-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a genre on the spot, from the form of a series.</summary>
    public static readonly AudienceFunction AdminSeriesGenreCreated = new("admin.series-form.genre-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a universe on the spot, from the form of a series.</summary>
    public static readonly AudienceFunction AdminSeriesUniverseCreated = new("admin.series-form.universe-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a publisher on the spot, from the form of a series.</summary>
    public static readonly AudienceFunction AdminSeriesPublisherCreated = new("admin.series-form.publisher-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a collection of the publisher on the spot, from the form of a series.</summary>
    public static readonly AudienceFunction AdminSeriesCollectionCreated = new("admin.series-form.collection-created", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the series having been modified in the meantime.</summary>
    public static readonly AudienceFunction AdminSeriesChanges = new("admin.series-form.changes", AudienceFunctionKind.Action);

    /// <summary>The list of the authors of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminAuthors = new("admin.authors", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/AuthorListQuery.cs); the
    // list has no filters.

    public static readonly AudienceFunction AdminAuthorsSearch = new("admin.authors.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminAuthorsInitial = new("admin.authors.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminAuthorsPage = new("admin.authors.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of an author, opened from its row.</summary>
    public static readonly AudienceFunction AdminAuthorsDeletion = new("admin.authors.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of an author, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAuthorsDeleted = new("admin.authors.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of an author, opened from its row, with the search of the other author.</summary>
    public static readonly AudienceFunction AdminAuthorsMerge = new("admin.authors.merge", AudienceFunctionKind.Action);

    /// <summary>The panel of an author opened on it (visuel/listes/saisie-selon-l-entite.md), from its « Modifier ».</summary>
    public static readonly AudienceFunction AdminAuthorsEdit = new("admin.authors.edit", AudienceFunctionKind.Action);

    /// <summary>The panel of a new author opened, from « Nouvel auteur ».</summary>
    public static readonly AudienceFunction AdminAuthorsNew = new("admin.authors.new", AudienceFunctionKind.Action);

    /// <summary>The change of an author, once saved.</summary>
    public static readonly AudienceFunction AdminAuthorSaved = new("admin.author.saved", AudienceFunctionKind.Action);

    /// <summary>A new author, once created.</summary>
    public static readonly AudienceFunction AdminAuthorCreated = new("admin.author.created", AudienceFunctionKind.Action);

    /// <summary>The list of the publishers of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminPublishers = new("admin.publishers", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/PublisherListQuery.cs);
    // without filters.

    public static readonly AudienceFunction AdminPublishersSearch = new("admin.publishers.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminPublishersInitial = new("admin.publishers.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminPublishersPage = new("admin.publishers.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of a publisher, opened from its row.</summary>
    public static readonly AudienceFunction AdminPublishersDeletion = new("admin.publishers.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a publisher, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminPublishersDeleted = new("admin.publishers.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of a publisher, opened from its row, with the search of the other publisher.</summary>
    public static readonly AudienceFunction AdminPublishersMerge = new("admin.publishers.merge", AudienceFunctionKind.Action);

    /// <summary>The entry form of a publisher and of its collections, with the publisher it presents (visuel/saisie-editeur/contenu.md).</summary>
    public static readonly AudienceFunction AdminPublisherForm = new("admin.publisher-form", AudienceFunctionKind.Screen);

    /// <summary>The entry form of a new publisher.</summary>
    public static readonly AudienceFunction AdminNewPublisherForm = new("admin.publisher-form.new", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The creation of a publisher, with the publisher created.</summary>
    public static readonly AudienceFunction AdminPublisherCreated = new("admin.publisher-form.created", AudienceFunctionKind.Action);

    /// <summary>The saving of the modification of a publisher, with the publisher saved.</summary>
    public static readonly AudienceFunction AdminPublisherSaved = new("admin.publisher-form.saved", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the publisher having been modified in the meantime.</summary>
    public static readonly AudienceFunction AdminPublisherChanges = new("admin.publisher-form.changes", AudienceFunctionKind.Action);

    /// <summary>The list of the editions of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminEditions = new("admin.editions", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/EditionListQuery.cs).

    public static readonly AudienceFunction AdminEditionsSearch = new("admin.editions.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminEditionsInitial = new("admin.editions.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminEditionsFilter = new("admin.editions.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminEditionsPage = new("admin.editions.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of an edition, opened from its row.</summary>
    public static readonly AudienceFunction AdminEditionsDeletion = new("admin.editions.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of an edition, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminEditionsDeleted = new("admin.editions.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of an edition, opened from its row, with the search of the other edition.</summary>
    public static readonly AudienceFunction AdminEditionsMerge = new("admin.editions.merge", AudienceFunctionKind.Action);

    /// <summary>
    /// The dialog of the move of an edition to another album, opened from its row, with the search of the album, then its
    /// confirmation.
    /// </summary>
    public static readonly AudienceFunction AdminEditionsMove = new("admin.editions.move", AudienceFunctionKind.Action);

    /// <summary>The move of an edition to another album, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminEditionsMoved = new("admin.editions.moved", AudienceFunctionKind.Action);

    /// <summary>
    /// The list of the editions whose ISBN has an inconsistent check digit (visuel/listes/liste-par-liste.md), from the block
    /// « À vérifier » of the home page of the administration.
    /// </summary>
    public static readonly AudienceFunction AdminInvalidIsbns = new("admin.invalid-isbns", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/InvalidIsbnListQuery.cs).

    public static readonly AudienceFunction AdminInvalidIsbnsSearch = new("admin.invalid-isbns.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminInvalidIsbnsInitial = new("admin.invalid-isbns.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminInvalidIsbnsFilter = new("admin.invalid-isbns.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminInvalidIsbnsPage = new("admin.invalid-isbns.page", AudienceFunctionKind.Action);

    /// <summary>The ISBN of an edition corrected from its row, once done.</summary>
    public static readonly AudienceFunction AdminInvalidIsbnCorrected = new("admin.invalid-isbns.corrected", AudienceFunctionKind.Action);

    /// <summary>The error of the ISBN of an edition accepted from its row, once done.</summary>
    public static readonly AudienceFunction AdminInvalidIsbnAccepted = new("admin.invalid-isbns.accepted", AudienceFunctionKind.Action);

    /// <summary>The error of the ISBN of an edition accepted no more, from its row, once done.</summary>
    public static readonly AudienceFunction AdminInvalidIsbnRevoked = new("admin.invalid-isbns.revoked", AudienceFunctionKind.Action);

    /// <summary>The list of the purchase intents of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminPurchaseIntents = new("admin.purchase-intents", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/PurchaseIntentListQuery.cs);
    // without merge, an intent being no record to merge.

    public static readonly AudienceFunction AdminPurchaseIntentsSearch = new("admin.purchase-intents.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminPurchaseIntentsFilter = new("admin.purchase-intents.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminPurchaseIntentsInitial = new("admin.purchase-intents.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminPurchaseIntentsPage = new("admin.purchase-intents.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the removal of an intent, opened from its row.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentsRemoval = new("admin.purchase-intents.removal", AudienceFunctionKind.Action);

    /// <summary>The removal of an intent, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentsRemoved = new("admin.purchase-intents.removed", AudienceFunctionKind.Action);

    /// <summary>The dialog of the conversion of an intent on an edition into one on the whole album, opened from its row.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentsConversion = new("admin.purchase-intents.conversion", AudienceFunctionKind.Action);

    /// <summary>The conversion of an intent on an edition into one on the whole album, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentsConverted = new("admin.purchase-intents.converted", AudienceFunctionKind.Action);

    /// <summary>The list of the genres of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminGenres = new("admin.genres", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/GenreListQuery.cs);
    // without filters.

    public static readonly AudienceFunction AdminGenresSearch = new("admin.genres.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminGenresInitial = new("admin.genres.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminGenresPage = new("admin.genres.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of a genre, opened from its row.</summary>
    public static readonly AudienceFunction AdminGenresDeletion = new("admin.genres.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a genre, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminGenresDeleted = new("admin.genres.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of a genre, opened from its row, with the search of the other genre.</summary>
    public static readonly AudienceFunction AdminGenresMerge = new("admin.genres.merge", AudienceFunctionKind.Action);

    /// <summary>A genre changed in its row (visuel/listes/saisie-selon-l-entite.md), from its « Modifier ».</summary>
    public static readonly AudienceFunction AdminGenresEdit = new("admin.genres.edit", AudienceFunctionKind.Action);

    /// <summary>The dialog of a new genre opened, from « Nouveau genre ».</summary>
    public static readonly AudienceFunction AdminGenresNew = new("admin.genres.new", AudienceFunctionKind.Action);

    /// <summary>The change of a genre, once saved.</summary>
    public static readonly AudienceFunction AdminGenreSaved = new("admin.genre.saved", AudienceFunctionKind.Action);

    /// <summary>A new genre, once added.</summary>
    public static readonly AudienceFunction AdminGenreCreated = new("admin.genre.created", AudienceFunctionKind.Action);

    /// <summary>The list of the universes of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminUniverses = new("admin.universes", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/UniverseListQuery.cs);
    // without filters nor navigation by initial.

    public static readonly AudienceFunction AdminUniversesSearch = new("admin.universes.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminUniversesPage = new("admin.universes.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of a universe, opened from its row.</summary>
    public static readonly AudienceFunction AdminUniversesDeletion = new("admin.universes.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a universe, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminUniversesDeleted = new("admin.universes.deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the merge of a universe, opened from its row, with the search of the other universe.</summary>
    public static readonly AudienceFunction AdminUniversesMerge = new("admin.universes.merge", AudienceFunctionKind.Action);

    /// <summary>The panel of a universe opened on it (visuel/listes/saisie-selon-l-entite.md), from its « Modifier ».</summary>
    public static readonly AudienceFunction AdminUniversesEdit = new("admin.universes.edit", AudienceFunctionKind.Action);

    /// <summary>The panel of a new universe opened, from « Nouvel univers ».</summary>
    public static readonly AudienceFunction AdminUniversesNew = new("admin.universes.new", AudienceFunctionKind.Action);

    /// <summary>The change of a universe, once saved.</summary>
    public static readonly AudienceFunction AdminUniverseSaved = new("admin.universe.saved", AudienceFunctionKind.Action);

    /// <summary>A new universe, once created.</summary>
    public static readonly AudienceFunction AdminUniverseCreated = new("admin.universe.created", AudienceFunctionKind.Action);

    /// <summary>The parent of a universe created on the spot from its panel, once created with it, with the parent created.</summary>
    public static readonly AudienceFunction AdminUniverseParentCreated = new("admin.universe.parent-created", AudienceFunctionKind.Action);
    /// <summary>The list of the saved searches of the administration (visuel/listes/liste-par-liste.md).</summary>
    public static readonly AudienceFunction AdminSavedSearches = new("admin.saved-searches", AudienceFunctionKind.Screen);

    // The actions of the list, each a request of the list whose parameters are its criteria (Lists/SavedSearchListQuery.cs).

    public static readonly AudienceFunction AdminSavedSearchesSearch = new("admin.saved-searches.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSavedSearchesFilter = new("admin.saved-searches.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSavedSearchesInitial = new("admin.saved-searches.initial", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminSavedSearchesPage = new("admin.saved-searches.page", AudienceFunctionKind.Action);

    /// <summary>The dialog of the deletion of a saved search, opened from its row.</summary>
    public static readonly AudienceFunction AdminSavedSearchesDeletion = new("admin.saved-searches.deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a saved search, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminSavedSearchesDeleted = new("admin.saved-searches.deleted", AudienceFunctionKind.Action);

    /// <summary>The page of the editions and purchase intents of an album, with the album it presents (visuel/editions-album/contenu.md).</summary>
    public static readonly AudienceFunction AdminAlbumEditions = new("admin.album-editions", AudienceFunctionKind.Screen);

    // The actions of the page: a dialog opened, a request of the page whose parameters are the dialog
    // (Navigation/AlbumEditionsQuery.cs), or a write done.
    /// <summary>The dialog of the deletion of an edition, opened from its row.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsEditionDeletion = new("admin.album-editions.edition-deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of an edition, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsEditionDeleted = new("admin.album-editions.edition-deleted", AudienceFunctionKind.Action);

    /// <summary>The dialog of the removal of an intent, opened from its row.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsIntentRemoval = new("admin.album-editions.intent-removal", AudienceFunctionKind.Action);

    /// <summary>The removal of an intent, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsIntentRemoved = new("admin.album-editions.intent-removed", AudienceFunctionKind.Action);

    /// <summary>The dialog of the conversion of an intent on an edition into one on the whole album, opened from its row.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsIntentConversion =
        new("admin.album-editions.intent-conversion", AudienceFunctionKind.Action);

    /// <summary>The conversion of an intent on an edition into one on the whole album, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsIntentConverted =
        new("admin.album-editions.intent-converted", AudienceFunctionKind.Action);

    /// <summary>
    /// The dialog of the move of an edition, or of an intent on an edition with it, to another album, opened from its row, with the
    /// search of the album, then its confirmation.
    /// </summary>
    public static readonly AudienceFunction AdminAlbumEditionsEditionMove = new("admin.album-editions.edition-move", AudienceFunctionKind.Action);

    /// <summary>The move of an edition to another album, once confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsEditionMoved = new("admin.album-editions.edition-moved", AudienceFunctionKind.Action);

    /// <summary>A new intent on the whole album, set at once from the choice of the new intents.</summary>
    public static readonly AudienceFunction AdminAlbumEditionsAlbumIntentSet = new("admin.album-editions.album-intent-set", AudienceFunctionKind.Action);

    /// <summary>The entry form of an owned edition, with the edition it presents (visuel/saisie-edition/contenu.md).</summary>
    public static readonly AudienceFunction AdminEditionForm = new("admin.edition-form", AudienceFunctionKind.Screen);

    /// <summary>The entry form of a new owned edition, with the album it is added to.</summary>
    public static readonly AudienceFunction AdminNewEditionForm = new("admin.edition-form.new", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The creation of an owned edition, with the edition created.</summary>
    public static readonly AudienceFunction AdminEditionCreated = new("admin.edition-form.created", AudienceFunctionKind.Action);

    /// <summary>The saving of the modification of an owned edition, with the edition saved.</summary>
    public static readonly AudienceFunction AdminEditionSaved = new("admin.edition-form.saved", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, an edition modified meanwhile, with the edition.</summary>
    public static readonly AudienceFunction AdminEditionChanges = new("admin.edition-form.changes", AudienceFunctionKind.Action);

    /// <summary>The creation of a publisher on the spot, from the form of an owned edition.</summary>
    public static readonly AudienceFunction AdminEditionPublisherCreated = new("admin.edition-form.publisher-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a collection of the publisher on the spot, from the form of an owned edition.</summary>
    public static readonly AudienceFunction AdminEditionCollectionCreated = new("admin.edition-form.collection-created", AudienceFunctionKind.Action);

    /// <summary>The entry form of the edition a purchase intent targets, with the intent it presents.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentForm = new("admin.purchase-intent-form", AudienceFunctionKind.Screen);

    /// <summary>The entry form of a new purchase intent on a new edition, with the album it is set on.</summary>
    public static readonly AudienceFunction AdminNewPurchaseIntentForm = new("admin.purchase-intent-form.new", AudienceFunctionKind.Screen);

    /// <summary>The creation of a purchase intent on a new edition, with the album it is set on.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentCreated = new("admin.purchase-intent-form.created", AudienceFunctionKind.Action);

    /// <summary>The saving of the edition a purchase intent targets, with the intent.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentSaved = new("admin.purchase-intent-form.saved", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the edition a purchase intent targets modified meanwhile, with the intent.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentChanges = new("admin.purchase-intent-form.changes", AudienceFunctionKind.Action);

    /// <summary>The creation of a publisher on the spot, from the form of the edition a purchase intent targets.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentPublisherCreated =
        new("admin.purchase-intent-form.publisher-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a collection of the publisher on the spot, from the form of the edition a purchase intent targets.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentCollectionCreated =
        new("admin.purchase-intent-form.collection-created", AudienceFunctionKind.Action);

    // The visuals of the edition, written as soon as they are added, ordered, retyped or deleted (visuel/saisie-edition/contenu.md),
    // each with the visual concerned, or the edition for an arrangement.

    /// <summary>A visual added to an owned edition, with the visual.</summary>
    public static readonly AudienceFunction AdminEditionVisualAdded = new("admin.edition-form.visual-added", AudienceFunctionKind.Action);

    /// <summary>The visuals of an owned edition ordered anew, with the edition.</summary>
    public static readonly AudienceFunction AdminEditionVisualsArranged = new("admin.edition-form.visuals-arranged", AudienceFunctionKind.Action);

    /// <summary>The type of a visual of an owned edition changed, with the visual.</summary>
    public static readonly AudienceFunction AdminEditionVisualTypeChanged = new("admin.edition-form.visual-type-changed", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of an owned edition asked, its confirmation shown, with the visual.</summary>
    public static readonly AudienceFunction AdminEditionVisualDeletion = new("admin.edition-form.visual-deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of an owned edition, once confirmed and done, with the visual.</summary>
    public static readonly AudienceFunction AdminEditionVisualDeleted = new("admin.edition-form.visual-deleted", AudienceFunctionKind.Action);

    /// <summary>A visual added to the edition a purchase intent targets, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentVisualAdded = new("admin.purchase-intent-form.visual-added", AudienceFunctionKind.Action);

    /// <summary>The visuals of the edition a purchase intent targets ordered anew, with the edition.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentVisualsArranged =
        new("admin.purchase-intent-form.visuals-arranged", AudienceFunctionKind.Action);

    /// <summary>The type of a visual of the edition a purchase intent targets changed, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentVisualTypeChanged =
        new("admin.purchase-intent-form.visual-type-changed", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the edition a purchase intent targets asked, its confirmation shown, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentVisualDeletion =
        new("admin.purchase-intent-form.visual-deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the edition a purchase intent targets, once confirmed and done, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentVisualDeleted =
        new("admin.purchase-intent-form.visual-deleted", AudienceFunctionKind.Action);

    /// <summary>
    /// The confirmation of the purchase that realizes a purchase intent, with the intent it presents
    /// (fonctionnel/regles-metier/intention-d-acquisition.md#réalisation-dune-intention).
    /// </summary>
    public static readonly AudienceFunction AdminPurchaseConfirmation = new("admin.purchase-confirmation", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The purchase confirmed, with the intent it realizes.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmed = new("admin.purchase-confirmation.confirmed", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the album of the intent modified meanwhile, with the intent.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationChanges = new("admin.purchase-confirmation.changes", AudienceFunctionKind.Action);

    /// <summary>The creation of a publisher on the spot, from the confirmation of a purchase.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationPublisherCreated =
        new("admin.purchase-confirmation.publisher-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a collection of the publisher on the spot, from the confirmation of a purchase.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationCollectionCreated =
        new("admin.purchase-confirmation.collection-created", AudienceFunctionKind.Action);

    /// <summary>A visual added to the edition acquired, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationVisualAdded =
        new("admin.purchase-confirmation.visual-added", AudienceFunctionKind.Action);

    /// <summary>The visuals of the edition acquired ordered anew, with the edition.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationVisualsArranged =
        new("admin.purchase-confirmation.visuals-arranged", AudienceFunctionKind.Action);

    /// <summary>The type of a visual of the edition acquired changed, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationVisualTypeChanged =
        new("admin.purchase-confirmation.visual-type-changed", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the edition acquired asked, its confirmation shown, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationVisualDeletion =
        new("admin.purchase-confirmation.visual-deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the edition acquired, once confirmed and done, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseConfirmationVisualDeleted =
        new("admin.purchase-confirmation.visual-deleted", AudienceFunctionKind.Action);

    /// <summary>
    /// The conversion of a purchase intent on the whole album into an intent on a new edition, with the intent it presents
    /// (fonctionnel/regles-metier/intention-d-acquisition.md).
    /// </summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversion = new("admin.purchase-intent-conversion", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page.

    /// <summary>The intent converted into an intent on the new edition, with the intent converted.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConverted = new("admin.purchase-intent-conversion.converted", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the album of the intent modified meanwhile, with the intent.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionChanges =
        new("admin.purchase-intent-conversion.changes", AudienceFunctionKind.Action);

    /// <summary>The creation of a publisher on the spot, from the conversion of an intent into one on an edition.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionPublisherCreated =
        new("admin.purchase-intent-conversion.publisher-created", AudienceFunctionKind.Action);

    /// <summary>The creation of a collection of the publisher on the spot, from the conversion of an intent into one on an edition.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionCollectionCreated =
        new("admin.purchase-intent-conversion.collection-created", AudienceFunctionKind.Action);

    /// <summary>A visual added to the new edition targeted, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionVisualAdded =
        new("admin.purchase-intent-conversion.visual-added", AudienceFunctionKind.Action);

    /// <summary>The visuals of the new edition targeted ordered anew.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionVisualsArranged =
        new("admin.purchase-intent-conversion.visuals-arranged", AudienceFunctionKind.Action);

    /// <summary>The type of a visual of the new edition targeted changed, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionVisualTypeChanged =
        new("admin.purchase-intent-conversion.visual-type-changed", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the new edition targeted asked, its confirmation shown, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionVisualDeletion =
        new("admin.purchase-intent-conversion.visual-deletion", AudienceFunctionKind.Action);

    /// <summary>The deletion of a visual of the new edition targeted, once confirmed and done, with the visual.</summary>
    public static readonly AudienceFunction AdminPurchaseIntentConversionVisualDeleted =
        new("admin.purchase-intent-conversion.visual-deleted", AudienceFunctionKind.Action);

    /// <summary>
    /// The entry form of the setting of the application (modele-metier/parametrage-de-l-application.md), a single record, which
    /// it presents without designating it.
    /// </summary>
    public static readonly AudienceFunction AdminSettings = new("admin.settings", AudienceFunctionKind.Screen);

    // The actions of the form, interactive, each recorded in the visit of the prerendering of its page, without parameter: the
    // setting is a single record.

    /// <summary>The saving of the modification of the setting.</summary>
    public static readonly AudienceFunction AdminSettingsSaved = new("admin.settings.saved", AudienceFunctionKind.Action);

    /// <summary>The changes of the user shown, the setting having been modified in the meantime.</summary>
    public static readonly AudienceFunction AdminSettingsChanges = new("admin.settings.changes", AudienceFunctionKind.Action);

    /// <summary>
    /// The merge of two genres (visuel/fusion/fusion-de-deux-fiches.md), reached from the dialog of the list, which it presents
    /// without designating the genres.
    /// </summary>
    public static readonly AudienceFunction AdminGenreMerge = new("admin.genre-merge", AudienceFunctionKind.Screen);

    // The merge, interactive, recorded in the visit of the prerendering of its page, once done.

    /// <summary>The merge of the two genres, confirmed and done.</summary>
    public static readonly AudienceFunction AdminGenreMerged = new("admin.genre-merge.merged", AudienceFunctionKind.Action);

    /// <summary>The merge of two authors, as that of two genres.</summary>
    public static readonly AudienceFunction AdminAuthorMerge = new("admin.author-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two authors, confirmed and done.</summary>
    public static readonly AudienceFunction AdminAuthorMerged = new("admin.author-merge.merged", AudienceFunctionKind.Action);

    /// <summary>The merge of two publishers and of their homonymous collections, as that of two genres.</summary>
    public static readonly AudienceFunction AdminPublisherMerge = new("admin.publisher-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two publishers, confirmed and done.</summary>
    public static readonly AudienceFunction AdminPublisherMerged = new("admin.publisher-merge.merged", AudienceFunctionKind.Action);

    /// <summary>The merge of two series, as that of two genres.</summary>
    public static readonly AudienceFunction AdminTwoSeriesMerge = new("admin.series-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two series, confirmed and done.</summary>
    public static readonly AudienceFunction AdminTwoSeriesMerged = new("admin.series-merge.merged", AudienceFunctionKind.Action);

    /// <summary>The merge of two universes and of their homonymous sub-universes, as that of two genres.</summary>
    public static readonly AudienceFunction AdminUniverseMerge = new("admin.universe-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two universes, confirmed and done.</summary>
    public static readonly AudienceFunction AdminUniverseMerged = new("admin.universe-merge.merged", AudienceFunctionKind.Action);
    /// <summary>The merge of two albums, as that of two genres.</summary>
    public static readonly AudienceFunction AdminAlbumMerge = new("admin.album-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two albums, confirmed and done.</summary>
    public static readonly AudienceFunction AdminAlbumMerged = new("admin.album-merge.merged", AudienceFunctionKind.Action);

    /// <summary>The merge of two editions, as that of two genres.</summary>
    public static readonly AudienceFunction AdminEditionMerge = new("admin.edition-merge", AudienceFunctionKind.Screen);

    /// <summary>The merge of the two editions, confirmed and done.</summary>
    public static readonly AudienceFunction AdminEditionMerged = new("admin.edition-merge.merged", AudienceFunctionKind.Action);

    /// <summary>A visual of one of the two editions shown in the viewer, with the visual: the one of a thumbnail, the previous or the next.</summary>
    public static readonly AudienceFunction AdminEditionMergeVisual = new("admin.edition-merge.visual", AudienceFunctionKind.Action);

    // The merge pursued with a record the dialog of the list proposes from its opening, rather than with one its search found
    // (fonctionnel/regles-metier/fusion-des-fiches.md, fiches pressenties): an action of the list, recorded by the merge it
    // leads to, whose address says so, before its screen.

    /// <summary>The merge of an album pursued with an album the dialog proposed, with the album.</summary>
    public static readonly AudienceFunction AdminAlbumsMergeSuggested = new("admin.albums.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of a series pursued with a series the dialog proposed, with the series.</summary>
    public static readonly AudienceFunction AdminSeriesMergeSuggested = new("admin.series.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of an author pursued with an author the dialog proposed, with the author.</summary>
    public static readonly AudienceFunction AdminAuthorsMergeSuggested = new("admin.authors.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of a publisher pursued with a publisher the dialog proposed, with the publisher.</summary>
    public static readonly AudienceFunction AdminPublishersMergeSuggested = new("admin.publishers.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of an edition pursued with an edition the dialog proposed, with the edition.</summary>
    public static readonly AudienceFunction AdminEditionsMergeSuggested = new("admin.editions.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of a genre pursued with a genre the dialog proposed, with the genre.</summary>
    public static readonly AudienceFunction AdminGenresMergeSuggested = new("admin.genres.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The merge of a universe pursued with a universe the dialog proposed, with the universe.</summary>
    public static readonly AudienceFunction AdminUniversesMergeSuggested = new("admin.universes.merge.suggested", AudienceFunctionKind.Action);

    /// <summary>The whole change log (visuel/journal/journal-des-modifications.md).</summary>
    public static readonly AudienceFunction AdminChangeLog = new("admin.change-log", AudienceFunctionKind.Screen);

    // The actions of the change log, each a request of it whose parameters are its criteria (Lists/ChangeLogQuery.cs); the
    // history of one record is one of its filters.

    public static readonly AudienceFunction AdminChangeLogSearch = new("admin.change-log.search", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminChangeLogFilter = new("admin.change-log.filter", AudienceFunctionKind.Action);

    public static readonly AudienceFunction AdminChangeLogPage = new("admin.change-log.page", AudienceFunctionKind.Action);

    public static readonly IReadOnlyList<AudienceFunction> Followed =
    [
        AlbumRecord, AlbumRecordVisual,
        Albums, AlbumsSearch, AlbumsFilter, AlbumsInitial, AlbumsPage,
        SeriesRecord, SeriesList, SeriesListSearch, SeriesListFilter, SeriesListInitial, SeriesListPage, AuthorRecord, UniverseRecord,
        Authors, AuthorsSearch, AuthorsFilter, AuthorsInitial, AuthorsPage,
        PurchaseIntents, PurchaseIntentsSearch, PurchaseIntentsFilter, PurchaseIntentsInitial, PurchaseIntentsPage,
        Search, SearchQuery, AdvancedSearch, AdvancedSearchQuery, AdvancedSearchPage, AdvancedSearchOptimized, AdvancedSearchSaving, AdvancedSearchSavedSearch,
        SavedSearchReplay, SavedSearchReplayQuery, SavedSearchReplayPage, SavedSearchTemplate, AdminSavedSearch, AdminNewSavedSearch, AdminSavedSearchCreated, AdminSavedSearchSaved, AdminSearch, AdminSearchQuery, AdminLogin, AdminSignedIn, AdminSignedOut, AudienceInformation, AudienceOppositionWithdrawn, AdminAlbums,
        AdminAlbumsSearch, AdminAlbumsFilter, AdminAlbumsInitial, AdminAlbumsPage, AdminAlbumsDeletion, AdminAlbumsDeleted, AdminAlbumsMerge,
        AdminAlbum, AdminNewAlbum, AdminAlbumCreated, AdminAlbumSaved, AdminAlbumAuthorCreated, AdminAlbumGenreCreated, AdminAlbumUniverseCreated, AdminAlbumSeriesCreated,
        AdminAlbumChanges,
        AdminSeries, AdminSeriesSearch, AdminSeriesFilter, AdminSeriesInitial, AdminSeriesPage, AdminSeriesDeletion, AdminSeriesDeleted,
        AdminSeriesMerge, AdminSeriesForm, AdminNewSeriesForm, AdminSeriesCreated, AdminSeriesSaved, AdminSeriesAuthorCreated,
        AdminSeriesGenreCreated, AdminSeriesUniverseCreated, AdminSeriesPublisherCreated, AdminSeriesCollectionCreated, AdminSeriesChanges, AdminAuthors, AdminAuthorsSearch, AdminAuthorsInitial, AdminAuthorsPage, AdminAuthorsDeletion, AdminAuthorsDeleted,
        AdminAuthorsMerge, AdminAuthorsEdit, AdminAuthorsNew, AdminAuthorSaved, AdminAuthorCreated, AdminPublishers, AdminPublishersSearch, AdminPublishersInitial, AdminPublishersPage, AdminPublishersDeletion, AdminPublishersDeleted,
        AdminPublishersMerge, AdminPublisherForm, AdminNewPublisherForm, AdminPublisherCreated, AdminPublisherSaved, AdminPublisherChanges,
        AdminEditions, AdminEditionsSearch, AdminEditionsInitial, AdminEditionsFilter, AdminEditionsPage, AdminEditionsDeletion,
        AdminEditionsDeleted, AdminEditionsMerge, AdminEditionsMove, AdminEditionsMoved, AdminInvalidIsbns, AdminInvalidIsbnsSearch, AdminInvalidIsbnsInitial, AdminInvalidIsbnsFilter,
        AdminInvalidIsbnsPage, AdminInvalidIsbnCorrected, AdminInvalidIsbnAccepted, AdminInvalidIsbnRevoked, AdminPurchaseIntents, AdminPurchaseIntentsSearch, AdminPurchaseIntentsFilter, AdminPurchaseIntentsInitial, AdminPurchaseIntentsPage,
        AdminPurchaseIntentsRemoval, AdminPurchaseIntentsRemoved, AdminPurchaseIntentsConversion, AdminPurchaseIntentsConverted, AdminGenres, AdminGenresSearch, AdminGenresInitial, AdminGenresPage, AdminGenresDeletion,
        AdminGenresDeleted, AdminGenresMerge, AdminGenresEdit, AdminGenresNew, AdminGenreSaved, AdminGenreCreated, AdminUniverses,
        AdminUniversesSearch, AdminUniversesPage, AdminUniversesDeletion, AdminUniversesDeleted, AdminUniversesMerge, AdminUniversesEdit,
        AdminUniversesNew, AdminUniverseSaved, AdminUniverseCreated, AdminUniverseParentCreated, AdminSavedSearches, AdminSavedSearchesSearch, AdminSavedSearchesFilter, AdminSavedSearchesInitial, AdminSavedSearchesPage, AdminSavedSearchesDeletion, AdminSavedSearchesDeleted, AdminAlbumEditions, AdminAlbumEditionsEditionDeletion,
        AdminAlbumEditionsEditionDeleted, AdminAlbumEditionsIntentRemoval, AdminAlbumEditionsIntentRemoved, AdminAlbumEditionsIntentConversion,
        AdminAlbumEditionsIntentConverted, AdminAlbumEditionsEditionMove, AdminAlbumEditionsEditionMoved,
        AdminAlbumEditionsAlbumIntentSet, AdminEditionForm, AdminNewEditionForm, AdminEditionCreated, AdminEditionSaved, AdminEditionChanges,
        AdminEditionPublisherCreated, AdminEditionCollectionCreated, AdminPurchaseIntentForm, AdminNewPurchaseIntentForm,
        AdminPurchaseIntentCreated, AdminPurchaseIntentSaved, AdminPurchaseIntentChanges, AdminPurchaseIntentPublisherCreated,
        AdminPurchaseIntentCollectionCreated,
        AdminEditionVisualAdded, AdminEditionVisualsArranged, AdminEditionVisualTypeChanged, AdminEditionVisualDeletion, AdminEditionVisualDeleted,
        AdminPurchaseIntentVisualAdded, AdminPurchaseIntentVisualsArranged, AdminPurchaseIntentVisualTypeChanged, AdminPurchaseIntentVisualDeletion,
        AdminPurchaseIntentVisualDeleted,
        AdminPurchaseConfirmation, AdminPurchaseConfirmed, AdminPurchaseConfirmationChanges, AdminPurchaseConfirmationPublisherCreated,
        AdminPurchaseConfirmationCollectionCreated, AdminPurchaseConfirmationVisualAdded, AdminPurchaseConfirmationVisualsArranged,
        AdminPurchaseConfirmationVisualTypeChanged, AdminPurchaseConfirmationVisualDeletion, AdminPurchaseConfirmationVisualDeleted,
        AdminPurchaseIntentConversion, AdminPurchaseIntentConverted, AdminPurchaseIntentConversionChanges,
        AdminPurchaseIntentConversionPublisherCreated, AdminPurchaseIntentConversionCollectionCreated, AdminPurchaseIntentConversionVisualAdded,
        AdminPurchaseIntentConversionVisualsArranged, AdminPurchaseIntentConversionVisualTypeChanged, AdminPurchaseIntentConversionVisualDeletion,
        AdminPurchaseIntentConversionVisualDeleted,
        AdminSettings, AdminSettingsSaved, AdminSettingsChanges,
        AdminGenreMerge, AdminGenreMerged, AdminAuthorMerge, AdminAuthorMerged,
        AdminPublisherMerge, AdminPublisherMerged,
        AdminTwoSeriesMerge, AdminTwoSeriesMerged,
        AdminUniverseMerge, AdminUniverseMerged,
        AdminAlbumMerge, AdminAlbumMerged,
        AdminEditionMerge, AdminEditionMerged, AdminEditionMergeVisual,
        AdminAlbumsMergeSuggested, AdminSeriesMergeSuggested, AdminAuthorsMergeSuggested, AdminPublishersMergeSuggested,
        AdminEditionsMergeSuggested, AdminGenresMergeSuggested, AdminUniversesMergeSuggested,
        AdminChangeLog, AdminChangeLogSearch, AdminChangeLogFilter, AdminChangeLogPage,
    ];
}
