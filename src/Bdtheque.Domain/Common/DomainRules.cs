namespace Bdtheque.Domain.Common;

/// <summary>
/// Codes of the business rules a <see cref="DomainRuleViolationException"/> can report. Each
/// value is a public contract — the frontend's localization keys off it — so a code is never
/// renamed or reused for a different rule once published.
/// </summary>
public static class DomainRules
{
    public const string AlbumTitleRequiredWithoutSeries = "Album.TitleRequiredWithoutSeries";
    public const string AlbumManualSortKeyRequiresTitle = "Album.ManualSortKeyRequiresTitle";
    public const string AlbumSortKeyRequired = "Album.SortKeyRequired";
    public const string AlbumVolumeNumberPositive = "Album.VolumeNumberPositive";
    public const string AlbumVolumeRangeBothOrNeither = "Album.VolumeRangeBothOrNeither";
    public const string AlbumVolumeRangeStartPositive = "Album.VolumeRangeStartPositive";
    public const string AlbumVolumeRangeOrder = "Album.VolumeRangeOrder";
    public const string AlbumVolumeRangeOmnibusOnly = "Album.VolumeRangeOmnibusOnly";
    public const string AlbumPublicationMonthRequiresYear = "Album.PublicationMonthRequiresYear";
    public const string AlbumPublicationMonthRange = "Album.PublicationMonthRange";
    public const string AlbumPublicationYearPositive = "Album.PublicationYearPositive";

    public const string PurchaseIntentAlbumAlreadyTargeted = "PurchaseIntent.AlbumAlreadyTargeted";

    /// <summary>
    /// An intent on the whole album while it has an edition, owned or targeted
    /// (fonctionnel/regles-metier/intention-d-acquisition.md): the user then targets a specific edition.
    /// </summary>
    public const string PurchaseIntentAlbumHasEditions = "PurchaseIntent.AlbumHasEditions";
    public const string PurchaseIntentEditionAlreadyTargeted = "PurchaseIntent.EditionAlreadyTargeted";
    public const string PurchaseIntentEditionAlreadyOwned = "PurchaseIntent.EditionAlreadyOwned";

    public const string EditionAlreadyOwned = "Edition.AlreadyOwned";

    public const string AuthorLastNameOrPseudonymRequired = "Author.LastNameOrPseudonymRequired";

    public const string EditionPublisherRequired = "Edition.PublisherRequired";
    public const string EditionPublicationYearPositive = "Edition.PublicationYearPositive";
    public const string EditionPageCountPositive = "Edition.PageCountPositive";
    public const string EditionAcquisitionModeRequired = "Edition.AcquisitionModeRequired";
    public const string EditionAcquisitionAmountCurrencyTogether = "Edition.AcquisitionAmountCurrencyTogether";
    public const string EditionAcquisitionAmountPositive = "Edition.AcquisitionAmountPositive";
    public const string EditionCurrencyCodeInvalid = "Edition.CurrencyCodeInvalid";
    public const string EditionFreeExcludesPrice = "Edition.FreeExcludesPrice";
    public const string EditionFreeExcludesInitialValue = "Edition.FreeExcludesInitialValue";
    public const string EditionPurchaseCannotBeFree = "Edition.PurchaseCannotBeFree";
    public const string EditionInitialValueAmountCurrencyTogether = "Edition.InitialValueAmountCurrencyTogether";
    public const string EditionInitialValueAmountPositive = "Edition.InitialValueAmountPositive";

    /// <summary>
    /// An acquisition amount with more decimals than its currency has (fonctionnel/valorisation/gestion-des-devises.md, précision
    /// d'un montant).
    /// </summary>
    public const string EditionAcquisitionAmountTooPrecise = "Edition.AcquisitionAmountTooPrecise";

    /// <summary>An initial value with more decimals than its currency has.</summary>
    public const string EditionInitialValueAmountTooPrecise = "Edition.InitialValueAmountTooPrecise";

    /// <summary>
    /// An ISBN to correct, or whose error to accept, that has no error (fonctionnel/regles-metier/validation-de-l-isbn.md): no
    /// ISBN, or one whose check digit agrees with it, corrected since the list was read.
    /// </summary>
    public const string EditionIsbnConsistent = "Edition.IsbnConsistent";

