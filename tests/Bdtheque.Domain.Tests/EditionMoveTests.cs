using Bdtheque.Domain.Entities;
using Bdtheque.Domain.Enums;

namespace Bdtheque.Domain.Tests;

/// <summary>
/// The move of an edition to another album, outside any merge (fonctionnel/regles-metier/deplacement-d-une-edition.md): the edition
/// passes with its identity, a targeted edition with its intent, and the intent on the whole album of destination is withdrawn; the
/// album of departure stays as it is.
/// </summary>
public sealed class EditionMoveTests
{
    private static readonly Publisher Dupuis = new("Dupuis");

    private static readonly EditionAcquisition Bought =
        new(AcquisitionMode.Purchase, new DateOnly(2004, 3, 12), 12.5m, "EUR", false, 9.9m, "EUR");

    [Fact]
    public void MoveEdition_PassesAnOwnedEditionToTheOtherAlbum_WithItsIdentityAndAcquisition()
    {
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, Dupuis);
        edition.SetPublicationYear(1989);
        from.RecordAcquisition(edition, Bought);
        var to = new Album("Tintin – Le Lotus bleu", null);

        Album.MoveEdition(edition, to);

        Assert.Empty(from.Editions);
        Assert.Same(edition, Assert.Single(to.Editions));
        Assert.Equal((to, to.Id), (edition.Album, edition.AlbumId));
        Assert.Equal(Bought, edition.Acquisition);
        Assert.Equal(1989, edition.PublicationYear);
    }

    [Fact]
    public void MoveEdition_KeepsTheOtherEditionsOfBothAlbums()
    {
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, Dupuis);
        var staying = new Edition(from, Dupuis);
        var to = new Album("Tintin – Le Lotus bleu", null);
        var already = new Edition(to, Dupuis);

        Album.MoveEdition(edition, to);

        Assert.Same(staying, Assert.Single(from.Editions));
        Assert.Equal([already, edition], to.Editions);
    }

    [Fact]
    public void MoveEdition_PassesTheIntentWithTheTargetedEdition()
    {
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, Dupuis);
        var intent = from.AddPurchaseIntent(edition);
        var to = new Album("Tintin – Le Lotus bleu", null);

        Album.MoveEdition(edition, to);

        Assert.Empty(from.PurchaseIntents);
        Assert.Same(intent, Assert.Single(to.PurchaseIntents));
        Assert.Equal((to.Id, edition.Id), (intent.AlbumId, intent.EditionId));
    }

    [Fact]
    public void MoveEdition_WithdrawsTheIntentOnTheWholeAlbumOfDestination()
    {
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, Dupuis);
        from.RecordAcquisition(edition, AcquisitionMode.Gift);
        var to = new Album("Tintin – Le Lotus bleu", null);
        var wholeAlbum = to.AddPurchaseIntent();

        Assert.Equal([wholeAlbum], Album.PurchaseIntentsWithdrawnByMove(to));
        Album.MoveEdition(edition, to);

        Assert.Empty(to.PurchaseIntents);
    }

    [Fact]
    public void MoveEdition_OfATargetedEdition_WithdrawsTheIntentOnTheWholeAlbumOfDestination_AndKeepsItsOwn()
    {
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, Dupuis);
        var intent = from.AddPurchaseIntent(edition);
        var to = new Album("Tintin – Le Lotus bleu", null);
        to.AddPurchaseIntent();

        Album.MoveEdition(edition, to);

        Assert.Same(intent, Assert.Single(to.PurchaseIntents));
    }

    [Fact]
    public void PurchaseIntentsWithdrawnByMove_IsNone_ForAnAlbumNotTargetedAsAWhole()
    {
        var to = new Album("Tintin – Le Lotus bleu", null);
        to.AddPurchaseIntent(new Edition(to, Dupuis));

        Assert.Empty(Album.PurchaseIntentsWithdrawnByMove(to));
    }

    [Fact]
    public void MoveEdition_LeavesTheAlbumOfDeparture_AsItIs_EvenWithoutEdition()
    {
        var from = new Album("Le Lotus bleu", null);
        from.SetFirstPublicationDate(1936, null);
        var edition = new Edition(from, Dupuis);
        var to = new Album("Tintin – Le Lotus bleu", null);

        Album.MoveEdition(edition, to);

        Assert.Empty(from.Editions);
        Assert.Equal(("Le Lotus bleu", 1936), (from.Title, from.FirstPublicationYear));
    }

    [Fact]
    public void MoveEdition_ToAnAlbumThatNoLongerDatesItsAmounts_IsRefused_AndChangesNothing()
    {
        var from = new Album("Le Lotus bleu", null);
        from.SetFirstPublicationDate(1936, null);
        var edition = new Edition(from, Dupuis);
        from.RecordAcquisition(edition, Bought with { Date = null, InitialValueAmount = null, InitialValueCurrency = null });
        var to = new Album("Tintin – Le Lotus bleu", null);
        to.AddPurchaseIntent();

        // The price was dated by the first publication of its album only, which the edition leaves.
        var exception = DomainAssert.Throws<DomainRuleViolationException>(() => Album.MoveEdition(edition, to));

        Assert.Equal(DomainRules.EditionAcquisitionPriceReferenceDateRequired, exception.Rule);
        Assert.Same(edition, Assert.Single(from.Editions));
        Assert.Empty(to.Editions);
        Assert.Single(to.PurchaseIntents);
        Assert.Equal(from, edition.Album);
    }

    [Fact]
    public void MoveEdition_ToADatedAlbum_KeepsAmountsDatedByIt()
    {
        var from = new Album("Le Lotus bleu", null);
        from.SetFirstPublicationDate(1936, null);
        var edition = new Edition(from, Dupuis);
        from.RecordAcquisition(edition, Bought with { Date = null, InitialValueAmount = null, InitialValueCurrency = null });
        var to = new Album("Tintin – Le Lotus bleu", null);
        to.SetFirstPublicationDate(1946, null);

        Album.MoveEdition(edition, to);

        Assert.Same(to, edition.Album);
    }

    [Fact]
    public void MoveEdition_ToItsOwnAlbum_IsAProgrammingError()
    {
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Dupuis);

        DomainAssert.Throws<ArgumentException>(() => Album.MoveEdition(edition, album));
    }
}
