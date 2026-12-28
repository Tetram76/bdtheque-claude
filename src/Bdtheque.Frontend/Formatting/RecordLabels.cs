using System.Globalization;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Catalog;
using Bdtheque.Contracts.Enums;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Formatting;

/// <summary>
/// Labels of the records, built when they are presented, from their components
/// (fonctionnel/presentation/libelle-d-un-album.md, fonctionnel/presentation/libelle-d-une-edition.md), whether a list
/// gives them or the change log kept them from the time of a write (modele-metier/entree-du-journal-des-modifications.md).
/// The words of the volume and the ISBN mention are texts of the display culture (<c>RecordLabels.resx</c>).
/// </summary>
public sealed class RecordLabels(IStringLocalizer<RecordLabels> texts, IsbnFormatter isbns)
{
    /// <summary>
    /// The label of an album in the format of the settings, its series included, where the context does not make the series
    /// plain: the series stands in for a missing title, and the volume is then abbreviated as next to any title
    /// (fonctionnel/presentation/libelle-d-un-album.md, examples). Where the context makes it plain, see <see cref="InItsSeries"/>.
    /// </summary>
    public string Album(AlbumSummary album, AlbumLabelFormat format) => Album(LabelOf(album), format);

    /// <summary>The label of an album from what the change log kept of it (<see cref="Album(AlbumSummary, AlbumLabelFormat)"/>).</summary>
    public string Album(AlbumLabel album, AlbumLabelFormat format)
    {
        var series = album.SeriesTitle;
        var title = album.Title;
        var volume = Volume(album, abbreviated: title is not null || series is not null);

        if (title is null && series is null)
            return volume ?? Untitled;

        return format switch
        {
            AlbumLabelFormat.VolumeTitleSeries => (title, series, volume) switch
            {
                (_, _, null) => TitleWithSeries(title, series),
                (null, _, _) => $"{volume} - {series}",
                (_, null, _) => $"{volume} - {title}",
                _ => $"{volume} - {title} ({series})",
            },
            _ => (title, series, volume) switch
            {
                (_, _, null) => TitleWithSeries(title, series),
                (null, _, _) => $"{series} - {volume}",
                (_, null, _) => $"{title} ({volume})",
                _ => $"{title} ({series} - {volume})",
            },
        };
    }

    /// <summary>
    /// The identification of an album where its series goes without saying: its name without the series, and the volume that
    /// goes with it, none when the name already says it (fonctionnel/presentation/libelle-d-un-album.md#série-reprise-selon-le-contexte).
    /// The one place this choice is made, so that no such context names the series, nor identifies an album by its volume twice.
    /// </summary>
    public AlbumInSeries InItsSeries(AlbumSummary album)
    {
        var label = LabelOf(album);
        return album.Title is { } title
            ? new AlbumInSeries(title, Volume(label, abbreviated: true))
            : new AlbumInSeries(Volume(label, abbreviated: false) ?? Untitled, null);
    }

    /// <summary>
    /// An album in the rest of its series, special case of <see cref="InItsSeries"/> (visuel/fiche-album/contenu.md): its name
    /// without the series, and its column of the volume, always given, abbreviated; an omnibus that is no special issue, with
    /// both its bounds, shows them there (« T. 1 à T. 4 »), and its name leaves them out (« Intégrale - 1 »). <c>Volume</c> is
    /// <c>null</c> for a regular album without number only.
    /// </summary>
    public AlbumInSeries InTheRestOfItsSeries(AlbumSummary album)
    {
        var label = LabelOf(album);
        if (album is not { Type: AlbumType.Omnibus, IsSpecialIssue: false, StartVolumeNumber: { } start, EndVolumeNumber: { } end })
            return new AlbumInSeries(album.Title ?? Volume(label, abbreviated: false) ?? Untitled, Volume(label, abbreviated: true));

        var bounds = label with { StartVolumeNumber = null, EndVolumeNumber = null };
        var range = string.Format(CultureInfo.CurrentCulture, texts["Range"], VolumeNumbered(start), VolumeNumbered(end));
        return new AlbumInSeries(album.Title ?? Volume(bounds, abbreviated: false)!, range);
    }

    /// <summary>The label of an edition: its publisher, then its collection, year and ISBN when known.</summary>
    public string Edition(EditionSummary edition) => edition.PublisherName + EditionAfterItsPublisher(edition);

    /// <summary>The label of an edition from what the change log kept of it, without its album.</summary>
    public string Edition(EditionLabel edition) =>
        Edition(edition.PublisherName, edition.PublisherCollectionName, edition.PublicationYear, edition.Isbn);

