using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.ValidationData;

/// <summary>
/// Loads the fictitious data of the validation environment
/// (choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md) through the
/// administration API, like any client of the API:
/// every rule of the application applies to it, and the change log records it. The data covers the cases the
/// screens present — a long series with omnibuses, special issues and missing volumes, purchase intents on a
/// whole album and on an edition, many authors, nested universes, editions without cover or with every type of
/// visual, amounts in several currencies, navigation entries outside the letters, a pale cover that can be put in the spotlight
/// on demand — and evolves with the screens.
/// </summary>
public sealed class ValidationDataLoader(HttpClient client, TimeProvider clock)
{
    /// <summary>Header of the secret shared by `api` and its internal clients (choix-implementation/socle/transverse/authentification-mise-en-oeuvre.md).</summary>
    public const string InternalApiKeyHeader = "X-Internal-Api-Key";

    public const string LongSeriesTitle = "Les Veilleurs d'Ombrelune";
    public const string MultiEditionOneShotTitle = "Le Phare aux mille lanternes";
    public const string CollectiveTitle = "...Et après ?";
    public const string SeriesWithoutAlbumTitle = "Les Gardiens du phare";

    /// <summary>A series of which nothing is owned, one of its albums wished for: among those that contain albums wished for.</summary>
    public const string IntendedSeriesTitle = "La Piste des Ombres";
    public const string PaleCoverTitle = "Soleil pâle";
    public const string WishedForOnlyTitle = "La Marée des phares";

    public const string UncreditedAuthorLastName = "Delorme";

    /// <summary>A publisher with nothing but its name, whose deletion is accepted.</summary>
    public const string UnusedPublisherName = "Éditions Sans Rivage";

    /// <summary>A publisher with editions, one of whose collections only a saved search designates.</summary>
    public const string DesignatedCollectionPublisherName = "Bulles & Cie";

    /// <summary>The collection of <see cref="DesignatedCollectionPublisherName"/> that only a saved search designates.</summary>
    public const string DesignatedCollectionName = "Planches d'Antan";

    /// <summary>A publisher only named by the edition to buy of a purchase intent.</summary>
    public const string IntendedPublisherName = "Éditions de l'Horizon";

    /// <summary>The volumes of the series catalogued only, enough for the albums to count more than a page of a list.</summary>
    private const int ChroniclesVolumeCount = 25;

    private static readonly string[] LongSeriesVolumeTitles =
    [
        "La Lanterne froide", "Le Guet des marées", "Les Cloches de brume", "Le Serment du phare", "La Nuit des sept lunes",
        "L'Horloger d'Ombrelune", "", "Les Ailes de cendre", "Le Pont des soupirs", "La Ronde des veilleurs",
        "Les Murmures du port", "L'Écume noire", "", "Le Retour de l'horloger", "La Marée haute", "Les Enfants du guet",
        "Le Feu sur la digue", "La Clé des songes", "L'Île sans nom", "", "Les Lanternes éteintes", "Le Grand Reflux",
        "La Veille ultime", "L'Aube des veilleurs",
    ];

    /// <summary>The only argument of the program, passed by scripts/Start-Validation.ps1 on demand.</summary>
    public const string PaleCoverSpotlightArgument = "--pale-cover-spotlight";

    // The link of an album to its series, by its key in the schema of the search.
    private const string SeriesLink = "series";

    /// <summary>Whether the arguments of the program ask for the pale cover in the spotlight.</summary>
    /// <exception cref="ArgumentException">Any other argument: the load stops rather than load data other than those asked for.</exception>
    public static bool PaleCoverInTheSpotlight(string[] arguments) => arguments switch
    {
        [] => false,
        [PaleCoverSpotlightArgument] => true,
        _ => throw new ArgumentException(
            $"Unexpected arguments '{string.Join(' ', arguments)}': the only one accepted is {PaleCoverSpotlightArgument}.", nameof(arguments)),
    };

    /// <param name="paleCoverInTheSpotlight">
    /// Puts the pale cover in the spotlight of the days around the load, on demand, to judge a screen in « La couverture du
    /// jour » on its most demanding case. Otherwise the load draws nothing: the application draws the edition of the day among
    /// all the owned editions at the first display of the day, as in production.
    /// </param>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>
    /// The landmarks of the data: the records that the steps of the guide of validation of a theme open, under their key
    /// (src/Bdtheque.ValidationGuide/Path/states.json), their identifiers being drawn by the API at each load.
    /// </returns>
    public async Task<IReadOnlyDictionary<string, Guid>> LoadAsync(bool paleCoverInTheSpotlight, CancellationToken cancellationToken)
    {
        // The day of the load, read once: the data around it (the spotlight of the days around it on demand, a volume to be published
        // the year after) is consistent even when the load runs over midnight.
        var data = new Loading(client, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), cancellationToken);

        var adventure = await data.GenreAsync("Aventure");
        var scienceFiction = await data.GenreAsync("Science-fiction");
        var fantasy = await data.GenreAsync("Fantastique");
        var humour = await data.GenreAsync("Humour");
        var history = await data.GenreAsync("Historique");
        var western = await data.GenreAsync("Western");
        await data.GenreAsync("Policier");
        data.Landmark("genre.scienceFiction", scienceFiction);
        // Accented and without album: the list of the genres refuses « epopee » as already taken (modele-metier/genre.md).
        await data.GenreAsync(AccentedGenre);
        // Filed under « @ » by the navigation by initial of the genres (visuel/listes/liste-par-liste.md).
        await data.GenreAsync("(Auto)fiction");

        var ombrelune = await data.UniverseAsync("Ombrelune", "Monde imaginaire de lunes et de marées.", null);
        data.Landmark("universe.ombrelune", ombrelune);
        var archipelago = await data.UniverseAsync("Archipel des Brumes", "Îles perdues aux confins d'Ombrelune.", ombrelune);
        var greyPort = await data.UniverseAsync("Port-Grisé", null, archipelago);
        var watchersCity = await data.UniverseAsync("Cité des Veilleurs", null, ombrelune);
        var wildWest = await data.UniverseAsync("Far West imaginaire", null, null);
        // At the top of the hierarchy, waiting for a parent, which its panel creates on the spot (visuel/listes/saisie-selon-l-entite.md).
        await data.UniverseAsync(UnattachedUniverse, "À rattacher à un univers parent.", null);

        var lagoon = await data.PublisherAsync("Éditions du Lagon", "https://www.example.org/lagon", "Grand Large", "Escales");
        var bubbles = await data.PublisherAsync(DesignatedCollectionPublisherName, null, "Petit Format", DesignatedCollectionName);
        data.Landmark("publisher.lagoon", lagoon.Id);
        data.Landmark("publisher.bubbles", bubbles.Id);
        // A collection that only a saved search designates, next to one its editions designate: its form counts the search,
        // and the collection cannot be removed (visuel/saisie-editeur/contenu.md).
        await data.SavedSearchOfCollectionAsync($"Éditions de la collection {DesignatedCollectionName}", bubbles.Collections[1]);
        var blackPlate = await data.PublisherAsync("Planche Noire", "https://www.example.com/planche-noire");
        // The cases of the list of the publishers: many collections and no edition, whose deletion takes the collections with
        // it; nothing but a name, whose deletion is accepted; only named by an edition to buy, none in the collection.
        await data.PublisherAsync("Atelier Mistral", "https://www.example.net/atelier-mistral", "Carnets", "Escapades", "Horizons", "Lumières", "Traversées");
        await data.PublisherAsync(UnusedPublisherName, null);
        // Filed under « # » by the navigation by initial of the publishers (visuel/listes/liste-par-liste.md).
        await data.PublisherAsync("13 Bulles", null);
        var horizon = await data.PublisherAsync(IntendedPublisherName, "https://www.example.org/horizon");

