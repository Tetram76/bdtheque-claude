using Bdtheque.Currencies;
using Bdtheque.Domain.Common;
using Bdtheque.Domain.Entities.Common;
using Bdtheque.Domain.Enums;

namespace Bdtheque.Domain.Entities;

/// <summary>
/// A published manifestation of an album (Édition): format, publisher, and — when the
/// acquisition mode is set — the data that makes it part of the user's collection (see
/// fonctionnel/regles-metier/appartenance-a-la-collection.md).
/// </summary>
public sealed class Edition : EntityBase
{
    public Guid AlbumId { get; private set; }
    public Album Album { get; private set; } = null!;

    public Guid PublisherId { get; private set; }
    public Publisher Publisher { get; private set; } = null!;
    public Guid? PublisherCollectionId { get; private set; }
    public PublisherCollection? PublisherCollection { get; private set; }

    public int? PublicationYear { get; private set; }
    public string? Isbn { get; private set; }

    /// <summary>
    /// The ISBN whose inconsistent check digit the user accepted (modele-metier/edition.md): the edition is no error to correct
    /// while its ISBN is this one. Never entered on the form of the edition.
    /// </summary>
    public string? AcceptedIsbn { get; private set; }

    public BindingType? Binding { get; private set; }
    public BookOrientation? Orientation { get; private set; }
    public ReadingDirection? ReadingDirection { get; private set; }
    public EditionFormat? Format { get; private set; }
    public int? PageCount { get; private set; }
    public EditionCategory? Category { get; private set; }
    public bool IsDedicated { get; private set; }
    public bool IsColor { get; private set; } = true;
    public EditionCondition? Condition { get; private set; }

    public AcquisitionMode? AcquisitionMode { get; private set; }
    public bool IsSecondHand { get; private set; }
    public DateOnly? AcquisitionDate { get; private set; }
    public decimal? AcquisitionAmount { get; private set; }
    public string? AcquisitionCurrency { get; private set; }
    public bool IsFree { get; private set; }
    public decimal? InitialValueAmount { get; private set; }
    public string? InitialValueCurrency { get; private set; }

    // When the edition became owned, null until then (modele-metier/edition.md): always known for an
    // owned edition, unlike its optional acquisition date, and later than its creation for an edition
    // first targeted by an intent. Set on save, never entered (BdthequeDbContext), like the creation date; only the merge of two
    // editions gives it another one, the entry of the edition whose acquisition it takes (TakeAcquisitionOf).
    public DateTimeOffset? EnteredCollectionAt { get; private set; }

    public string? PersonalReference { get; private set; }
    public string? PersonalNotes { get; private set; }

    // Read-only from outside: a visual is only ever created through AddVisual, so it can never
    // be moved to another edition. Enumerate it through GetOrderedVisuals for display.
    private readonly List<EditionVisual> _visuals = [];
    public IReadOnlyCollection<EditionVisual> Visuals => _visuals;

    // The days the edition was in the spotlight of the dashboard, which the draw alone inserts: read only.
    private readonly List<EditionSpotlight> _spotlights = [];
    public IReadOnlyCollection<EditionSpotlight> Spotlights => _spotlights;

    // EF Core parameterless constructor
    private Edition() { }

    /// <summary>Creates an edition of <paramref name="album"/>, not owned until its acquisition is recorded.</summary>
    public Edition(Album album, Publisher? publisher)
    {
        SetPublisher(publisher, null);

        Album = album;
        AlbumId = album.Id;
        album.Register(this);
    }

    /// <summary>
    /// Passes the edition to <paramref name="album"/>, with its identity, its visuals and its history, as the merge of two albums
    /// (<see cref="Album.TakeEditionsOf"/>), of two editions (<see cref="Album.MergeEditions"/>) or its move
    /// (<see cref="Album.MoveEdition"/>) does, the only ways for an edition to change albums.
    /// </summary>
    internal void MoveTo(Album album)
    {
        Album = album;
        AlbumId = album.Id;
    }