    /// <summary>An ISBN to correct that no check character makes consistent: the application supposes no ISBN for it.</summary>
    public const string EditionIsbnNotCorrectable = "Edition.IsbnNotCorrectable";

    /// <summary>
    /// An acquisition price with none of its reference dates known (acquisition date, edition year,
    /// album's first publication), or a write that would clear the last one (fonctionnel/valorisation/gestion-des-devises.md).
    /// </summary>
    public const string EditionAcquisitionPriceReferenceDateRequired = "Edition.AcquisitionPriceReferenceDateRequired";

    /// <summary>
    /// An initial value with none of its reference dates known (edition year, album's first
    /// publication), or a write that would clear the last one (fonctionnel/valorisation/gestion-des-devises.md).
    /// </summary>
    public const string EditionInitialValueReferenceDateRequired = "Edition.InitialValueReferenceDateRequired";

    public const string EditionVisualMediaReferenceRequired = "EditionVisual.MediaReferenceRequired";
    public const string EditionVisualDisplayOrderNotNegative = "EditionVisual.DisplayOrderNotNegative";

    // Upload rules: only the API, which receives the file, can check them
    // (choix-implementation/domaine/visuels-stockage-et-traitement.md), but they remain input the
    // administrator can correct.

    /// <summary>An uploaded file that does not decode as an image of a supported format (JPEG, PNG, WebP, GIF).</summary>
    public const string EditionVisualFileNotSupportedImage = "EditionVisual.FileNotSupportedImage";

    /// <summary>An uploaded file heavier than the maximum size the API accepts.</summary>
    public const string EditionVisualFileTooLarge = "EditionVisual.FileTooLarge";

    /// <summary>
    /// An uploaded image whose dimensions exceed what the API decodes: the memory of the decoding is
    /// bounded by its pixels, not by the weight of the file.
    /// </summary>
    public const string EditionVisualImageDimensionsTooLarge = "EditionVisual.ImageDimensionsTooLarge";

    /// <summary>
    /// A visual waiting for the saving of its edition, kept no longer (choix-implementation/domaine/visuels-stockage-et-traitement.md,
    /// Zone d'attente): its file is to be added again.
    /// </summary>
    public const string EditionVisualPendingExpired = "EditionVisual.PendingExpired";

    public const string GenreLabelRequired = "Genre.LabelRequired";

    public const string PublisherNameRequired = "Publisher.NameRequired";
    public const string PublisherWebsiteInvalid = "Publisher.WebsiteInvalid";

    /// <summary>A publisher collection used with a publisher it does not belong to (edition or series template).</summary>
    public const string PublisherCollectionNotOfPublisher = "PublisherCollection.NotOfPublisher";
    public const string PublisherCollectionNameRequired = "PublisherCollection.NameRequired";

    /// <summary>
    /// A collection removed from the form of its publisher while editions, series templates or saved searches reference it
    /// (fonctionnel/regles-metier/suppression-des-entites.md): checked by the API, which alone sees the other records.
    /// </summary>
    public const string PublisherCollectionInUse = "PublisherCollection.InUse";

    // Uniqueness rules: enforced by unique indexes, since the domain cannot see the other rows. The
    // API translates the violation of each index into its code (see Bdtheque.Api's UniqueIndexRules).
    // A name is unique regardless of case and accents, within its publisher for a collection and within its
    // parent for a universe (modele-metier/).
    public const string GenreLabelAlreadyUsed = "Genre.LabelAlreadyUsed";
    public const string AuthorDisplayNameAlreadyUsed = "Author.DisplayNameAlreadyUsed";
    public const string PublisherNameAlreadyUsed = "Publisher.NameAlreadyUsed";
    public const string PublisherCollectionNameAlreadyUsed = "PublisherCollection.NameAlreadyUsed";
    public const string UniverseNameAlreadyUsed = "Universe.NameAlreadyUsed";

    /// <summary>
    /// The same rule as <see cref="UniverseNameAlreadyUsed"/>, for a universe at the top of the hierarchy: the universes
    /// without parent are siblings, whose names its message speaks of, rather than those of a parent.
    /// </summary>
    public const string UniverseTopLevelNameAlreadyUsed = "Universe.TopLevelNameAlreadyUsed";