        // A biography long enough to be clamped on the merge with his twin, which unfolds it in place
        // (visuel/fusion/fusion-de-deux-fiches.md).
        var arnaud = await data.AuthorAsync("Arnaud", "Émile", nationality: "Française", biography:
            "Scénariste au long cours, conteur des marées d'Ombrelune. Fils d'un gardien de phare de la côte nord, il passe son "
            + "enfance à relever les noms des bateaux qui rentrent au port et à inventer ceux qui n'en reviennent pas. Après des "
            + "études de lettres, il écrit d'abord pour la radio des feuilletons de pirates, puis rencontre Jeanne Van Sluys dans "
            + "un festival de Saint-Malo : de cette rencontre naît « La Cité des veilleurs », qu'ils mènent ensemble depuis plus "
            + "de vingt ans. Il signe aussi des récits complets, souvent maritimes, et anime chaque été un atelier d'écriture "
            + "pour les enfants des îles.");
        data.Landmark("author.arnaud", arnaud);
        var vanSluys = await data.AuthorAsync("Van Sluys", "Jeanne", nationality: "Belge");
        data.Landmark("author.vanSluys", vanSluys);
        var ostrova = await data.AuthorAsync("Ostrova", "Mina");
        data.Landmark("author.ostrova", ostrova);
        var brume = await data.AuthorAsync(pseudonym: "Brume");
        var pinceau = await data.AuthorAsync(pseudonym: "Les Frères Pinceau", biography: "Duo de dessinateurs signant d'un nom commun.");
        var kador = await data.AuthorAsync("Kervella", "Antoine", "Kador");
        var etienne = await data.AuthorAsync("Étienne", "Élodie");
        var lund = await data.AuthorAsync("Lund", "Ørjan", nationality: "Norvégienne");
        var tanabe = await data.AuthorAsync("Tanabe", "Yuki", nationality: "Japonaise");
        var quintin = await data.AuthorAsync("Quintin", "Zoé");
        var ganier = await data.AuthorAsync("Ganier", "Paul");
        var keita = await data.AuthorAsync("Keïta", "Nora");
        var rambert = await data.AuthorAsync("Rambert", "Théo");
        var ferraz = await data.AuthorAsync("Ferraz", "Inès");
        var benali = await data.AuthorAsync("Benali", "Malik");
        var lemaire = await data.AuthorAsync("Lemaire");
        // Credited on an album only wished for, and on a series without album: the list of the authors of the consultation has an
        // author under each possession, and one without album, yet with a role (fonctionnel/regles-metier/perimetre-de-la-consultation.md).
        var mareuil = await data.AuthorAsync("Mareuil", "Lise", nationality: "Suisse");
        var vasseur = await data.AuthorAsync("Vasseur", "Hugo");
        // An author credited on nothing yet, without nationality: the list of the authors says so, and its deletion is accepted.
        await data.AuthorAsync(UncreditedAuthorLastName, "Sacha");

        // A pale cover with an accent of middle tone, the most demanding one for « La couverture du jour », which takes its
        // colours on every page (visuel/dashboard/la-couverture-du-jour.md, Lisibilité). On demand, it is drawn for the days
        // around the load while it is the only edition with a cover. Acquired lately, it is among the latest arrivals.
        var paleSun = await data.AlbumAsync(OneShot(PaleCoverTitle, 2026, 9, [humour], [], [Credit(quintin, ContributionRole.Illustrator)]));
        var paleSunEdition = await data.EditionAsync(paleSun, Owned(bubbles.Id, null, 2026, AcquisitionMode.Purchase, new DateOnly(2026, 10, 25)));
        await data.VisualAsync(paleSun, paleSunEdition, VisualType.Cover, Images.Banded("#F7E98E", "#B85AA2"));
        if (paleCoverInTheSpotlight)
            await data.SpotlightAroundTodayAsync();

        await LoadLongSeriesAsync(data, lagoon, bubbles, [adventure, fantasy], watchersCity, archipelago,
            [Credit(arnaud, ContributionRole.Scenarist), Credit(vanSluys, ContributionRole.Illustrator), Credit(ostrova, ContributionRole.Colorist)]);

        // A completed series, under the `#` navigation entry.
        var moons = await data.SeriesAsync(Series("13 Lunes", SeriesStatus.Completed,
            Template(blackPlate.Id, null, EditionFormat.Standard), [scienceFiction], [],
            [Credit(brume, ContributionRole.Scenarist), Credit(pinceau, ContributionRole.Illustrator)]) with
        {
            TheoreticalVolumeCount = 3, IsComplete = true,
        });
        data.Landmark("series.moons", moons);
        var redMoon = await data.AlbumAsync(Album("Lune rousse", moons, 1, 1985, rating: AlbumRating.Good));
        var redMoonEdition = await data.EditionAsync(redMoon, Owned(blackPlate.Id, null, 1985, AcquisitionMode.Purchase, new DateOnly(2005, 6, 18)) with
        {
            Isbn = "2-905123-01-X", Category = EditionCategory.FirstEdition, IsSecondHand = true, Condition = EditionCondition.Good, AcquisitionAmount = 7.50m, AcquisitionCurrency = "EUR",
        });
        await data.VisualAsync(redMoon, redMoonEdition, VisualType.Cover, Images.Portrait(0.02));
        var inkMoon = await data.AlbumAsync(Album("Lune d'encre", moons, 2, 1987, month: 9));
        var inkMoonEdition = await data.EditionAsync(inkMoon, Owned(blackPlate.Id, null, 1987, AcquisitionMode.Gift, new DateOnly(1987, 12, 25)) with { IsFree = true });
        await data.VisualAsync(inkMoon, inkMoonEdition, VisualType.Cover, Images.Portrait(0.62));
        var lastMoon = await data.AlbumAsync(Album("Dernière lune", moons, 3, 1990, rating: AlbumRating.VeryGood));
        var lastMoonEdition = await data.EditionAsync(lastMoon, Owned(blackPlate.Id, null, 1990, AcquisitionMode.Trade, new DateOnly(1994, 3, 2)) with
        {
            AcquisitionAmount = 45m, AcquisitionCurrency = "FRF", InitialValueAmount = 52m, InitialValueCurrency = "FRF",
        });
        await data.VisualAsync(lastMoon, lastMoonEdition, VisualType.Cover, Images.Portrait(0.75));

        // An abandoned series, sorted under its article; its colourist is credited on the series alone, the
        // albums carrying contributions of their own. Two volumes only: the pile of covers is incomplete. In black and
        // white, as its new editions are proposed.
        var sparrowhawk = await data.SeriesAsync(Series("L'Épervier des sables", SeriesStatus.Abandoned,
            Template(bubbles.Id, bubbles.Collections[0], EditionFormat.Pocket, BindingType.Paperback) with { IsColor = false }, [adventure, history], [],
            [Credit(kador, ContributionRole.Scenarist), Credit(etienne, ContributionRole.Illustrator), Credit(ostrova, ContributionRole.Colorist)]));
        data.Landmark("series.sparrowhawk", sparrowhawk);
        ContributionContent[] sparrowhawkCredits = [Credit(kador, ContributionRole.Scenarist), Credit(etienne, ContributionRole.Illustrator)];
        var dunes = await data.AlbumAsync(Album("Le Désert des dunes", sparrowhawk, 1, 1955) with { Contributions = sparrowhawkCredits });
        // An old-franc value, before the new franc of 1960, and an inherited copy with no amount.
        var dunesEdition = await data.EditionAsync(dunes, Owned(bubbles.Id, bubbles.Collections[0], 1955, AcquisitionMode.Inherited, null) with
        {
            Binding = BindingType.Paperback, Format = EditionFormat.Pocket, Category = EditionCategory.FirstEdition, Condition = EditionCondition.Average,
            IsSecondHand = true,
            IsColor = false, InitialValueAmount = 350m, InitialValueCurrency = "QZF",
        });
        await data.VisualAsync(dunes, dunesEdition, VisualType.Cover, Images.Portrait(0.11));
        var oasis = await data.AlbumAsync(Album("L'Oasis perdue", sparrowhawk, 2, 1957) with { Contributions = sparrowhawkCredits });
        var oasisEdition = await data.EditionAsync(oasis, Owned(bubbles.Id, bubbles.Collections[0], 1957, AcquisitionMode.Purchase, new DateOnly(2012, 4, 7)) with
        {
            Binding = BindingType.Paperback, Format = EditionFormat.Pocket, IsSecondHand = true, AcquisitionAmount = 18m, AcquisitionCurrency = "EUR",
        });
        await data.VisualAsync(oasis, oasisEdition, VisualType.Cover, Images.Portrait(0.13));

        // A series and an album whose titles are long: the breadcrumb of the record of the album wraps in its own column, beside
        // the link of the administrator to its entry form, at every width (visuel/fiche-album/contenu.md, #658).
        var companions = await data.SeriesAsync(Series("Les Aventures extraordinaires du capitaine Fracasse et de ses compagnons de route", SeriesStatus.InProgress,
            Template(bubbles.Id, null, null), [adventure], [], [Credit(kador, ContributionRole.Scenarist)]));
        await data.AlbumAsync(Album("Le Mystère des profondeurs, ou la véritable histoire du serpent de mer de la baie d'Ombrelune", companions, 1, 2021));