    /// <summary>
    /// Sets the publisher and, optionally, a publisher collection, as a single atomic
    /// operation: a collection can only be set together with the publisher it belongs to
    /// (modele-metier/edition.md). The publisher is required, a form left without one being an
    /// input mistake.
    /// </summary>
    public void SetPublisher(Publisher? publisher, PublisherCollection? collection)
    {
        if (publisher is null)
            throw new DomainRuleViolationException(DomainRules.EditionPublisherRequired, "An edition must have a publisher.", this, nameof(PublisherId));
        if (collection is not null && collection.PublisherId != publisher.Id)
            throw new DomainRuleViolationException(
                DomainRules.PublisherCollectionNotOfPublisher, "The publisher collection must belong to the given publisher.", this,
                nameof(PublisherCollectionId));

        Publisher = publisher;
        PublisherId = publisher.Id;
        PublisherCollection = collection;
        PublisherCollectionId = collection?.Id;
    }

    // Only reachable through Album.TransferPublisher, the album seeing all its editions.
    internal void TransferPublisher(PublisherMerge merge)
    {
        if (merge.Concerns(PublisherId, PublisherCollectionId))
            SetPublisher(merge.Kept, merge.CollectionReplacing(PublisherCollectionId, PublisherCollection));
    }

    /// <summary>
    /// Sets the edition year alone, which must leave every amount with a reference date. A form,
    /// which may at once replace the edition year by the acquisition date as reference date of the
    /// price, goes through <see cref="SetPublicationYearAndAcquisition"/>.
    /// </summary>
    public void SetPublicationYear(int? year)
    {
        EnsurePublicationYearPositive(year);
        EnsureAmountsDated(AcquisitionAmount, InitialValueAmount, AcquisitionDate, year, IsAlbumDated);
        PublicationYear = year;
    }

    /// <summary>
    /// Sets the edition year, the acquisition and the value together, as the form sends them: the
    /// edition year and the acquisition date are both reference dates of the price, so that writing
    /// them one after the other would fail in one order or the other. Nothing is changed if any of
    /// them is refused.
    /// </summary>
    /// <remarks>
    /// An edition is acquired through <see cref="Album.RecordAcquisition(Edition, EditionAcquisition)"/>
    /// only, and an owned edition stays owned until deleted: a bought edition never becomes an
    /// intent again (fonctionnel/regles-metier/intention-d-acquisition.md).
    /// </remarks>
    public void SetPublicationYearAndAcquisition(int? publicationYear, EditionAcquisition acquisition)
    {
        // Acquiring may realize an intent on this edition or on its album, which only the album
        // aggregate sees: a programming error to reach it from here.
        if (AcquisitionMode is null && acquisition.Mode is not null)
            throw new InvalidOperationException(
                "An edition is acquired through Album.RecordAcquisition, which realizes the intents it satisfies.");
        if (AcquisitionMode is not null && acquisition.Mode is null)
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionModeRequired, "An owned edition keeps an acquisition mode until it is deleted.", this,
                nameof(AcquisitionMode));
        EnsureValid(acquisition, publicationYear);