    /// <summary>The same author credited twice with the same role on an album, or on a series template.</summary>
    public const string ContributionAlreadyCredited = "Contribution.AlreadyCredited";

    public const string SeriesTitleRequired = "Series.TitleRequired";
    public const string SeriesSortKeyRequired = "Series.SortKeyRequired";
    public const string SeriesTheoreticalVolumeCountPositive = "Series.TheoreticalVolumeCountPositive";

    public const string UniverseNameRequired = "Universe.NameRequired";

    /// <summary>A universe set as its own ancestor, directly (own parent) or through its descendants.</summary>
    public const string UniverseHierarchyCycle = "Universe.HierarchyCycle";

    /// <summary>
    /// A text longer than its column (the persistence limit of every text field of the model): the
    /// database enforces it and the API translates the violation, like a uniqueness rule.
    /// </summary>
    public const string TextTooLong = "Text.TooLong";

    /// <summary>
    /// A deletion refused because other records still reference the deleted one
    /// (fonctionnel/regles-metier/suppression-des-entites.md); the error carries the impact naming them.
    /// </summary>
    public const string DeletionBlockedByReferences = "Deletion.BlockedByReferences";

    /// <summary>
    /// A criterion of the advanced search left without the value its comparison needs
    /// (fonctionnel/recherche-avancee/recherche-avancee.md), e.g. an empty text: the user fills it in.
    /// </summary>
    public const string AdvancedSearchValueMissing = "AdvancedSearch.ValueMissing";

    /// <summary>
    /// A nested group of the advanced search left without condition (fonctionnel/recherche-avancee/combinaison-des-criteres.md), e.g. a
    /// group « au moins une » whose last condition was removed: the user adds a condition to it or removes it, as a value left missing
    /// (decision of the user, #763). The root without condition remains, the search then running on every record, as the conditions of
    /// a linked record left without any, a link without condition.
    /// </summary>
    public const string AdvancedSearchGroupEmpty = "AdvancedSearch.GroupEmpty";

    /// <summary>
    /// A number of related records compared so that it says « au moins un » (e.g. « supérieur ou égal à 1 », « différent de 0 »),
    /// which the link without a number says, a same thing being said one way only
    /// (fonctionnel/recherche-avancee/liens-entre-entites.md): the user gives no number.
    /// </summary>
    public const string AdvancedSearchCountSaysAtLeastOne = "AdvancedSearch.CountSaysAtLeastOne";

    /// <summary>
    /// A number of related records compared so that it says « aucun » (e.g. « égal à 0 », « inférieur à 1 »), which the NOT of the
    /// link without a number says, a same thing being said one way only (fonctionnel/recherche-avancee/liens-entre-entites.md):
    /// the user puts the link in a group « aucune des conditions suivantes ».
    /// </summary>
    public const string AdvancedSearchCountSaysNone = "AdvancedSearch.CountSaysNone";

    public const string SavedSearchNameRequired = "SavedSearch.NameRequired";

    /// <summary>
    /// A name already given to another saved search, ignoring case and accents
    /// (modele-metier/recherche-enregistree.md): the database enforces it, as the label of a genre.
    /// </summary>
    public const string SavedSearchNameAlreadyUsed = "SavedSearch.NameAlreadyUsed";

    /// <summary>
    /// A saved search designating a purchase intent (fonctionnel/recherche-avancee/recherches-enregistrees.md): an intent is
    /// only the wish to acquire another record, which a saved search designates instead.
    /// </summary>
    public const string SavedSearchPurchaseIntentDesignated = "SavedSearch.PurchaseIntentDesignated";

    /// <summary>
    /// A write removing a record that a saved search designates, other than its deletion (e.g. a contribution
    /// removed from the form of its album): refused as the deletion would be
    /// (fonctionnel/regles-metier/suppression-des-entites.md), the database enforcing it.
    /// </summary>
    public const string SavedSearchDesignatedRecordRemoved = "SavedSearch.DesignatedRecordRemoved";
}