    private string Edition(string publisher, string? collectionName, int? publicationYear, string? isbn) =>
        publisher + AfterThePublisher(collectionName, publicationYear, isbn);

    /// <summary>
    /// A publisher and its collection, as the label of an edition says them (« Dargaud (Aire Libre) »), wherever they are presented
    /// together (fonctionnel/presentation/libelle-d-une-edition.md, decision of the user, #718).
    /// </summary>
    public static string PublisherWithCollection(string publisher, string? collectionName) => publisher + CollectionAfterItsPublisher(collectionName);

    /// <summary>
    /// The label of an edition after the name of its publisher, which a page presents apart to make it a link
    /// (fonctionnel/presentation/libelle-d-une-edition.md): its collection, year and ISBN when known, from their leading
    /// separator; empty when none is.
    /// </summary>
    public string EditionAfterItsPublisher(EditionSummary edition) =>
        AfterThePublisher(edition.PublisherCollectionName, edition.PublicationYear, edition.Isbn);

    /// <summary>
    /// A text split around each ISBN it holds, mention included, wherever it is and however many labels of editions the text
    /// cites: an ISBN is a single block, which the presentation keeps on one line (fonctionnel/presentation/libelle-d-une-edition.md).
    /// The ISBN of a label follows its mention and the no-break space that joins them (<see cref="Edition(EditionSummary)"/>),
    /// formatted with its hyphens, or as entered, its characters separated by a hyphen or a space at most; whatever follows is
    /// text again. The parts, in order, make the text as it is. Static, with the texts of the labels only, for any component
    /// that presents a text to call it.
    /// </summary>
    public static IReadOnlyList<(string Text, bool Isbn)> SplitIsbns(string text, IStringLocalizer<RecordLabels> texts)
    {
        var mention = IsbnMention(texts);
        var parts = new List<(string Text, bool Isbn)>();
        var plain = 0;
        for (var at = text.IndexOf(mention, StringComparison.Ordinal); at >= 0; at = text.IndexOf(mention, at + mention.Length, StringComparison.Ordinal))
        {
            var end = IsbnEnd(text, at + mention.Length);
            if (end == at + mention.Length)
                continue;
            if (at > plain)
                parts.Add((text[plain..at], false));
            parts.Add((text[at..end], true));
            plain = end;
        }

        if (plain < text.Length || parts.Count == 0)
            parts.Add((text[plain..], false));
        return parts;
    }

    /// <summary>
    /// A text split around each volume it holds, « T. » and its number, a single block too in what the presentation keeps on one
    /// line (visuel/listes/principes-communs.md, tome insécable). The parts, in order, make the text as it is
    /// (<see cref="SplitIsbns"/>).
    /// </summary>
    public static IReadOnlyList<(string Text, bool Volume)> SplitVolumes(string text, IStringLocalizer<RecordLabels> texts)
    {
        var mention = $"{texts["Volume.Short"]} ";
        var parts = new List<(string Text, bool Volume)>();
        var plain = 0;
        for (var at = text.IndexOf(mention, StringComparison.Ordinal); at >= 0; at = text.IndexOf(mention, at + mention.Length, StringComparison.Ordinal))
        {
            var end = at + mention.Length;
            while (end < text.Length && char.IsAsciiDigit(text[end]))
                end++;
            // Without a number, or the end of a longer word (« INT. 3 »), it is no volume.
            if (end == at + mention.Length || (at > 0 && char.IsLetterOrDigit(text[at - 1])))
                continue;
            if (at > plain)
                parts.Add((text[plain..at], false));
            parts.Add((text[at..end], true));
            plain = end;
        }

        if (plain < text.Length || parts.Count == 0)
            parts.Add((text[plain..], false));
        return parts;
    }

    // The mention that precedes an ISBN in a label, and the no-break space that joins it to the ISBN.
    private static string IsbnMention(IStringLocalizer<RecordLabels> texts) => $"{texts["Isbn"]}\u00A0";

    // Where the ISBN that starts at start ends: after its last digit or check character, a single hyphen or space between two
    // of them belonging to it; start itself when none follows the mention.
    private static int IsbnEnd(string text, int start)
    {
        var end = start;
        for (var index = start; index < text.Length; index++)
        {
            if (char.IsAsciiDigit(text[index]) || text[index] is 'X' or 'x')
                end = index + 1;
            else if (text[index] is not ('-' or ' ') || end != index || end == start)
                break;
        }

        return end;
    }