        PublicationYear = publicationYear;
        Apply(acquisition);
    }

    /// <summary>
    /// Stores the ISBN as entered, its check character in capitals (<see cref="IsbnText"/>), without rejecting an incorrect check digit: validation is
    /// advisory only (fonctionnel/regles-metier/validation-de-l-isbn.md) — see <see cref="IsbnChecksumValidator"/>
    /// for the non-blocking check a caller should run to warn the user.
    /// </summary>
    /// <remarks>An acceptance holds for the ISBN accepted: another ISBN ends it.</remarks>
    public void SetIsbn(string? isbn)
    {
        var normalized = IsbnText.Normalize(isbn);
        if (normalized != Isbn)
            AcceptedIsbn = null;
        Isbn = normalized;
    }

    /// <summary>
    /// Puts the ISBN the application supposes in place of the ISBN entered (fonctionnel/regles-metier/validation-de-l-isbn.md,
    /// Corriger): its check character computed again.
    /// </summary>
    public void CorrectIsbn()
    {
        EnsureIsbnInconsistent();
        SetIsbn(IsbnChecksumValidator.Corrected(Isbn)
                ?? throw new DomainRuleViolationException(
                    DomainRules.EditionIsbnNotCorrectable, "No check character makes the ISBN consistent.", this, nameof(Isbn)));
    }

    /// <summary>
    /// Accepts the ISBN as it is, its check digit inconsistent (fonctionnel/regles-metier/validation-de-l-isbn.md, Accepter
    /// l'erreur): the edition is no longer an error to correct.
    /// </summary>
    public void AcceptIsbnError()
    {
        EnsureIsbnInconsistent();
        AcceptedIsbn = Isbn;
    }

    /// <summary>Makes the error of the ISBN one to correct again (Ne plus accepter l'erreur).</summary>
    public void RevokeIsbnErrorAcceptance() => AcceptedIsbn = null;

    private void EnsureIsbnInconsistent()
    {
        if (IsbnChecksumValidator.IsValid(Isbn) || Isbn is null)
            throw new DomainRuleViolationException(
                DomainRules.EditionIsbnConsistent, "The ISBN has no inconsistent check digit.", this, nameof(Isbn));
    }

    public void SetPageCount(int? count)
    {
        if (count is <= 0)
            throw new DomainRuleViolationException(
                DomainRules.EditionPageCountPositive, "Page count must be positive when specified.", this, nameof(PageCount));
        PageCount = count;
    }

    public void SetBinding(BindingType? binding)
    {
        if (binding is not null)
            EnumGuard.EnsureDefined(binding.Value, nameof(binding));
        Binding = binding;
    }

    public void SetOrientation(BookOrientation? orientation)
    {
        if (orientation is not null)
            EnumGuard.EnsureDefined(orientation.Value, nameof(orientation));
        Orientation = orientation;
    }

    public void SetReadingDirection(ReadingDirection? readingDirection)
    {
        if (readingDirection is not null)
            EnumGuard.EnsureDefined(readingDirection.Value, nameof(readingDirection));
        ReadingDirection = readingDirection;
    }

    public void SetFormat(EditionFormat? format)
    {
        if (format is not null)
            EnumGuard.EnsureDefined(format.Value, nameof(format));
        Format = format;
    }

    public void SetCategory(EditionCategory? category)
    {
        if (category is not null)
            EnumGuard.EnsureDefined(category.Value, nameof(category));
        Category = category;
    }

    public void SetDedicated(bool isDedicated) => IsDedicated = isDedicated;

    public void SetColor(bool isColor) => IsColor = isColor;

    public void SetCondition(EditionCondition? condition)
    {
        if (condition is not null)
            EnumGuard.EnsureDefined(condition.Value, nameof(condition));
        Condition = condition;
    }

    public void SetSecondHand(bool isSecondHand) => IsSecondHand = isSecondHand;

    public void SetPersonalReference(string? reference) => PersonalReference = DomainText.NullIfBlank(reference);

    public void SetPersonalNotes(string? notes) => PersonalNotes = DomainText.NullIfBlank(notes);

    /// <summary>
    /// Returns <see cref="Visuals"/> in the fixed presentation order required by
    /// fonctionnel/regles-metier/ordre-des-visuels-d-une-edition.md: by <see cref="EditionVisual.Type"/> —
    /// whose explicit int values are assigned in that same fixed order, see
    /// <see cref="Enums.VisualType"/> — then by <see cref="EditionVisual.DisplayOrder"/> within
    /// the same type. This is the single place that applies the rule: EF Core does not order a
    /// loaded collection navigation on its own, so callers must go through this method rather
    /// than enumerate <see cref="Visuals"/> directly. Visuals tied on both keys are ordered by
    /// <see cref="Entities.Common.EntityBase.Id"/>, so that the database's arbitrary row order
    /// never shuffles them from one load to the next.
    /// </summary>
    public IEnumerable<EditionVisual> GetOrderedVisuals() =>
        _visuals.OrderBy(v => v.Type).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id);

    // Only run once EnsureValid has accepted the acquisition: by SetPublicationYearAndAcquisition, or
    // by Album.RecordAcquisition, the only way to acquire the edition.
    internal void Apply(EditionAcquisition acquisition)
    {
        AcquisitionMode = acquisition.Mode;
        AcquisitionDate = acquisition.Date;
        AcquisitionAmount = acquisition.PriceAmount;
        AcquisitionCurrency = acquisition.PriceCurrency;
        IsFree = acquisition.IsFree;
        InitialValueAmount = acquisition.InitialValueAmount;
        InitialValueCurrency = acquisition.InitialValueCurrency;
    }

    /// <summary>
    /// Checks the acquisition and value an edition would have after the write under way, with
    /// <paramref name="publicationYear"/> as its edition year (modele-metier/edition.md, contraintes
    /// d'intégrité). Also run by <see cref="Album.RecordAcquisition(Edition, EditionAcquisition)"/>
    /// before it touches anything.
    /// </summary>
    internal void EnsureValid(EditionAcquisition acquisition, int? publicationYear) => EnsureValid(acquisition, publicationYear, IsAlbumDated);

    /// <summary>
    /// Checks the acquisition and value as <see cref="EnsureValid(EditionAcquisition, int?)"/> does, the edition belonging to
    /// <paramref name="album"/> after the write under way (the merge of two editions, <see cref="Album.MergeEditions"/>, or the move
    /// of the edition, <see cref="Album.MoveEdition"/>), whose
    /// first publication is the last reference date of an amount.
    /// </summary>
    internal void EnsureValid(EditionAcquisition acquisition, int? publicationYear, Album album) =>
        EnsureValid(acquisition, publicationYear, () => album.FirstPublicationYear is not null);

    private void EnsureValid(EditionAcquisition acquisition, int? publicationYear, Func<bool> albumDated)
    {
        if (acquisition.Mode is not null)
            EnumGuard.EnsureDefined(acquisition.Mode.Value, nameof(acquisition));
        EnsureAmountsPaired(acquisition);
        EnsureModeOfAValue(acquisition);
        if (acquisition.IsFree)
            EnsureFreeHasNoValue(acquisition);
        EnsureAmountsValid(acquisition);
        EnsurePublicationYearPositive(publicationYear);
        EnsureAmountsDated(acquisition.PriceAmount, acquisition.InitialValueAmount, acquisition.Date, publicationYear, albumDated);
    }

    // An amount and its currency go together (modele-metier/edition.md, contraintes d'intégrité).
    private void EnsureAmountsPaired(EditionAcquisition acquisition)
    {
        if ((acquisition.PriceAmount is null) != (acquisition.PriceCurrency is null))
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionAmountCurrencyTogether, "An acquisition amount and its currency must be provided together, or not at all.",
                this, acquisition.PriceCurrency is null ? nameof(AcquisitionCurrency) : nameof(AcquisitionAmount));
        if ((acquisition.InitialValueAmount is null) != (acquisition.InitialValueCurrency is null))
            throw new DomainRuleViolationException(
                DomainRules.EditionInitialValueAmountCurrencyTogether, "An initial value amount and its currency must be provided together, or not at all.",
                this, acquisition.InitialValueCurrency is null ? nameof(InitialValueCurrency) : nameof(InitialValueAmount));
    }

    // An edition not owned has no value; freeness, a trait of the copy, is left free of rules
    // until the edition is acquired (fonctionnel/regles-metier/intention-d-acquisition.md).
    private void EnsureModeOfAValue(EditionAcquisition acquisition)
    {
        if (acquisition.Mode is null
            && (acquisition.Date is not null || acquisition.PriceAmount is not null || acquisition.InitialValueAmount is not null))
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionModeRequired, "An acquisition date, price or initial value requires an acquisition mode.", this,
                nameof(AcquisitionMode));
    }

    // A free edition has no value at all: neither price paid, nor market value, nor initial value.
    private void EnsureFreeHasNoValue(EditionAcquisition acquisition)
    {
        if (acquisition.PriceAmount is not null)
            throw new DomainRuleViolationException(
                DomainRules.EditionFreeExcludesPrice, "A free edition has no acquisition price.", this, nameof(AcquisitionAmount));
        if (acquisition.InitialValueAmount is not null)
            throw new DomainRuleViolationException(
                DomainRules.EditionFreeExcludesInitialValue, "A free edition has no initial value.", this, nameof(InitialValueAmount));
        if (acquisition.Mode == Enums.AcquisitionMode.Purchase)
            throw new DomainRuleViolationException(
                DomainRules.EditionPurchaseCannotBeFree, "A purchased edition cannot be free.", this, nameof(AcquisitionMode));
    }

    private void EnsureAmountsValid(EditionAcquisition acquisition)
    {
        if (acquisition.PriceAmount is <= 0)
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionAmountPositive, "Acquisition amount must be positive when specified.", this, nameof(AcquisitionAmount));
        if (acquisition.PriceCurrency is not null)
            EnsureValidCurrencyCode(acquisition.PriceCurrency, nameof(AcquisitionCurrency));
        if (acquisition is { PriceAmount: { } price, PriceCurrency: { } priceCurrency } && !CurrencyDecimals.Fit(price, priceCurrency))
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionAmountTooPrecise,
                $"Acquisition amount has more decimals than its currency {priceCurrency}, which has {CurrencyDecimals.Of(priceCurrency)}.", this,
                nameof(AcquisitionAmount));
        if (acquisition.InitialValueAmount is <= 0)
            throw new DomainRuleViolationException(
                DomainRules.EditionInitialValueAmountPositive, "Initial value amount must be positive when specified.", this, nameof(InitialValueAmount));
        if (acquisition.InitialValueCurrency is not null)
            EnsureValidCurrencyCode(acquisition.InitialValueCurrency, nameof(InitialValueCurrency));
        if (acquisition is { InitialValueAmount: { } initialValue, InitialValueCurrency: { } initialValueCurrency }
            && !CurrencyDecimals.Fit(initialValue, initialValueCurrency))
            throw new DomainRuleViolationException(
                DomainRules.EditionInitialValueAmountTooPrecise,
                $"Initial value amount has more decimals than its currency {initialValueCurrency}, which has {CurrencyDecimals.Of(initialValueCurrency)}.",
                this, nameof(InitialValueAmount));
    }

    /// <summary>The acquisition and value of the edition, as a whole (none but its freeness for an edition not owned).</summary>
    public EditionAcquisition Acquisition =>
        new(AcquisitionMode, AcquisitionDate, AcquisitionAmount, AcquisitionCurrency, IsFree, InitialValueAmount, InitialValueCurrency);

    // Only run by Album.MergeEditions, once it has checked the acquisition against the album the edition belongs to: the edition
    // year, and the acquisition of the edition chosen, whole, with its entry in the collection, that the context keeps as given
    // (BdthequeDbContext), and which an edition no longer owned has no longer. The edition chosen may be this one, which then
    // keeps its own as they are.
    internal void TakeAcquisitionOf(Edition other, int? publicationYear)
    {
        PublicationYear = publicationYear;
        Apply(other.Acquisition);
        EnteredCollectionAt = other.EnteredCollectionAt;
    }

    // Only run by Album.MergeEditions: the days the other edition was in the spotlight become days of this one, the edition the
    // spotlight of these days designates from now on.
    internal void PassSpotlightsTo(Edition kept)
    {
        foreach (var spotlight in _spotlights.ToList())
        {
            _spotlights.Remove(spotlight);
            spotlight.MoveTo(kept);
            kept._spotlights.Add(spotlight);
        }
    }

    // Only run by Album.MergeEditions, once it has checked the visuals retained: those of this edition discarded are removed, those
    // of the other one retained pass to it, after its own of their type; the others stay with the other edition, deleted with it.
    internal IReadOnlyList<EditionVisual> TakeVisualsOf(Edition merged, IReadOnlyCollection<Guid> retained)
    {
        var removed = _visuals.Where(v => !retained.Contains(v.Id)).ToList();
        foreach (var visual in removed)
            _visuals.Remove(visual);
        var moved = merged.GetOrderedVisuals().Where(v => retained.Contains(v.Id)).ToList();
        var arrangement = GetOrderedVisuals().Concat(moved).Select(v => (v.Id, v.Type)).ToList();
        foreach (var visual in moved)
        {
            merged._visuals.Remove(visual);
            visual.MoveTo(this);
            _visuals.Add(visual);
        }

        ArrangeVisuals(arrangement);
        return [.. removed, .. merged._visuals];
    }

    // Internal: a rank chosen by the caller could duplicate another; the application adds a visual
    // after those of its type (AppendVisual) and reorders them by ArrangeVisuals.
    internal EditionVisual AddVisual(VisualType type, string mediaReference, int displayOrder, VisualPalette palette)
    {
        var visual = new EditionVisual(this, type, mediaReference, displayOrder, palette);
        _visuals.Add(visual);
        return visual;
    }

    /// <summary>Adds a visual after the visuals of the same type, as a newly uploaded one comes last.</summary>
    public EditionVisual AppendVisual(VisualType type, string mediaReference, VisualPalette palette) =>
        AddVisual(type, mediaReference, _visuals.Where(v => v.Type == type).Select(v => v.DisplayOrder + 1).DefaultIfEmpty(0).Max(), palette);

    /// <summary>
    /// Rearranges the visuals as the user ordered them
    /// (fonctionnel/regles-metier/ordre-des-visuels-d-une-edition.md): each visual takes the given type, and
    /// its rank among the visuals of that type is
    /// its position in <paramref name="arrangement"/>. Nothing is changed if the arrangement is refused.
    /// </summary>
    /// <param name="arrangement">Every visual of the edition, exactly once.</param>
    /// <exception cref="ArgumentException">
    /// The arrangement does not list each visual of the edition exactly once: a programming error,
    /// the client sending back the visuals it read at the current version of the album.
    /// </exception>
    public void ArrangeVisuals(IReadOnlyList<(Guid VisualId, VisualType Type)> arrangement)
    {
        var visuals = _visuals.ToDictionary(v => v.Id);
        if (arrangement.Count != visuals.Count
            || arrangement.Select(a => a.VisualId).Distinct().Count() != visuals.Count
            || !arrangement.All(a => visuals.ContainsKey(a.VisualId)))
            throw new ArgumentException("The arrangement must list each visual of the edition exactly once.", nameof(arrangement));
        foreach (var (_, type) in arrangement)
            EnumGuard.EnsureDefined(type, nameof(arrangement));

        foreach (var group in arrangement.GroupBy(a => a.Type))
        {
            var rank = 0;
            foreach (var (visualId, type) in group)
            {
                visuals[visualId].SetType(type);
                visuals[visualId].SetDisplayOrder(rank++);
            }
        }
    }

    /// <summary>
    /// Sets the visuals of the edition as its entry gives them, saved with it (visuel/saisie-edition/contenu.md): those it
    /// keeps and the pending ones it adds, each with its type, in its order (<see cref="ArrangeVisuals"/>); those it leaves out are
    /// removed. Nothing is changed if the entries are refused.
    /// </summary>
    /// <param name="entries">Each visual of the edition, by its identifier, or a pending visual it becomes, exactly once.</param>
    /// <returns>The visuals removed, whose files go once the removal is saved.</returns>
    /// <exception cref="ArgumentException">
    /// An entry names neither or both, a visual of another edition, or a visual or a pending visual twice: a programming error,
    /// the client sending back the visuals it read at the current version of the album.
    /// </exception>
    public IReadOnlyList<EditionVisual> SetVisuals(IReadOnlyList<(Guid? VisualId, PendingVisual? Pending, VisualType Type)> entries)
    {
        var kept = entries.Where(e => e.VisualId is not null).Select(e => e.VisualId!.Value).ToList();
        var added = entries.Where(e => e.Pending is not null).Select(e => e.Pending!).ToList();
        if (entries.Any(e => (e.VisualId is null) == (e.Pending is null))
            || kept.Distinct().Count() != kept.Count || added.Distinct().Count() != added.Count
            || !kept.All(id => _visuals.Any(v => v.Id == id)))
            throw new ArgumentException("Each entry names one visual of the edition, or one pending visual, exactly once.", nameof(entries));
        foreach (var entry in entries)
            EnumGuard.EnsureDefined(entry.Type, nameof(entries));

        var removed = _visuals.Where(v => !kept.Contains(v.Id)).ToList();
        foreach (var visual in removed)
            _visuals.Remove(visual);
        var arrangement = entries
            .Select(e => (e.VisualId ?? AddVisual(e.Type, e.Pending!.MediaReference, 0, e.Pending.Palette).Id, e.Type))
            .ToList();
        ArrangeVisuals(arrangement);
        return removed;
    }

    // ISO 4217 gives every currency a 3-letter uppercase alphabetic code; validating the shape
    // (rather than a hand-maintained list of codes) matches "any currency" from
    // fonctionnel/valorisation/gestion-des-devises.md without artificially restricting which ones are
    // accepted — including
    // the old franc's reserved code QZF, which has the same shape
    // (choix-implementation/domaine/representation-de-la-devise.md).
    private void EnsureValidCurrencyCode(string currencyCode, string attribute)
    {
        if (currencyCode.Length != 3 || !currencyCode.All(c => c is >= 'A' and <= 'Z'))
            throw new DomainRuleViolationException(
                DomainRules.EditionCurrencyCodeInvalid, "Currency code must be a 3-letter uppercase ISO 4217 code.", this, attribute);
    }

    private void EnsurePublicationYearPositive(int? year)
    {
        if (year is <= 0)
            throw new DomainRuleViolationException(
                DomainRules.EditionPublicationYearPositive, "Publication year must be positive when specified.", this, nameof(PublicationYear));
    }

    // Run by Album.SetFirstPublicationDate before it clears its date: the album's date is the last
    // reference date an amount of the edition may fall back on.
    internal void EnsureAmountsDatedWithoutAlbumDate() =>
        EnsureAmountsDated(AcquisitionAmount, InitialValueAmount, AcquisitionDate, PublicationYear, albumDated: () => false);

    /// <summary>
    /// Checks that every amount keeps a reference date (fonctionnel/valorisation/gestion-des-devises.md), with
    /// the values the edition would have after the write under way — the price: acquisition date,
    /// edition year, or album's first publication; the initial value: edition year, or album's
    /// first publication. The album is only consulted when the edition's own dates do not suffice.
    /// </summary>
    private void EnsureAmountsDated(
        decimal? price, decimal? initialValue, DateOnly? acquisitionDate, int? publicationYear, Func<bool> albumDated)
    {
        if (price is not null && acquisitionDate is null && publicationYear is null && !albumDated())
            throw new DomainRuleViolationException(
                DomainRules.EditionAcquisitionPriceReferenceDateRequired,
                "An acquisition price requires an acquisition date, an edition year or the album's first publication date.", this,
                nameof(AcquisitionAmount));
        if (initialValue is not null && publicationYear is null && !albumDated())
            throw new DomainRuleViolationException(
                DomainRules.EditionInitialValueReferenceDateRequired,
                "An initial value requires an edition year or the album's first publication date.", this,
                nameof(InitialValueAmount));
    }

    // A programming error, not a business one, when the album is missing: an edition read without
    // its album cannot tell whether its amounts are still dated.
    private bool IsAlbumDated() =>
        (Album ?? throw new InvalidOperationException("The album of the edition must be loaded to check the reference date of its amounts."))
        .FirstPublicationYear is not null;
}
