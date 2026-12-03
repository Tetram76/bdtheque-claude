using Bdtheque.Domain.Entities;
using Bdtheque.Domain.Enums;

namespace Bdtheque.Domain.Tests;

public sealed class PurchaseIntentTests
{
    private static readonly Publisher Casterman = new("Casterman");

    [Fact]
    public void AddPurchaseIntent_WholeAlbum_Succeeds()
    {
        var album = new Album("Le Lotus bleu", null);

        var intent = album.AddPurchaseIntent();

        Assert.Same(album, intent.Album);
        Assert.Equal(album.Id, intent.AlbumId);
        Assert.Null(intent.Edition);
        Assert.Null(intent.EditionId);
        Assert.NotEqual(Guid.Empty, intent.Id);
        Assert.Equal([intent], album.PurchaseIntents);
    }

    [Fact]
    public void AddPurchaseIntent_Edition_Succeeds()
    {
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);

        var intent = album.AddPurchaseIntent(edition);

        Assert.Same(edition, intent.Edition);
        Assert.Equal(edition.Id, intent.EditionId);
        Assert.Equal(album.Id, intent.AlbumId);
        Assert.Equal([intent], album.PurchaseIntents);
    }

    [Fact]
    public void AddPurchaseIntent_DistinctEditionsOfSameAlbum_Succeeds()
    {
        var album = new Album("Le Lotus bleu", null);

        album.AddPurchaseIntent(new Edition(album, Casterman));
        album.AddPurchaseIntent(new Edition(album, Casterman));

        Assert.Equal(2, album.PurchaseIntents.Count);
    }

    [Fact]
    public void AddPurchaseIntent_EditionAlreadyOwned_Throws()
    {
        // fonctionnel/regles-metier/intention-d-acquisition.md: an edition already bought cannot become an intent
        // again — a second copy is a new edition of the album, on which the intent is placed.
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);
        edition.Album.RecordAcquisition(edition, AcquisitionMode.Purchase);

        DomainAssert.Violates(DomainRules.PurchaseIntentEditionAlreadyOwned, () => album.AddPurchaseIntent(edition));
        Assert.Empty(album.PurchaseIntents);
    }

    [Fact]
    public void AddPurchaseIntent_WholeAlbumTwice_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        album.AddPurchaseIntent();

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumAlreadyTargeted, () => album.AddPurchaseIntent());
    }

    [Fact]
    public void AddPurchaseIntent_SameEditionTwice_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);
        album.AddPurchaseIntent(edition);

        DomainAssert.Violates(DomainRules.PurchaseIntentEditionAlreadyTargeted, () => album.AddPurchaseIntent(edition));
    }

    [Fact]
    public void AddPurchaseIntent_WholeAlbum_WhenAnEditionIsTargeted_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent(new Edition(album, Casterman));

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumHasEditions, () => album.AddPurchaseIntent());
        Assert.Equal([intent], album.PurchaseIntents);
    }

    [Fact]
    public void AddPurchaseIntent_WholeAlbum_WhenAnEditionIsOwned_Throws()
    {
        // fonctionnel/regles-metier/intention-d-acquisition.md: once the album has an edition, wishing for any edition no
        // longer makes sense — a specific edition is targeted instead.
        var album = new Album("Le Lotus bleu", null);
        var owned = new Edition(album, Casterman);
        album.RecordAcquisition(owned, AcquisitionMode.Purchase);

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumHasEditions, () => album.AddPurchaseIntent());
        Assert.Empty(album.PurchaseIntents);
    }

    [Fact]
    public void AddPurchaseIntent_Edition_WhenWholeAlbumIsTargeted_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        album.AddPurchaseIntent();

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumAlreadyTargeted, () => album.AddPurchaseIntent(new Edition(album, Casterman)));
    }

    [Fact]
    public void AddPurchaseIntent_EditionOfAnotherAlbum_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var otherEdition = new Edition(new Album("Tintin au Tibet", null), Casterman);

        DomainAssert.Throws<ArgumentException>(() => album.AddPurchaseIntent(otherEdition));
    }
}

public sealed class AcquisitionRecordingTests
{
    private static readonly Publisher Casterman = new("Casterman");