    /// <summary>
    /// The label of a purchase intent: the album it targets, followed by the edition when it targets one, as the change log
    /// names it (<see cref="Record"/>).
    /// </summary>
    public string PurchaseIntent(AlbumSummary album, EditionSummary? edition, AlbumLabelFormat format) =>
        edition is null ? Album(album, format) : WithItsAlbum(Album(album, format), Edition(edition));

    /// <summary>The name of an author: its main identifier.</summary>
    public string Author(AuthorListItem author) => Author(new AuthorLabel(author.LastName, author.FirstName, author.Pseudonym));

    /// <summary>
    /// The label of a record of the change log, with its series for an album, the log mixing every series: an edition is
    /// hardly told apart without its album, which comes first.
    /// </summary>
    public string Record(RecordLabel label, AlbumLabelFormat format) => label switch
    {
        AlbumLabel album => Album(album, format),
        EditionLabel edition => EditionWithItsAlbum(edition, format),
        PurchaseIntentLabel { Edition: { } edition } => EditionWithItsAlbum(edition, format),
        PurchaseIntentLabel { Album: { } album } => Album(album, format),
        AuthorLabel author => Author(author),
        PublisherCollectionLabel collection => $"{collection.Name} ({collection.PublisherName})",
        NameLabel name => name.Name,
        ApplicationSettingsLabel => texts["ApplicationSettings"],
        _ => Untitled,
    };

    // The fallback of any label whose components are all empty (fonctionnel/presentation/libelle-d-un-album.md#fallback).
    private string Untitled => texts["Untitled"];

    private static AlbumLabel LabelOf(AlbumSummary album) => new(album.Title, album.SeriesTitle, album.Type, album.IsSpecialIssue,
        album.VolumeNumber, album.StartVolumeNumber, album.EndVolumeNumber);

    private string AfterThePublisher(string? collectionName, int? publicationYear, string? isbn)
    {
        var label = CollectionAfterItsPublisher(collectionName);
        if (publicationYear is { } year)
            label += string.Create(CultureInfo.InvariantCulture, $" [{year}]");
        if (isbn is not null)
            label += $" - {IsbnMention(texts)}{isbns.Format(isbn)}";
        return label;
    }

    private static string CollectionAfterItsPublisher(string? collectionName) => collectionName is null ? "" : $" ({collectionName})";

    private string EditionWithItsAlbum(EditionLabel edition, AlbumLabelFormat format) => WithItsAlbum(
        Album(edition.Album, format), Edition(edition.PublisherName, edition.PublisherCollectionName, edition.PublicationYear, edition.Isbn));

    private static string WithItsAlbum(string album, string edition) => $"{album} · {edition}";

    // Its main identifier: the pseudonym, else « First name Last name », or the last name alone
    // (fonctionnel/presentation/tri-et-navigation-par-initiale.md#artistes).
    private string Author(AuthorLabel author)
    {
        if (author.Pseudonym is { } pseudonym)
            return pseudonym;
        var name = string.Join(' ', new[] { author.FirstName, author.LastName }.OfType<string>());
        return name.Length > 0 ? name : Untitled;
    }

    // Never both null: the caller has already stood the volume in for a label without either.
    private static string TitleWithSeries(string? title, string? series) => (title, series) switch
    {
        (null, _) => series!,
        (_, null) => title,
        _ => $"{title} ({series})",
    };

    // A volume of a range, as next to a title: « T. 4 ».
    private string VolumeNumbered(int number) => $"{texts["Volume.Short"]} {number.ToString(CultureInfo.CurrentCulture)}";

    // The volume of the album, as its type wants it; null for a regular album without number.
    private string? Volume(AlbumLabel album, bool abbreviated)
    {
        var form = abbreviated ? "Short" : "Full";
        if (album.Type != AlbumType.Omnibus)
        {
            var number = album.VolumeNumber is { } n ? n.ToString(CultureInfo.CurrentCulture) : null;
            if (!album.IsSpecialIssue)
                return number is null ? null : $"{texts[$"Volume.{form}"]} {number}";
            return number is null ? texts[$"SpecialIssue.{form}"] : $"{texts[$"SpecialIssue.{form}"]} {number}";
        }

        var omnibus = texts[album.IsSpecialIssue ? $"SpecialOmnibus.{form}" : $"Omnibus.{form}"].Value;
        if (album.VolumeNumber is { } volume)
            omnibus += $" - {volume.ToString(CultureInfo.CurrentCulture)}";
        if (album.StartVolumeNumber is { } start && album.EndVolumeNumber is { } end)
            omnibus += $" [{string.Format(CultureInfo.CurrentCulture, texts["Range"], start, end)}]";
        return omnibus;
    }
}