        // Comic strips in landscape editions, whose generic visual is a landscape cover (fonctionnel/regles-metier/visuel-par-defaut.md):
        // the first volume without cover, in a landscape edition with a wrong ISBN, then in a portrait reissue; the second one with
        // its landscape cover, next to the generic visuals of the others; the last one, without cover, the latest arrival.
        var strips = await data.SeriesAsync(Series("Le Gardien et la mouette", SeriesStatus.InProgress,
            Template(bubbles.Id, null, EditionFormat.Standard) with { Orientation = BookOrientation.Landscape }, [humour], [greyPort],
            [Credit(keita, ContributionRole.Scenarist), Credit(rambert, ContributionRole.Illustrator)]));
        var lowTide = await data.AlbumAsync(Album("Marée basse", strips, 1, 2019));
        await data.EditionAsync(lowTide, Owned(bubbles.Id, null, 2019, AcquisitionMode.Purchase, new DateOnly(2020, 2, 8)) with
        {
            Orientation = BookOrientation.Landscape, Isbn = WrongIsbn("979109123481"), Category = EditionCategory.FirstEdition,
        });
        await data.EditionAsync(lowTide, Owned(lagoon.Id, null, 2024, AcquisitionMode.Gift, new DateOnly(2024, 12, 24)) with
        {
            Category = EditionCategory.SpecialEdition, IsFree = true,
        });
        var seaBreeze = await data.AlbumAsync(Album("Coup de vent", strips, 2, 2021));
        var seaBreezeEdition = await data.EditionAsync(seaBreeze, Owned(bubbles.Id, null, 2021, AcquisitionMode.Purchase, new DateOnly(2021, 10, 16)) with
        {
            Orientation = BookOrientation.Landscape, Category = EditionCategory.FirstEdition,
        });
        await data.VisualAsync(seaBreeze, seaBreezeEdition, VisualType.Cover, Images.Landscape(0.52));
        var calmSea = await data.AlbumAsync(Album("Mer d'huile", strips, 3, 2026));
        await data.EditionAsync(calmSea, Owned(bubbles.Id, null, 2026, AcquisitionMode.Purchase, new DateOnly(2026, 11, 14)) with
        {
            Orientation = BookOrientation.Landscape, Category = EditionCategory.FirstEdition,
        });

        // A series whose title begins with a letter of another alphabet, under `@`, catalogued only.
        var omega = await data.SeriesAsync(Series("Ωmega", null, Template(null, null, null), [scienceFiction], [],
            [Credit(lund, ContributionRole.Scenarist), Credit(tanabe, ContributionRole.Illustrator)]));
        var pointZero = await data.AlbumAsync(Album("Point zéro", omega, 1, 2024));
        data.Landmark("album.pointZero", pointZero.Id);
        // Its next volume, whose date of first publication is not known: with its series without status, what a card of the lists
        // withdraws on a smartphone (visuel/charte-graphique/convivialite-et-efficacite.md).
        await data.AlbumAsync(Album("Point de fuite", omega, 2, 2025) with { FirstPublicationYear = null });
        // Designated by a saved search: the deletion of the album is refused while the search designates it.
        await data.SavedSearchAsync("Albums à suivre", pointZero.Id);
        // A saved search described, of which a condition is variable: its list shows the description under its name, and the
        // advanced search, opening it, marks its variable condition (fonctionnel/recherche-avancee/recherches-enregistrees.md).
        await data.SavedSearchAsync("savedSearch.omegaByVolume",
            "Albums d'Ωmega par tome", EntityKind.Album,
            new SearchGroup(SearchOperator.And,
                [new SearchLink(SeriesLink, new SearchCriterion("record", SearchComparison.Is, [omega.ToString()])), new SearchCriterion("volumeNumber", SearchComparison.Between, ["1", "3"])]),
            "Les albums de la série Ωmega, entre deux tomes demandés à chaque lancement de la recherche.",
            ["/conditions/1"]);
        // A saved search whose variable conditions keep no value, one for each way to enter it (a number, a yes or no, records): its
        // replay launched empty shows every field in error (visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md, #859).
        await data.SavedSearchAsync("Albums à retrouver", EntityKind.Album,
            new SearchGroup(SearchOperator.And,
                [
                    new SearchCriterion("volumeNumber", SearchComparison.EqualTo, []),
                    new SearchCriterion("specialIssue", SearchComparison.Is, []),
                    new SearchLink(SeriesLink, new SearchCriterion("record", SearchComparison.IsOneOf, [])),
                ]),
            variables: ["/conditions/0", "/conditions/1", "/conditions/2/condition"]);
        // A saved search of which a condition compares a data of a related record: the advanced search, opening it, says the data
        // by its path, « Série › Statut est Terminée » (visuel/recherche-avancee/recherche-avancee.md, #768).
        await data.SavedSearchAsync(
            "Albums des séries terminées", EntityKind.Album,
            new SearchGroup(SearchOperator.And,
                [new SearchLink(SeriesLink, new SearchCriterion("status", SearchComparison.Is, ["Completed"])), new SearchCriterion("firstPublicationDate", SearchComparison.GreaterThan, ["2000"])]));

        // A series catalogued only, volume after volume: the list of the albums of the administration counts more than a page.
        var chronicles = await data.SeriesAsync(Series("Chroniques de Port-Grisé", SeriesStatus.InProgress, Template(null, null, null),
            [humour], [greyPort], [Credit(quintin, ContributionRole.Scenarist), Credit(keita, ContributionRole.Illustrator)]));
        for (var volume = 1; volume <= ChroniclesVolumeCount; volume++)
            await data.AlbumAsync(Album(null, chronicles, volume, 1999 + volume));

        // A series announced, without any album yet: the list of the series says so, and its deletion is accepted. Its entry
        // form proposes nothing to its new editions, and leaves it out of the computations.
        await data.SeriesAsync(Series(SeriesWithoutAlbumTitle, SeriesStatus.InProgress,
            new SeriesEditionTemplate(null, null, null, null, null, null, null, null, null), [fantasy], [],
            [Credit(rambert, ContributionRole.Scenarist), Credit(vasseur, ContributionRole.Illustrator)]) with
        {
            ExcludeFromMissingVolumes = true, ExcludeFromReleaseEstimates = true,
        });