    [Fact]
    public void RecordAcquisition_TargetedEdition_RemovesOnlyItsIntentAndRecordsAcquisition()
    {
        var album = new Album("Le Lotus bleu", null);
        var bought = new Edition(album, Casterman);
        var stillWanted = new Edition(album, Casterman);
        album.AddPurchaseIntent(bought);
        var remaining = album.AddPurchaseIntent(stillWanted);

        album.RecordAcquisition(bought, AcquisitionMode.Purchase);

        Assert.Equal(AcquisitionMode.Purchase, bought.AcquisitionMode);
        Assert.Equal([remaining], album.PurchaseIntents);
    }

    [Fact]
    public void RecordAcquisition_AlbumTargetedAsWhole_RemovesTheAlbumIntent()
    {
        // Any edition satisfies an intent on the album (fonctionnel/regles-metier/intention-d-acquisition.md).
        var album = new Album("Le Lotus bleu", null);
        album.AddPurchaseIntent();
        var edition = new Edition(album, Casterman);

        album.RecordAcquisition(edition, AcquisitionMode.Gift);

        Assert.Equal(AcquisitionMode.Gift, edition.AcquisitionMode);
        Assert.Empty(album.PurchaseIntents);
    }

    [Fact]
    public void RecordAcquisition_WithoutIntent_RecordsAcquisition()
    {
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);

        album.RecordAcquisition(edition, AcquisitionMode.Purchase);

        Assert.Equal(AcquisitionMode.Purchase, edition.AcquisitionMode);
    }

    [Fact]
    public void RecordAcquisition_EditionAlreadyOwned_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);
        album.RecordAcquisition(edition, AcquisitionMode.Purchase);

        DomainAssert.Violates(DomainRules.EditionAlreadyOwned, () => album.RecordAcquisition(edition, AcquisitionMode.Gift));
        Assert.Equal(AcquisitionMode.Purchase, edition.AcquisitionMode);
    }

    [Fact]
    public void RecordAcquisition_UndefinedMode_ThrowsWithoutRemovingTheIntent()
    {
        // A rejected acquisition must leave the aggregate untouched: a caller saving the context
        // afterwards would otherwise delete an intent whose acquisition was never recorded.
        var album = new Album("Le Lotus bleu", null);
        var edition = new Edition(album, Casterman);
        var intent = album.AddPurchaseIntent(edition);

        DomainAssert.Throws<ArgumentOutOfRangeException>(() => album.RecordAcquisition(edition, (AcquisitionMode)42));
        Assert.Equal([intent], album.PurchaseIntents);
        Assert.Null(edition.AcquisitionMode);
    }

    [Fact]
    public void RecordAcquisition_EditionOfAnotherAlbum_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var otherEdition = new Edition(new Album("Tintin au Tibet", null), Casterman);

        DomainAssert.Throws<ArgumentException>(() => album.RecordAcquisition(otherEdition, AcquisitionMode.Purchase));
    }
}

public sealed class PurchaseIntentRemovalTests
{
    private static readonly Publisher Casterman = new("Casterman");

    [Fact]
    public void RemovePurchaseIntent_OnTheWholeAlbum_RemovesOnlyTheIntent()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent();

        album.RemovePurchaseIntent(intent);