        // A one-shot in two editions: the first one with every type of visual, two covers among them; the
        // second one with an ISBN whose check digit is wrong, as printed by some publishers.
        var lighthouse = await data.AlbumAsync(OneShot(MultiEditionOneShotTitle, 1989, 11, [fantasy], [greyPort],
            [Credit(quintin, ContributionRole.Scenarist), Credit(quintin, ContributionRole.Illustrator)]) with
        {
            Rating = AlbumRating.VeryGood, PersonalNotes = "Le préféré de la collection.",
        });
        data.Landmark("album.lighthouse", lighthouse.Id);
        var lighthouseFirst = await data.EditionAsync(lighthouse, Owned(blackPlate.Id, null, 1989, AcquisitionMode.Purchase, new DateOnly(1990, 2, 14)) with
        {
            Isbn = Isbn("978290512302"), Category = EditionCategory.FirstEdition, IsDedicated = true, PageCount = 62,
            PersonalNotes = "Exemplaire dédicacé lors d'un festival.",
            AcquisitionAmount = 89m, AcquisitionCurrency = "FRF", InitialValueAmount = 79m, InitialValueCurrency = "FRF",
        });
        data.Landmark("edition.lighthouseFirst", lighthouseFirst);
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Cover, Images.Portrait(0.55));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Cover, Images.Portrait(0.58));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Dedication, Images.Landscape(0.08));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Endpaper, Images.Landscape(0.30));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Plate, Images.Portrait(0.40));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Plate, Images.Landscape(0.45));
        // Enough plates for a visual to be placed several positions away among those of its type (visuel/saisie-edition/contenu.md).
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Plate, Images.Portrait(0.70));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Plate, Images.Portrait(0.88));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.Plate, Images.Portrait(0.18));
        await data.VisualAsync(lighthouse, lighthouseFirst, VisualType.BackCover, Images.Portrait(0.52));
        var lighthouseReissue = await data.EditionAsync(lighthouse, Owned(lagoon.Id, lagoon.Collections[1], 2015, AcquisitionMode.Purchase, new DateOnly(2016, 1, 9)) with
        {
            Isbn = WrongIsbn("979109123499"), AcquisitionAmount = 24.90m, AcquisitionCurrency = "EUR", InitialValueAmount = 24.90m, InitialValueCurrency = "EUR",
        });
        await data.VisualAsync(lighthouse, lighthouseReissue, VisualType.Cover, Images.Portrait(0.60));

        // A collective album, many authors credited, under `@`, won in a contest: more drawers than the line of a role
        // of its record holds on a smartphone (visuel/fiche-album/contenu.md, Contributions).
        var collective = await data.AlbumAsync(OneShot(CollectiveTitle, 2019, null, [humour], [],
        [
            Credit(ganier, ContributionRole.Scenarist), Credit(keita, ContributionRole.Scenarist), Credit(rambert, ContributionRole.Illustrator),
            Credit(ferraz, ContributionRole.Illustrator), Credit(benali, ContributionRole.Illustrator), Credit(tanabe, ContributionRole.Illustrator),
            Credit(vanSluys, ContributionRole.Illustrator), Credit(etienne, ContributionRole.Illustrator), Credit(pinceau, ContributionRole.Illustrator),
            Credit(lund, ContributionRole.Illustrator), Credit(lemaire, ContributionRole.Colorist),
        ]));
        // Its ISBN a digit short, which no check digit makes consistent: no ISBN corrected (fonctionnel/regles-metier/validation-de-l-isbn.md).
        var collectiveEdition = await data.EditionAsync(collective, Owned(bubbles.Id, null, 2019, AcquisitionMode.Won, new DateOnly(2019, 10, 31)) with
        {
            Isbn = "2-905123-02", Category = EditionCategory.SpecialEdition, AcquisitionAmount = 15m, AcquisitionCurrency = "EUR",
            // An initial value in yen, a currency without decimals (fonctionnel/valorisation/gestion-des-devises.md, précision d'un montant).
            InitialValueAmount = 1500m, InitialValueCurrency = "JPY",
        });
        await data.VisualAsync(collective, collectiveEdition, VisualType.Cover, Images.Portrait(0.85));

        // Bought abroad, in dollars; sorted under its article, under `E`. Its ISBN, printed with a wrong check digit, is
        // accepted as it is: an error the home page of the administration no longer counts.
        var summer = await data.AlbumAsync(OneShot("Un été à Port-Grisé", 2021, 6, [adventure], [greyPort], [Credit(etienne, ContributionRole.Illustrator), Credit(arnaud, ContributionRole.Scenarist)]));
        var summerEdition = await data.EditionAsync(summer, Owned(lagoon.Id, lagoon.Collections[1], 2021, AcquisitionMode.Purchase, new DateOnly(2021, 7, 3)) with
        {
            Isbn = WrongIsbn("979109123470"), AcquisitionAmount = 19.99m, AcquisitionCurrency = "USD",
            // An initial value in Kuwaiti dinars, a currency with three decimals.
            InitialValueAmount = 6.250m, InitialValueCurrency = "KWD",
        });
        await data.AcceptIsbnErrorAsync(summer, summerEdition);
        await data.VisualAsync(summer, summerEdition, VisualType.Cover, Images.Portrait(0.48));
        // Owned, and wished for again from a publisher without a website, whose name, in the label of the edition, is no link
        // (fonctionnel/presentation/libelle-d-une-edition.md).
        await data.IntentOnEditionAsync(summer, new PurchaseIntentEditionContent(bubbles.Id, null, null, null, null, null, null, null, null, null, true));

        // A free gift, without cover.
        var fog = await data.AlbumAsync(OneShot("Brouillard sur Ombrelune", 2008, null, [fantasy], [ombrelune], [Credit(brume, ContributionRole.Scenarist), Credit(pinceau, ContributionRole.Illustrator)]));
        data.Landmark("album.fog", fog.Id);
        await data.EditionAsync(fog, Owned(lagoon.Id, null, 2008, AcquisitionMode.Gift, new DateOnly(2008, 12, 24)) with { IsFree = true });
        // Owned, and wished for again from another publisher, which no owned edition names. The edition wished for has a cover:
        // the cover of the album in the list of all the albums, the generic visual in the list of the owned ones, which presents
        // its owned edition only (fonctionnel/regles-metier/couverture-d-un-album.md). Its ISBN-10 has a wrong check digit: an
        // intent among the ISBN to check. Every trait of the edition wished for is set, and it is in black and white: its whole
        // summary, and its two visuals, under the intent (fonctionnel/regles-metier/intention-d-acquisition.md, visuel/fiche-album/contenu.md).
        var fogIntents = await data.IntentOnEditionAsync(fog, new PurchaseIntentEditionContent(
            horizon.Id, null, 2023, "2-905123-02-4", BindingType.Hardcover, BookOrientation.Landscape, ReadingDirection.RightToLeft,
            EditionFormat.Large, 48, EditionCategory.SpecialEdition, false));
        var fogWished = fogIntents.Intents.Single().EditionId!.Value;
        data.Landmark("intent.fog", fogIntents.Intents.Single().Id);
        await data.VisualAsync(fog, fogWished, VisualType.Cover, Images.Portrait(0.3));
        await data.VisualAsync(fog, fogWished, VisualType.BackCover, Images.Portrait(0.62));

        // Wished for as a whole, with no edition known yet.
        var convoy = await data.AlbumAsync(OneShot("Le Dernier Convoi", 2025, 3, [western], [wildWest], [Credit(rambert, ContributionRole.Illustrator), Credit(ganier, ContributionRole.Scenarist), Credit(mareuil, ContributionRole.Colorist)]));
        var convoyIntents = await data.IntentOnAlbumAsync(convoy);
        data.Landmark("album.convoy", convoy.Id);
        data.Landmark("intent.convoy", convoyIntents.Intents.Single().Id);

        // A series of which nothing is owned, one album wished for in an edition with a cover, its other one catalogued only:
        // found under « Intention » and under the third state, never under « Possédé », in the list of the series, which keeps
        // the series that contain albums of the state chosen (fonctionnel/regles-metier/perimetre-de-la-consultation.md);
        // sorted under its article, under `P`. Its pile shows the cover of the edition wished for in the list of all the series.
        var trail = await data.SeriesAsync(Series(IntendedSeriesTitle, SeriesStatus.InProgress, Template(horizon.Id, null, null), [western], [wildWest],
            [Credit(ganier, ContributionRole.Scenarist), Credit(rambert, ContributionRole.Illustrator)]));
        var trailFirst = await data.AlbumAsync(Album("Le Gué du Coyote", trail, 1, 2022));
        // Some traits of the edition wished for only, in colour: its summary leaves out the others and its colour.
        var trailIntents = await data.IntentOnEditionAsync(trailFirst, new PurchaseIntentEditionContent(
            horizon.Id, null, 2022, null, BindingType.Paperback, null, null, EditionFormat.Standard, 46, null, true));
        await data.VisualAsync(trailFirst, trailIntents.Intents.Single().EditionId!.Value, VisualType.Cover, Images.Portrait(0.07));
        await data.AlbumAsync(Album("Le Canyon des Murmures", trail, 2, 2024));

        // The cases of the entry form of an album (visuel/saisie-album/contenu.md): a sort key entered by hand, a universe
        // two levels down, shown with its ancestors, and no author nor series yet, so that attaching it to a series with
        // authors credits them and says so.
        await data.AlbumAsync(new AlbumContent("Les Carnets de Port-Grisé", "Port-Grisé (carnets)", null, AlbumType.Regular, false, null, null, null,
            2019, null, null, "À relier à sa série.", null, [humour], [greyPort], []));

        // Saved twice, to merge (visuel/fusion/fusion-de-deux-fiches.md): an author saved again under a misspelled name, with
        // other data, credited with the first one on an album and alone on another; a genre saved again under its abbreviation,
        // classing an album with the first one and another alone.
        var arnautTwin = await data.AuthorAsync(TwinAuthorLastName, "Émile", biography: "Scénariste.");
        var sf = await data.GenreAsync(TwinGenre);
        data.Landmark("author.arnaut", arnautTwin);
        data.Landmark("genre.sf", sf);
        await data.AlbumAsync(OneShot("Les Phares jumeaux", 2023, 5, [scienceFiction, sf], [],
            [Credit(arnaud, ContributionRole.Scenarist), Credit(arnautTwin, ContributionRole.Scenarist), Credit(tanabe, ContributionRole.Illustrator)]));
        await data.AlbumAsync(OneShot("Orbite basse", 2024, 2, [sf], [], [Credit(arnautTwin, ContributionRole.Scenarist)]));
        // A saved search of each genre, which passes to the genre that remains (fonctionnel/regles-metier/fusion-des-fiches.md).
        await data.SavedSearchOfGenreAsync("Albums de science-fiction", scienceFiction);
        await data.SavedSearchOfGenreAsync("Albums de SF", sf);
        // A series saved again under its title in words, to merge with « 13 Lunes »: the same scenarist, a colourist instead of
        // its illustrator, another publisher with its collection, another format and status, a genre and a universe of its own,
        // a summary, and the next volume, which passes to the series that remains.
        var moonsTwin = await data.SeriesAsync(Series(TwinSeriesTitle, SeriesStatus.InProgress,
            Template(lagoon.Id, lagoon.Collections[1], EditionFormat.Large), [scienceFiction, fantasy], [archipelago],
            [Credit(brume, ContributionRole.Scenarist), Credit(ostrova, ContributionRole.Colorist)]) with
        {
            Summary = "Trois lunes se lèvent sur l'archipel, puis une quatrième.",
        });
        data.Landmark("series.moonsTwin", moonsTwin);
        await data.AlbumAsync(Album("Lune noire", moonsTwin, 4, 1993));

        // A publisher saved again under a shortened name, without website, its collections homonymous to two of the first one,
        // one spelled otherwise, the other the same, which the merge makes one, and one of its own; with a series in its own
        // collection, and an edition of its album in the homonym spelled otherwise.
        var lagoonTwin = await data.PublisherAsync(TwinPublisherName, null, "grand large", "Escales", "Récifs");
        data.Landmark("publisher.lagoonTwin", lagoonTwin.Id);
        var reefs = await data.SeriesAsync(Series("Les Écumeurs du Lagon", SeriesStatus.InProgress,
            Template(lagoonTwin.Id, lagoonTwin.Collections[2], EditionFormat.Standard), [adventure], [], [Credit(arnaud, ContributionRole.Scenarist)]));
        var reef = await data.AlbumAsync(Album("Le Récif d'argent", reefs, 1, 2022, 6));
        await data.EditionAsync(reef, Owned(lagoonTwin.Id, lagoonTwin.Collections[0], 2022, AcquisitionMode.Purchase, new DateOnly(2022, 5, 14)) with
        {
            Category = EditionCategory.FirstEdition,
        });

        // A universe saved again under another parent, to merge (visuel/fusion/fusion-de-deux-fiches.md): « ombrelune », under
        // the Far West, whose sub-universes « archipel des brumes » and « Port-grisé » are homonyms of those of Ombrelune at two
        // levels, the second with a description, and whose « Lune cendrée » is its own; an album of the latter. And a duplicate of
        // Ombrelune, « Ombrelune (ancienne) », under its « Cité des Veilleurs »: its merge with Ombrelune cannot keep its parent,
        // and, when it remains, takes the Cité under itself.
        var ombreluneTwin = await data.UniverseAsync(TwinUniverse, null, wildWest);
        data.Landmark("universe.ombreluneTwin", ombreluneTwin);
        var archipelagoTwin = await data.UniverseAsync("archipel des brumes", null, ombreluneTwin);
        await data.UniverseAsync("Port-grisé", "Port de pêche noyé de brume.", archipelagoTwin);
        var ashMoon = await data.UniverseAsync("Lune cendrée", null, ombreluneTwin);
        await data.AlbumAsync(OneShot("La Marée rousse", 2022, 9, [], [ashMoon, archipelagoTwin], [Credit(arnaud, ContributionRole.Scenarist)]));
        await data.UniverseAsync(NestedTwinUniverse, "Ombrelune avant sa refonte.", watchersCity);
        // A universe saved again under itself, of the same name, without description, each with a sub-universe homonymous to the
        // other's: its parent cannot be kept, so that the merge has nothing to choose but the homonyms, whose block, the first
        // presented, says the detail of the two universes (visuel/fusion/fusion-de-deux-fiches.md).
        var seas = await data.UniverseAsync(SunkenSeasUniverse, null, null);
        var seasTwin = await data.UniverseAsync(SunkenSeasUniverse, null, seas);
        var abysses = await data.UniverseAsync("Abysses", "Les fosses sans fond des mers d'ombre.", seas);
        await data.UniverseAsync("abysses", null, seasTwin);
        await data.AlbumAsync(OneShot("Les Noyés de l'abîme", 2021, 3, [], [abysses], [Credit(arnaud, ContributionRole.Scenarist)]));

        // An album modified in several of its data at once, which the change log presents one by one
        // (visuel/journal/journal-des-modifications.md, Entrées): its rating changed, a genre added, an author withdrawn, a
        // summary written where there was none.
        await data.ModifyAlbumAsync(fog.Id, album => album with
        {
            Rating = AlbumRating.VeryGood,
            Summary = "Une brume tenace recouvre Ombrelune, et avec elle les souvenirs de ses habitants.",
            GenreIds = [.. album.GenreIds, humour],
            Contributions = [.. album.Contributions.Where(c => c.AuthorId != pinceau)],
        });
        // An album saved again under its title in figures, to merge with « Le Phare aux mille lanternes »: published the
        // same year, without its month, another rating and summary, the same scenarist with a colourist of its own, a genre of its
        // own, and a third edition, owned, which passes to the album that remains with an edition targeted by an intent.
        var lighthouseTwin = await data.AlbumAsync(OneShot(TwinAlbumTitle, 1989, null, [fantasy, adventure], [],
            [Credit(quintin, ContributionRole.Scenarist), Credit(ostrova, ContributionRole.Colorist)]) with
        {
            Summary = "Un gardien de phare allume chaque nuit mille lanternes.",
        });
        data.Landmark("album.lighthouseTwin", lighthouseTwin.Id);
        await data.EditionAsync(lighthouseTwin, Owned(blackPlate.Id, null, 2021, AcquisitionMode.Gift, new DateOnly(2021, 12, 24)) with { IsFree = true });
        await data.IntentOnEditionAsync(lighthouseTwin, new PurchaseIntentEditionContent(horizon.Id, null, 2025, null, null, null, null, null, null, null, true));
        // The first edition of « Le Phare aux mille lanternes » saved again with the album in figures, to merge with it
        // (fonctionnel/regles-metier/fusion-des-fiches.md): the same publisher, year and ISBN, another acquisition, a condition, a
        // reference and a page count of its own, its cover and a plate, the album of either edition to choose.
        var lighthouseFirstTwin = await data.EditionAsync(lighthouseTwin, Owned(blackPlate.Id, null, 1989, AcquisitionMode.Gift, new DateOnly(1989, 12, 25)) with
        {
            Isbn = Isbn("978290512302"), Category = EditionCategory.FirstEdition, PageCount = 64, Condition = EditionCondition.Good,
            PersonalReference = TwinEditionReference,
        });
        data.Landmark("edition.lighthouseFirstTwin", lighthouseFirstTwin);
        await data.VisualAsync(lighthouseTwin, lighthouseFirstTwin, VisualType.Cover, Images.Portrait(0.56));
        await data.VisualAsync(lighthouseTwin, lighthouseFirstTwin, VisualType.Plate, Images.Landscape(0.42));
        // An album wished for as a whole, saved again outside its series: to merge with « Le Récif d'argent », which has an
        // edition, the intent on the whole album being withdrawn (fonctionnel/regles-metier/fusion-des-fiches.md).
        var reefTwin = await data.AlbumAsync(OneShot(TwinWishedAlbumTitle, 2022, 6, [adventure], [], [Credit(arnaud, ContributionRole.Scenarist)]));
        await data.IntentOnAlbumAsync(reefTwin);

        // Wished for in one edition, the only one of the album, outside the collection: the intent may turn into one on the
        // whole album (visuel/listes/saisie-selon-l-entite.md). Its edition, with a cover, gives the album its cover, on
        // its record as on its cards (fonctionnel/regles-metier/couverture-d-un-album.md).
        var tide = await data.AlbumAsync(OneShot(WishedForOnlyTitle, 2024, 9, [adventure], [], [Credit(arnaud, ContributionRole.Scenarist), Credit(keita, ContributionRole.Illustrator)]));
        var tideIntents = await data.IntentOnEditionAsync(tide, new PurchaseIntentEditionContent(horizon.Id, null, 2024, null, null, null, null, null, null, null, true));
        await data.VisualAsync(tide, tideIntents.Intents.Single().EditionId!.Value, VisualType.Cover, Images.Portrait(0.92));

        // The latest writes, which the home page of the administration presents (visuel/administration/contenu.md, Dernières
        // modifications), each leading to its page: after the edition and the intent of the tide above, addressed by their
        // album, a series, a publisher and its new collection, entered with it; then a record modified, under its new name,
        // and a record deleted, left out of the latest changes.
        await data.ModifySeriesAsync(moons, series => series with { PersonalNotes = "Relue en entier, de la première à la dernière lune." });
        await data.ModifyPublisherAsync(blackPlate.Id, "https://www.example.com/planche-noire/catalogue", "Nuit blanche");
        await data.RenameGenreAsync(western, "Western spaghetti");
        await data.DeleteGenreAsync(await data.GenreAsync(DeletedGenre));

        await LoadAudienceAsync(data, fog.Id, tide.Id, moons, brume);
        return data.Landmarks;
    }

    // The cases of the indicators of the audience measurement (fonctionnel/mesure-audience.md, Indicateurs): visitors on each
    // type of device, under three engines, and the administrator; a record presented again at once and one presented once, a
    // search repeated at once; most functions never used. The API dates each usage itself, at the load, so that they all fall
    // in its month: the months before it are left to the tests of the screen. The keys are those the frontend follows
    // (src/Bdtheque.Frontend/Audience/AudienceFunction.cs), which the validation data cannot reference.
    // The screens of the records of the consultation, under their keys.
    private const string SeriesScreen = "series";
    private const string AlbumScreen = "album";

    private static async Task LoadAudienceAsync(Loading data, Guid fog, Guid tide, Guid moons, Guid brume)
    {
        await data.VisitAsync(false, DeviceType.Smartphone, RenderingEngine.WebKit, "18.2",
            Screen(SeriesScreen, RecordType.Series, moons), Screen(AlbumScreen, RecordType.Album, fog), Screen(AlbumScreen, RecordType.Album, fog),
            Screen(AlbumScreen, RecordType.Album, tide), Screen(SeriesScreen, RecordType.Series, moons), Screen("author", RecordType.Author, brume));
        await data.VisitAsync(false, DeviceType.Computer, RenderingEngine.Gecko, "133",
            Screen(SeriesScreen, RecordType.Series, moons), Screen(AlbumScreen, RecordType.Album, fog), Action("album.visual", $"edition={fog}&visual=1"));
        await data.VisitAsync(false, DeviceType.Tablet, RenderingEngine.WebKit, "17.6", Screen(SeriesScreen, RecordType.Series, moons));
        await data.VisitAsync(false, DeviceType.Computer, RenderingEngine.Blink, "131",
            Screen(SeriesScreen, RecordType.Series, moons));
        await data.VisitAsync(true, DeviceType.Computer, RenderingEngine.Blink, "131",
            Screen("admin.albums"), Action("admin.albums.search", "q=phare"), Action("admin.albums.search", "q=phare"),
            Screen("admin.album", RecordType.Album, fog));
    }

    private static Contracts.Audience.FunctionUse Screen(string function, RecordType? type = null, Guid? record = null) =>
        new(function, type is { } presented ? new Contracts.Audience.PresentedRecord(presented, record!.Value) : null, null);

    private static Contracts.Audience.FunctionUse Action(string function, string parameters) => new(function, null, parameters);

    /// <summary>A universe at the top of the hierarchy, without series nor album, to attach to a parent created on the spot.</summary>
    public const string UnattachedUniverse = "Îles du Couchant";

    /// <summary>A genre whose label differs from another typed only by its case and its accents.</summary>
    public const string AccentedGenre = "Épopée";

    /// <summary>The author « Émile Arnaud » saved again under a misspelled name, to merge with him.</summary>
    public const string TwinAuthorLastName = "Arnaut";

    /// <summary>The genre « Science-fiction » saved again under its abbreviation, to merge with it.</summary>
    public const string TwinGenre = "SF";

    /// <summary>The series « 13 Lunes » saved again under its title in words, to merge with it.</summary>
    public const string TwinSeriesTitle = "Treize Lunes";

    /// <summary>The publisher « Éditions du Lagon » saved again under a shortened name, to merge with it.</summary>
    public const string TwinPublisherName = "Éditions Lagon";

    /// <summary>The universe « Ombrelune » saved again, under another parent, to merge with it.</summary>
    public const string TwinUniverse = "ombrelune";

    /// <summary>
    /// A duplicate of « Ombrelune » saved under one of its sub-universes, to merge with it: its parent cannot be kept.
    /// </summary>
    public const string NestedTwinUniverse = "Ombrelune (ancienne)";

    /// <summary>A universe saved again under itself, of the same name, to merge with it, nothing but their homonyms to choose.</summary>
    public const string SunkenSeasUniverse = "Mers d'Ombre";

    /// <summary>The album « Le Phare aux mille lanternes » saved again under its title in figures, to merge with it.</summary>
    public const string TwinAlbumTitle = "Le Phare aux 1000 lanternes";

    /// <summary>The personal reference of the edition saved again of « Le Phare aux mille lanternes », to merge with its first edition.</summary>
    public const string TwinEditionReference = "Étagère B-12";

    /// <summary>The album « Le Récif d'argent », wished for as a whole, saved again outside its series, to merge with it.</summary>
    public const string TwinWishedAlbumTitle = "Le Récif d'Argent";

    /// <summary>A genre created then deleted, which the latest changes leave out.</summary>
    public const string DeletedGenre = "Genre supprimé";

    private static async Task LoadLongSeriesAsync(
        Loading data, Publisher lagoon, Publisher bubbles, Guid[] genres, Guid universe, Guid specialIssueUniverse, ContributionContent[] credits)
    {
        var series = await data.SeriesAsync(Series(LongSeriesTitle, SeriesStatus.InProgress,
            Template(lagoon.Id, lagoon.Collections[0], EditionFormat.Standard, BindingType.Hardcover), genres, [universe], credits) with
        {
            TheoreticalVolumeCount = 30,
            Summary = "Dans la cité d'Ombrelune, les veilleurs gardent les lanternes qui retiennent la marée des songes.",
            PersonalNotes = "Collection commencée en 1999.",
        });
        data.Landmark("series.longSeries", series);

        for (var volume = 1; volume <= LongSeriesVolumeTitles.Length; volume++)
        {
            // Missing from the catalogue: the gaps of the series.
            if (volume is not (13 or 20))
                await LoadLongSeriesVolumeAsync(data, lagoon, series, volume);
        }

        await LoadLongSeriesSpecialsAsync(data, lagoon, bubbles, series, specialIssueUniverse);
    }

    private static async Task LoadLongSeriesVolumeAsync(Loading data, Publisher lagoon, Guid series, int volume)
    {
        // The last volume is announced, to be published.
        var year = volume == LongSeriesVolumeTitles.Length ? data.Today.Year + 1 : 1998 + volume;
        var title = LongSeriesVolumeTitles[volume - 1];
        var album = await data.AlbumAsync(Album(title.Length > 0 ? title : null, series, volume, year,
            month: volume % 3 == 0 ? 1 + volume % 12 : null, rating: volume % 4 == 0 ? null : (AlbumRating)(1 + volume % 5)));
        // A volume of the long series, for its record in the series and its intents (guide of validation of a theme).
        if (volume == 23)
            data.Landmark("album.ultimateWatch", album.Id);

        switch (volume)
        {
            // Catalogued, neither owned nor wished for.
            case 22:
                return;
            // Announced: wished for as a whole.
            case 24:
                await data.IntentOnAlbumAsync(album);
                return;
        }

        var francs = year < 2002;
        var edition = await data.EditionAsync(album, Owned(lagoon.Id, lagoon.Collections[0], year, LongSeriesAcquisition(volume),
            new DateOnly(year, 1 + volume % 12, 1 + volume % 27)) with
        {
            Isbn = Isbn($"9791091234{volume:D2}"), PageCount = 48 + volume % 3 * 8, IsSecondHand = volume % 6 == 0,
            // Most volumes with a category, every one of them, some without (at least half of the owned editions have one).
            Category = (volume % 4) switch
            {
                1 or 3 => EditionCategory.FirstEdition,
                2 => EditionCategory.SpecialEdition,
                _ => volume % 8 == 0 ? EditionCategory.LimitedEdition : null,
            },
            AcquisitionAmount = francs ? 59m + volume : 9.50m + volume / 2m, AcquisitionCurrency = francs ? "FRF" : "EUR",
        });

        // Owned without cover.
        if (volume is not (10 or 11 or 12))
            await data.VisualAsync(album, edition, VisualType.Cover, Images.Portrait(volume / 24d));

        // Owned, and wished for again in two other editions: its limited edition, every fact of it known, and a reissue of
        // which only the year is (visuel/fiche-album/contenu.md, Intentions d'acquisition).
        if (volume == 23)
        {
            await data.IntentOnEditionAsync(album, new PurchaseIntentEditionContent(lagoon.Id, lagoon.Collections[0], 2022, Isbn("979109123450"),
                BindingType.Hardcover, BookOrientation.Portrait, ReadingDirection.LeftToRight, EditionFormat.Large, 96, EditionCategory.LimitedEdition, IsColor: true));
            await data.IntentOnEditionAsync(album, new PurchaseIntentEditionContent(lagoon.Id, null, 2025, null, null, null, null, null, null, null, true));
        }
    }

    // The omnibuses and the special issues of the long series.
    private static async Task LoadLongSeriesSpecialsAsync(Loading data, Publisher lagoon, Publisher bubbles, Guid series, Guid specialIssueUniverse)
    {
        var firstOmnibus = await data.AlbumAsync(Album(null, series, 1, 2010) with { Type = AlbumType.Omnibus, StartVolumeNumber = 1, EndVolumeNumber = 4 });
        var firstOmnibusEdition = await data.EditionAsync(firstOmnibus, Owned(lagoon.Id, lagoon.Collections[1], 2010, AcquisitionMode.Purchase, new DateOnly(2010, 11, 20)) with
        {
            Isbn = Isbn("979109123460"), PageCount = 192, AcquisitionAmount = 29.95m, AcquisitionCurrency = "EUR",
        });
        await data.VisualAsync(firstOmnibus, firstOmnibusEdition, VisualType.Cover, Images.Portrait(0.33));
        await data.AlbumAsync(Album(null, series, 2, 2012) with { Type = AlbumType.Omnibus, StartVolumeNumber = 5, EndVolumeNumber = 8 });

        var bestiary = await data.AlbumAsync(Album("Le Bestiaire des marées", series, 1, 2004) with { IsSpecialIssue = true, UniverseIds = [specialIssueUniverse] });
        var bestiaryEdition = await data.EditionAsync(bestiary, Owned(lagoon.Id, null, 2004, AcquisitionMode.Purchase, new DateOnly(2004, 9, 1)) with
        {
            AcquisitionAmount = 14m, AcquisitionCurrency = "EUR",
        });
        await data.VisualAsync(bestiary, bestiaryEdition, VisualType.Cover, Images.Landscape(0.16));
        var sketchbook = await data.AlbumAsync(Album("Carnet de croquis", series, null, 2016) with { IsSpecialIssue = true });
        var sketchbookEdition = await data.EditionAsync(sketchbook, Owned(bubbles.Id, null, 2016, AcquisitionMode.Purchase, new DateOnly(2017, 1, 15)) with
        {
            Format = EditionFormat.Special, Category = EditionCategory.LimitedEdition, IsColor = false, AcquisitionAmount = 22m, AcquisitionCurrency = "EUR",
        });
        await data.VisualAsync(sketchbook, sketchbookEdition, VisualType.Cover, Images.Portrait(0.70));
        var tales = await data.AlbumAsync(Album("Les Contes de la Cité", series, null, 2020) with { Type = AlbumType.Omnibus, IsSpecialIssue = true });
        await data.EditionAsync(tales, Owned(lagoon.Id, lagoon.Collections[0], 2020, AcquisitionMode.Purchase, new DateOnly(2020, 12, 5)) with
        {
            Category = EditionCategory.SpecialEdition, AcquisitionAmount = 35m, AcquisitionCurrency = "EUR",
        });
    }

    private static AcquisitionMode LongSeriesAcquisition(int volume) => volume switch
    {
        5 => AcquisitionMode.Gift,
        9 => AcquisitionMode.Trade,
        _ => AcquisitionMode.Purchase,
    };

    private static ContributionContent Credit(Guid author, ContributionRole role) => new(author, role);

    private static SeriesEditionTemplate Template(Guid? publisher, Guid? collection, EditionFormat? format, BindingType? binding = null) =>
        new(publisher, collection, null, EditionCondition.Excellent, binding, BookOrientation.Portrait, ReadingDirection.LeftToRight, format, true);

    private static SeriesContent Series(
        string title, SeriesStatus? status, SeriesEditionTemplate template, Guid[] genres, Guid[] universes, ContributionContent[] credits) =>
        new(title, null, status, null, false, false, false, null, null, template, genres, universes, credits);

    // Without contributions of its own, an album attached to a series gets those of the series (AlbumAsync).
    private static AlbumContent Album(string? title, Guid series, int? volume, int year, int? month = null, AlbumRating? rating = null) =>
        new(title, null, series, AlbumType.Regular, false, volume, null, null, year, month, null, null, rating, [], [], []);

    private static AlbumContent OneShot(string title, int year, int? month, Guid[] genres, Guid[] universes, ContributionContent[] credits) =>
        new(title, null, null, AlbumType.Regular, false, null, null, null, year, month,
            "Un récit complet en un seul album.", null, AlbumRating.Good, genres, universes, credits);

    private static EditionContent Owned(Guid publisher, Guid? collection, int year, AcquisitionMode mode, DateOnly? acquiredOn) =>
        new(publisher, collection, year, null, BindingType.Hardcover, BookOrientation.Portrait, ReadingDirection.LeftToRight, EditionFormat.Standard,
            48, null, false, true, EditionCondition.Excellent, mode, false, acquiredOn, null, null, false, null, null, null, null);

    // An ISBN-13 from its first twelve digits, with its check digit.
    private static string Isbn(string digits) => digits + CheckDigit(digits);

    private static string WrongIsbn(string digits) => digits + (CheckDigit(digits) + 1) % 10;

    private static int CheckDigit(string digits) =>
        (10 - digits.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3)).Sum() % 10) % 10;

    private sealed record Publisher(Guid Id, Guid[] Collections);

    /// <summary>An album being loaded, with the version its next write sends back.</summary>
    private sealed class AlbumWrite(Guid id, uint version)
    {
        public Guid Id { get; } = id;
        public uint Version { get; set; } = version;
    }

    /// <summary>The calls to the administration API, which stop the load at the first refusal, with its reason.</summary>
    private sealed class Loading(HttpClient client, DateOnly today, CancellationToken cancellationToken)
    {
        private readonly SortedDictionary<string, Guid> _landmarks = new(StringComparer.Ordinal);

        /// <summary>The day of the load, in universal time.</summary>
        public DateOnly Today => today;

        /// <summary>The records named for the guide of validation of a theme, under their key.</summary>
        public IReadOnlyDictionary<string, Guid> Landmarks => _landmarks;

        /// <summary>Names a record for the guide of validation of a theme; a key is given once.</summary>
        public void Landmark(string key, Guid id) => _landmarks.Add(key, id);

        public async Task<Guid> GenreAsync(string label) =>
            (await PostAsync<CreateGenreRequest, GenreForm>("/admin/genres", new(label))).Id;

        public async Task RenameGenreAsync(Guid id, string label)
        {
            var genre = await GetAsync<GenreForm>($"/admin/genres/{id}");
            using var response = await client.PutAsJsonAsync($"/admin/genres/{id}", new UpdateGenreRequest(label, genre.Version), cancellationToken);
            await ReadAsync<GenreForm>(response);
        }

        // As the administration confirms a deletion: with the version of the record and the fingerprint of its impact.
        public async Task DeleteGenreAsync(Guid id)
        {
            var genre = await GetAsync<GenreForm>($"/admin/genres/{id}");
            var impact = await GetAsync<Contracts.Deletion.DeletionImpact>($"/admin/genres/{id}/deletion-impact");
            using var response = await client.DeleteAsync(
                $"/admin/genres/{id}?version={genre.Version}&fingerprint={Uri.EscapeDataString(impact.Fingerprint)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                await ReadAsync<object>(response);
        }

        public async Task<Guid> UniverseAsync(string name, string? description, Guid? parent) =>
            (await PostAsync<CreateUniverseRequest, UniverseForm>("/admin/universes", new(name, description, parent))).Id;

        public async Task<Publisher> PublisherAsync(string name, string? website, params string[] collections)
        {
            // Its collections created with it, as its entry form saves them; named back in the order given.
            var publisher = await PostAsync<PublisherContent, PublisherForm>(
                "/admin/publishers", new(name, website, [.. collections.Select(c => new PublisherCollectionContent(null, c))]));
            return new Publisher(publisher.Id, [.. collections.Select(c => publisher.Collections.Single(created => created.Name == c).Id)]);
        }

        public async Task<Guid> AuthorAsync(
            string? lastName = null, string? firstName = null, string? pseudonym = null, string? biography = null, string? nationality = null) =>
            (await PostAsync<CreateAuthorRequest, AuthorForm>("/admin/authors", new(lastName, firstName, pseudonym, biography, nationality))).Id;

        public async Task<Guid> SeriesAsync(SeriesContent content) =>
            (await PostAsync<SeriesContent, SeriesForm>("/admin/series", content)).Id;

        // As the entry form does once the series is chosen, an album attached to a series gets the authors it gives it
        // (fonctionnel/regles-metier/initialisation-des-contributions-depuis-la-serie.md).
        public async Task ModifySeriesAsync(Guid id, Func<SeriesContent, SeriesContent> change)
        {
            var series = await GetAsync<SeriesForm>($"/admin/series/{id}");
            using var response = await client.PutAsJsonAsync(
                $"/admin/series/{id}", new UpdateSeriesRequest(change(series.Content), series.Version), cancellationToken);
            await ReadAsync<SeriesForm>(response);
        }

        // As its entry form saves it: its collections sent whole, those added without identifier.
        public async Task ModifyPublisherAsync(Guid id, string? website, params string[] addedCollections)
        {
            var publisher = await GetAsync<PublisherForm>($"/admin/publishers/{id}");
            var content = new PublisherContent(publisher.Name, website,
                [.. publisher.Collections.Select(c => new PublisherCollectionContent(c.Id, c.Name)), .. addedCollections.Select(c => new PublisherCollectionContent(null, c))]);
            using var response = await client.PutAsJsonAsync(
                $"/admin/publishers/{id}", new UpdatePublisherRequest(content, publisher.Version), cancellationToken);
            await ReadAsync<PublisherForm>(response);
        }

        public async Task ModifyAlbumAsync(Guid id, Func<AlbumContent, AlbumContent> change)
        {
            var album = await GetAsync<AlbumForm>($"/admin/albums/{id}");
            using var response = await client.PutAsJsonAsync(
                $"/admin/albums/{id}", new UpdateAlbumRequest(change(album.Content), album.Version), cancellationToken);
            await ReadAsync<AlbumForm>(response);
        }

        public async Task<AlbumWrite> AlbumAsync(AlbumContent content)
        {
            if (content.SeriesId is { } series)
            {
                var given = await PostAsync<SeriesAlbumContributionsRequest, SeriesAlbumContributions>(
                    $"/admin/series/{series}/album-contributions", new SeriesAlbumContributionsRequest(true, null, content.Contributions));
                if (given.Applied)
                    content = content with { Contributions = [.. given.Contributions.Select(c => new ContributionContent(c.Author.Id, c.Role))] };
            }

            var album = await PostAsync<AlbumContent, AlbumForm>("/admin/albums", content);
            return new AlbumWrite(album.Id, album.Version);
        }

        public async Task<Guid> EditionAsync(AlbumWrite album, EditionContent content)
        {
            var edition = await PostAsync<CreateEditionRequest, EditionForm>($"/admin/albums/{album.Id}/editions", new(content, album.Version));
            album.Version = edition.AlbumVersion;
            return edition.Id;
        }

        /// <summary>A saved search of the editions of a collection of a publisher, which designates it.</summary>
        public Task<Guid> SavedSearchOfCollectionAsync(string name, Guid collection) =>
            SavedSearchAsync(name, EntityKind.Edition, new SearchLink("publisherCollection", RecordIs(collection)));

        /// <summary>A saved search of the albums classed under a genre, which designates it.</summary>
        public Task<Guid> SavedSearchOfGenreAsync(string name, Guid genre) =>
            SavedSearchAsync(name, EntityKind.Album, new SearchLink("genres", RecordIs(genre), new SearchQuantifier(SearchQuantifierKind.Any)));

        /// <summary>A saved search of the albums that designates one of them.</summary>
        public Task<Guid> SavedSearchAsync(string name, Guid album) => SavedSearchAsync(name, EntityKind.Album, RecordIs(album));

        /// <summary>
        /// A saved search, described or not, whose <paramref name="variables"/> are the pointers to its variable conditions.
        /// </summary>
        public async Task<Guid> SavedSearchAsync(
            string name, EntityKind entity, SearchCondition criteria, string? description = null, IReadOnlyList<string>? variables = null) =>
            (await PostAsync<SavedSearchContent, SavedSearchForm>(
                "/admin/saved-searches", new(name, description, entity, criteria, variables ?? []))).Id;

        /// <summary>A saved search named for the guide of validation of a theme under <paramref name="landmark"/>.</summary>
        public async Task SavedSearchAsync(
            string landmark, string name, EntityKind entity, SearchCondition criteria, string? description = null, IReadOnlyList<string>? variables = null) =>
            Landmark(landmark, await SavedSearchAsync(name, entity, criteria, description, variables));

        // The criterion of a saved search that designates a record: the record compared to it.
        private static SearchCriterion RecordIs(Guid record) => new("record", SearchComparison.Is, [record.ToString()]);

        /// <summary>
        /// Draws the edition in the spotlight of the days around today in universal time, which cover the date of the browser
        /// of the validation, whatever its time zone.
        /// </summary>
        public async Task SpotlightAroundTodayAsync()
        {
            foreach (var day in new[] { today.AddDays(-1), today, today.AddDays(1) })
                await GetAsync<Contracts.Catalog.SpotlightColors>($"/catalog/spotlight/colors?day={day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        public async Task VisualAsync(AlbumWrite album, Guid edition, VisualType type, byte[] image)
        {
            var file = new ByteArrayContent(image);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            using var form = new MultipartFormDataContent
            {
                { file, UploadVisualFields.File, "visual.png" },
                { new StringContent(type.ToString()), UploadVisualFields.Type },
                { new StringContent(album.Version.ToString(CultureInfo.InvariantCulture)), UploadVisualFields.AlbumVersion },
            };
            using var response = await client.PostAsync($"/admin/albums/{album.Id}/editions/{edition}/visuals", form, cancellationToken);
            album.Version = (await ReadAsync<EditionVisualsForm>(response)).AlbumVersion;
        }

        /// <summary>The error of the ISBN of an edition accepted as it is (fonctionnel/regles-metier/validation-de-l-isbn.md).</summary>
        public async Task AcceptIsbnErrorAsync(AlbumWrite album, Guid edition)
        {
            using var response = await client.PostAsJsonAsync(
                $"/admin/albums/{album.Id}/editions/{edition}/isbn-acceptance", new IsbnActionRequest(album.Version), cancellationToken);
            if (!response.IsSuccessStatusCode)
                await ReadAsync<object>(response);
            album.Version = (await GetAsync<AlbumForm>($"/admin/albums/{album.Id}")).Version;
        }

        /// <summary>An intent on the album itself; the intents of the album after it.</summary>
        public Task<PurchaseIntentsForm> IntentOnAlbumAsync(AlbumWrite album) => IntentAsync(album, null);

        /// <summary>An intent on a new edition of the album; the intents of the album after it.</summary>
        public Task<PurchaseIntentsForm> IntentOnEditionAsync(AlbumWrite album, PurchaseIntentEditionContent edition) => IntentAsync(album, edition);

        private async Task<PurchaseIntentsForm> IntentAsync(AlbumWrite album, PurchaseIntentEditionContent? edition)
        {
            var intents = await PostAsync<CreatePurchaseIntentRequest, PurchaseIntentsForm>(
                $"/admin/albums/{album.Id}/purchase-intents", new(edition, album.Version));
            album.Version = intents.AlbumVersion;
            return intents;
        }

        /// <summary>A visit of the audience measurement and its usages, as the frontend records them (<c>/audience</c>).</summary>
        public async Task VisitAsync(
            bool administrator, DeviceType device, RenderingEngine engine, string version, params Contracts.Audience.FunctionUse[] uses)
        {
            var visit = await PostAsync<Contracts.Audience.OpenVisitRequest, Contracts.Audience.OpenedVisit>(
                "/audience/visits", new(administrator, device, engine, version, uses[0]));
            foreach (var use in uses.Skip(1))
            {
                using var response = await client.PostAsJsonAsync($"/audience/visits/{visit.VisitId}/usages", use, cancellationToken);
                if (!response.IsSuccessStatusCode)
                    await ReadAsync<object>(response);
            }
        }

        private async Task<T> GetAsync<T>(string path)
        {
            using var response = await client.GetAsync(path, cancellationToken);
            return await ReadAsync<T>(response);
        }

        private async Task<TResponse> PostAsync<TRequest, TResponse>(string path, TRequest request)
        {
            using var response = await client.PostAsJsonAsync(path, request, cancellationToken);
            return await ReadAsync<TResponse>(response);
        }

        private async Task<T> ReadAsync<T>(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} refused ({(int)response.StatusCode}): "
                    + await response.Content.ReadAsStringAsync(cancellationToken),
                    null, response.StatusCode);
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new InvalidOperationException($"Empty response to {response.RequestMessage?.RequestUri}.");
        }
    }
}