        Assert.Empty(album.PurchaseIntents);
    }

    [Fact]
    public void RemovePurchaseIntent_OnAnEdition_RemovesTheEditionAlongAndKeepsTheOthers()
    {
        // fonctionnel/regles-metier/intention-d-acquisition.md: an edition not owned and its intent are inseparable.
        var album = new Album("Le Lotus bleu", null);
        var wished = new Edition(album, Casterman);
        var otherWished = new Edition(album, Casterman);
        var intent = album.AddPurchaseIntent(wished);
        var otherIntent = album.AddPurchaseIntent(otherWished);

        album.RemovePurchaseIntent(intent);

        Assert.Equal([otherIntent], album.PurchaseIntents);
        Assert.Equal([otherWished], album.Editions);
    }

    [Fact]
    public void RemovePurchaseIntent_OfAnotherAlbum_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var otherIntent = new Album("Tintin au Tibet", null).AddPurchaseIntent();

        DomainAssert.Throws<ArgumentException>(() => album.RemovePurchaseIntent(otherIntent));
    }

    [Fact]
    public void ConvertPurchaseIntentToEdition_ReplacesTheIntentOnTheAlbumByAnIntentOnTheEdition()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent();
        var wished = new Edition(album, Casterman);

        var converted = album.ConvertPurchaseIntentToEdition(intent, wished);

        Assert.Equal(wished.Id, converted.EditionId);
        Assert.Equal([converted], album.PurchaseIntents);
    }

    // The intent and the edition converted are those of this album, the edition neither owned nor targeted: anything else is a
    // programming error, or a rule of the intents, refused before anything changes.
    [Fact]
    public void ConvertPurchaseIntentToEdition_OfAnIntentOfAnotherAlbum_Throws_AndChangesNothing()
    {
        var album = new Album("Le Lotus bleu", null);
        var otherIntent = new Album("Tintin au Tibet", null).AddPurchaseIntent();

        DomainAssert.Throws<ArgumentException>(() => album.ConvertPurchaseIntentToEdition(otherIntent, new Edition(album, Casterman)));
        Assert.Empty(album.PurchaseIntents);
    }

    [Fact]
    public void ConvertPurchaseIntentToEdition_ToAnEditionOfAnotherAlbum_Throws_AndKeepsTheIntent()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent();
        var otherEdition = new Edition(new Album("Tintin au Tibet", null), Casterman);

        DomainAssert.Throws<ArgumentException>(() => album.ConvertPurchaseIntentToEdition(intent, otherEdition));
        Assert.Equal([intent], album.PurchaseIntents);
    }

    [Fact]
    public void ConvertPurchaseIntentToAlbum_OfAnIntentOfAnotherAlbum_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var other = new Album("Tintin au Tibet", null);
        var otherIntent = other.AddPurchaseIntent(new Edition(other, Casterman));

        DomainAssert.Throws<ArgumentException>(() => album.ConvertPurchaseIntentToAlbum(otherIntent));
        Assert.Equal([otherIntent], other.PurchaseIntents);
    }

    [Fact]
    public void ConvertPurchaseIntentToEdition_AnIntentOnAnEdition_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent(new Edition(album, Casterman));

        DomainAssert.Throws<ArgumentException>(() => album.ConvertPurchaseIntentToEdition(intent, new Edition(album, Casterman)));
    }

    [Fact]
    public void ConvertPurchaseIntentToAlbum_ReplacesTheIntentOnTheOnlyEditionAndRemovesTheEdition()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent(new Edition(album, Casterman));

        var converted = album.ConvertPurchaseIntentToAlbum(intent);

        Assert.Null(converted.EditionId);
        Assert.Equal([converted], album.PurchaseIntents);
        Assert.Empty(album.Editions);
    }

    [Fact]
    public void ConvertPurchaseIntentToAlbum_WhileOtherEditionsAreTargeted_ThrowsAndKeepsEverything()
    {
        // The conversion respects the exclusivity of the two kinds of intent
        // (fonctionnel/regles-metier/intention-d-acquisition.md): the other editions targeted forbid an intent on
        // the whole album.
        var album = new Album("Le Lotus bleu", null);
        var wished = new Edition(album, Casterman);
        var intent = album.AddPurchaseIntent(wished);
        var otherIntent = album.AddPurchaseIntent(new Edition(album, Casterman));

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumHasEditions, () => album.ConvertPurchaseIntentToAlbum(intent));
        Assert.Equal([intent, otherIntent], album.PurchaseIntents);
        Assert.Contains(wished, album.Editions);
    }

    [Fact]
    public void ConvertPurchaseIntentToAlbum_WhileTheAlbumHasAnOwnedEdition_ThrowsAndKeepsEverything()
    {
        // Only the conversion of the intent on the only edition of the album leaves it without edition
        // (fonctionnel/regles-metier/intention-d-acquisition.md).
        var album = new Album("Le Lotus bleu", null);
        var owned = new Edition(album, Casterman);
        album.RecordAcquisition(owned, AcquisitionMode.Purchase);
        var wished = new Edition(album, Casterman);
        var intent = album.AddPurchaseIntent(wished);

        DomainAssert.Violates(DomainRules.PurchaseIntentAlbumHasEditions, () => album.ConvertPurchaseIntentToAlbum(intent));
        Assert.Equal([intent], album.PurchaseIntents);
        Assert.Equal([owned, wished], album.Editions);
    }

    [Fact]
    public void ConvertPurchaseIntentToAlbum_AnIntentOnTheWholeAlbum_Throws()
    {
        var album = new Album("Le Lotus bleu", null);
        var intent = album.AddPurchaseIntent();

        DomainAssert.Throws<ArgumentException>(() => album.ConvertPurchaseIntentToAlbum(intent));
    }
}
