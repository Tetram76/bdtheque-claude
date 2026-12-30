using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Enums;
using Bdtheque.Frontend.Components.Merge;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Tests.Controls;

/// <summary>
/// What every merge presents the same (visuel/fusion/fusion-de-deux-fiches.md): a data to choose, what passes to the record,
/// what is left to choose and the confirmation, in the future.
/// </summary>
public sealed class MergeTests : BunitContext
{
    private static readonly DateTimeOffset Modified = new(2026, 4, 18, 10, 0, 0, TimeSpan.Zero);

    public MergeTests() =>
        Services.AddLogging().AddLocalization().AddSingleton<Bdtheque.Frontend.Formatting.IsbnFormatter>().AddSingleton<Bdtheque.Frontend.Formatting.RecordLabels>()
            .AddSingleton<Bdtheque.Frontend.Formatting.Citation>()
            .AddScoped(_ => new Bdtheque.Frontend.Formatting.BrowserTimeZone { Name = "Europe/Paris" }).AddScoped<Bdtheque.Frontend.Formatting.DisplayFormatter>();

    private MergeTexts Texts => new(Services.GetRequiredService<IStringLocalizer<MergeTexts>>(), Services.GetRequiredService<Bdtheque.Frontend.Formatting.Citation>());

    [Fact]
    public async Task Choice_OfTwoValues_OffersBoth_AndRetainsTheOneClicked()
    {
        MergeSide? retained = null;
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-last-name").Add(p => p.Label, "Nom").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Gotlieb").Add(p => p.Second, "Gotlib")
            .Add(p => p.SelectedChanged, side => retained = side));

        var radios = choice.FindAll("input[type=radio]");
        Assert.Equal(2, radios.Count);
        Assert.All(radios, radio => Assert.False(radio.HasAttribute("checked")));

        await choice.ChangeAsync("input[value=Second]", true);

        Assert.Equal(MergeSide.Second, retained);
    }

    // A data still to choose carries a pill « Conflit » in its name, which leaves as soon as a value is chosen; a data with nothing
    // to choose never carries it (visuel/fusion/fusion-de-deux-fiches.md, decisions of the user, #819).
    [Theory]
    [InlineData("Gotlieb", "Gotlib", null, null, true)]
    [InlineData("Gotlieb", "Gotlib", MergeSide.First, null, false)]
    [InlineData("Marcel", "Marcel", null, null, false)]
    [InlineData("Univers Hugo Pratt", "Corto Maltese", MergeSide.First, MergeSide.Second, false)]
    public void Choice_StillToChoose_IsMarkedConflict_InItsName(string first, string second, MergeSide? selected, MergeSide? impossible, bool conflict)
    {
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-last-name").Add(p => p.Label, "Nom").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, first).Add(p => p.Second, second).Add(p => p.Selected, selected).Add(p => p.Impossible, impossible));

        Assert.Equal(conflict ? ["Conflit"] : [], choice.FindAll(".merge-choice-label .merge-choice-conflict").Select(pill => pill.TextContent));
        // The radio group, if any, keeps the name of the data as its name, the pill describing it, which screen readers say with
        // it: the color is not the only signal.
        if (choice.FindAll("[role=radiogroup]") is [var group])
        {
            Assert.Equal("Nom", choice.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent);
            Assert.Equal(conflict ? "Conflit" : null, group.GetAttribute("aria-describedby") is { } described ? choice.Find($"#{described}").TextContent : null);
        }
    }

    // A long text cut to four lines unfolds in its place by « Lire la suite », which becomes « Réduire »; unfolding it chooses
    // nothing (decision of the user, #819). The browser alone knows whether the text is cut (wwwroot/clamp-text.js): the button is
    // there for every long value, shown by the style once the script finds it cut.
    [Fact]
    public async Task Choice_OfALongText_UnfoldsIt_WithoutChoosingIt()
    {
        var chosen = false;
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-biography").Add(p => p.Label, "Biographie").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Né à Paris en 1934…").Add(p => p.Second, null).Add(p => p.Long, true)
            .Add(p => p.SelectedChanged, _ => chosen = true));

        var text = Assert.Single(choice.FindAll("app-clamp-text"));
        Assert.Equal("Né à Paris en 1934…", text.QuerySelector(".merge-choice-value[data-long]")!.TextContent);
        Assert.Null(text.QuerySelector("label .merge-choice-more"));
        var more = text.QuerySelector(".merge-choice-more")!;
        Assert.Equal(("Lire la suite", "false"), (more.TextContent, more.GetAttribute("aria-expanded")));
        Assert.False(text.HasAttribute("data-expanded"));

        await choice.ClickAsync(".merge-choice-more");

        text = choice.Find("app-clamp-text");
        Assert.True(text.HasAttribute("data-expanded"));
        Assert.Equal(("Réduire", "true"), (text.QuerySelector(".merge-choice-more")!.TextContent, text.QuerySelector(".merge-choice-more")!.GetAttribute("aria-expanded")));
        Assert.False(chosen);

        await choice.ClickAsync(".merge-choice-more");

        Assert.False(choice.Find("app-clamp-text").HasAttribute("data-expanded"));
    }

    // A short text, or a long one missing, has nothing to unfold.
    [Fact]
    public void Choice_OfAShortText_HasNothingToUnfold()
    {
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-name").Add(p => p.Label, "Nom").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Gotlieb").Add(p => p.Second, "Gotlib"));
        var missing = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-biography").Add(p => p.Label, "Biographie").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Né à Paris en 1934…").Add(p => p.Second, null).Add(p => p.Long, true));

        Assert.Empty(choice.FindAll("app-clamp-text, .merge-choice-more"));
        Assert.Single(missing.FindAll("app-clamp-text"));
    }

    [Fact]
    public void Choice_OfAValueMissingOnOneSide_OffersTheMissingValueToo()
    {
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-pseudonym").Add(p => p.Label, "Pseudonyme").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Gotlib").Add(p => p.Second, null).Add(p => p.Selected, MergeSide.First));

        Assert.Equal(2, choice.FindAll("input[type=radio]").Count);
        Assert.Equal("Non renseigné", choice.FindAll(".merge-choice-option")[1].QuerySelector(".visually-hidden")!.TextContent);
    }

    [Fact]
    public void Choice_OfTheSameValue_PresentsItOnce_WithNothingToChoose()
    {
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-first-name").Add(p => p.Label, "Prénom").Add(p => p.FirstRecord, "Gotlib").Add(p => p.SecondRecord, "Marcel Gotlib")
            .Add(p => p.First, "Marcel").Add(p => p.Second, "Marcel"));

        Assert.Empty(choice.FindAll("input[type=radio]"));
        Assert.Equal("Marcel", choice.Find(".merge-choice-same .merge-choice-value").TextContent);
        Assert.Equal("Identique dans les deux fiches", choice.Find(".merge-choice-same .merge-choice-note").TextContent);
    }

    // What was linked to both is said common, never a duplicate removed: nothing of it is lost (decision of the user).
    [Theory]
    [InlineData(24, 3, 1, "les 24 de «\u00A0Gotlib\u00A0» et les 3 de «\u00A0Marcel Gotlib\u00A0», dont 1 commun aux deux fiches")]
    [InlineData(2, 1, 1, "les 2 de «\u00A0Gotlib\u00A0» et celui de «\u00A0Marcel Gotlib\u00A0», dont 1 commun aux deux fiches")]
    [InlineData(0, 3, 0, "les 3 de «\u00A0Marcel Gotlib\u00A0»")]
    public void Links_SayWhereEachTypeComesFrom(int first, int second, int common, string detail)
    {
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Album, first + second - common, first, second, common)])
            .Add(p => p.FirstName, "Gotlib").Add(p => p.SecondName, "Marcel Gotlib")
            .Add(p => p.Count, link => $"Crédité sur {link.Total} albums"));

        Assert.Equal(detail, links.Find(".merge-links-detail").TextContent);
    }

    [Fact]
    public void Links_InTheOrderOfTheEntityTypes_AgreeInGender_AndLeaveOutAnEmptyType()
    {
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Series, 2, 2, 1, 1), new MergeLinkCount(EntityKind.Album, 0, 0, 0, 0)])
            .Add(p => p.FirstName, "Gotlib").Add(p => p.SecondName, "Marcel Gotlib")
            .Add(p => p.Count, link => $"{link.Total}"));

        Assert.Equal(["les 2 de «\u00A0Gotlib\u00A0» et celle de «\u00A0Marcel Gotlib\u00A0», dont 1 commune aux deux fiches"],
            links.FindAll(".merge-links-detail").Select(d => d.TextContent));
    }

    [Theory]
    [InlineData(0, "Tout est choisi", "Tout est choisi")]
    [InlineData(1, "1 donnée reste à choisir", "1 à choisir")]
    [InlineData(2, "2 données restent à choisir", "2 à choisir")]
    public void Pending_SaysWhatIsLeftToChoose(int pending, string text, string shortText)
    {
        Assert.Equal(text, Texts.PendingText(pending));
        Assert.Equal(shortText, Texts.PendingShortText(pending));
    }

    // The confirmation precedes what it says: in the future (decision of the user).
    [Fact]
    public void Confirmation_SaysWhatTheMergeWillDo()
    {
        Assert.Equal("Les deux fiches n'en feront plus qu'une\u00A0: «\u00A0Gotlib\u00A0».", Texts.OneRecord("Gotlib"));
        Assert.Equal("les 2 séries et l'album des deux fiches", Texts.Linked(
            [new MergeLinkCount(EntityKind.Series, 2, 2, 1, 1), new MergeLinkCount(EntityKind.Album, 1, 1, 0, 0)]));
        Assert.Null(Texts.Linked([new MergeLinkCount(EntityKind.Album, 0, 0, 0, 0)]));
    }

    // The records of a publisher are of more than two types: each but the last one is separated by a comma.
    [Fact]
    public void Confirmation_ListsMoreThanTwoTypes_TheLastOneAfterAnd()
    {
        Assert.Equal("les 3 séries, les 2 collections, les 4 éditions et l'intention d'acquisition des deux fiches", Texts.Linked(
        [
            new MergeLinkCount(EntityKind.Series, 3, 1, 2, 0), new MergeLinkCount(EntityKind.PublisherCollection, 2, 1, 2, 1),
            new MergeLinkCount(EntityKind.Edition, 4, 3, 1, 0), new MergeLinkCount(EntityKind.PurchaseIntent, 1, 1, 0, 0),
        ]));
    }

    // The heads of the two merged records are given once, to the view: every block of their data presents them, their detail
    // marked for the style of the view, which presents it in the first group presented only, a block apart of homonyms included
    // (visuel/fusion/fusion-de-deux-fiches.md, #707).
    [Fact]
    public void Data_OfTheMergedRecords_HaveTheHeadsTheViewGives_TheirDetailForTheFirstGroupPresented()
    {
        var view = Render<MergeView>(parameters => parameters
            .Add(p => p.First, new MergeRecordHead(EntityKind.Publisher, "Dupuis", "3 séries · 2 collections", Modified))
            .Add(p => p.Second, new MergeRecordHead(EntityKind.Publisher, "Éditions Dupuis", null, Modified))
            .AddChildContent<MergeData>()
            .AddChildContent<MergeData>(data => data.Add(p => p.Title, "Collections homonymes").Add(p => p.Kicker, "Collections")));

        var blocks = view.FindAll(".merge-data");
        Assert.Equal(["Ce que garde la fiche", "Collections homonymes"], blocks.Select(b => b.QuerySelector("h2")!.TextContent.Trim()));
        // The date in the culture of the request, which this test leaves as it is.
        var date = Services.GetRequiredService<Bdtheque.Frontend.Formatting.DisplayFormatter>().LocalDate(Modified);
        Assert.All(blocks, block => Assert.Equal(
            [$"3 séries · 2 collections · modifié le {date}", $"modifié le {date}"],
            block.QuerySelectorAll(".merge-records-detail").Select(d => d.TextContent.Trim())));
    }

    // A block whose rows sit under the heads of other records (the pairs of homonymous sub-universes) leads with the heads of the
    // two merged records alone, which the style of the view presents when that block is the first group presented.
    [Fact]
    public void Data_InTheLead_PresentsTheHeadsOfTheMergedRecordsAlone()
    {
        var view = Render<MergeView>(parameters => parameters
            .Add(p => p.First, new MergeRecordHead(EntityKind.Universe, "Star Wars", "1 sous-univers", Modified)).Add(p => p.Second, new MergeRecordHead(EntityKind.Universe, "Star wars", null, Modified))
            .AddChildContent<MergeData>(data => data.Add(p => p.Framed, false).Add(p => p.Lead, true).AddChildContent("<p class=\"row\">ignored</p>")));

        var lead = view.Find(".merge-records-lead");
        Assert.Equal(["Star Wars", "Star wars"], lead.QuerySelectorAll(".merge-data-head strong").Select(h => h.TextContent));
        Assert.Equal(2, lead.QuerySelectorAll(".merge-records-detail").Length);
        Assert.Empty(view.FindAll(".row"));
    }

    // A pair of homonyms within a block has the heads of its own two records, their detail always, never that of the merged records.
    [Fact]
    public void Data_OfAPairOfHomonyms_HasTheHeadsOfItsOwnRecords()
    {
        var data = Render<MergeData>(parameters => parameters
            .Add(p => p.Framed, false)
            .Add(p => p.First, new MergeRecordHead(EntityKind.Universe, "Clone Wars", null, Modified)).Add(p => p.Second, new MergeRecordHead(EntityKind.Universe, "Clone wars", null, Modified)));

        Assert.Equal(["Clone Wars", "Clone wars"], data.FindAll(".merge-data-head strong").Select(h => h.TextContent));
        Assert.Equal(2, data.FindAll(".merge-data-head-detail").Count);
        Assert.Empty(data.FindAll(".merge-records-detail"));
        Assert.Empty(data.FindAll(".merge-records-head"));
    }

    // On a smartphone, the heads of the two merged records, one under the other, precede the data of the first group presented
    // (decision of the user, #819): they are marked for the style of the view, which presents them there only, as their detail; the
    // heads of a pair of homonyms are not, each of its values naming its record.
    [Fact]
    public void Data_OfTheMergedRecords_MarkTheirHeads_ForTheSmartphone()
    {
        var view = Render<MergeView>(parameters => parameters
            .Add(p => p.First, new MergeRecordHead(EntityKind.Author, "Gotlib", "crédité sur 2 séries", Modified))
            .Add(p => p.Second, new MergeRecordHead(EntityKind.Author, "Marcel Gotlib", null, Modified))
            .AddChildContent<MergeData>());

        Assert.Equal(["Gotlib", "Marcel Gotlib"], view.FindAll(".merge-records-head strong").Select(h => h.TextContent));
    }

    // The mention of the last modification agrees with the type of the merged records
    // (fonctionnel/presentation/langue-et-culture-d-affichage.md, #863).
    [Theory]
    [InlineData(EntityKind.Album, "modifié le")]
    [InlineData(EntityKind.Author, "modifié le")]
    [InlineData(EntityKind.Edition, "modifiée le")]
    [InlineData(EntityKind.Genre, "modifié le")]
    [InlineData(EntityKind.Publisher, "modifié le")]
    [InlineData(EntityKind.Series, "modifiée le")]
    [InlineData(EntityKind.Universe, "modifié le")]
    public void Data_SaysTheLastModification_InAgreementWithTheTypeOfTheRecords(EntityKind kind, string mention)
    {
        var data = Render<MergeData>(parameters => parameters
            .Add(p => p.Framed, false)
            .Add(p => p.First, new MergeRecordHead(kind, "A", null, Modified)).Add(p => p.Second, new MergeRecordHead(kind, "B", null, Modified)));

        Assert.All(data.FindAll(".merge-data-head-detail"), detail => Assert.StartsWith($"{mention} ", detail.TextContent.Trim(), StringComparison.Ordinal));
    }

    // What is attached to a record, in its head, as its list says it; the saved searches designate the record, said with what
    // passes to it only.
    [Fact]
    public void Head_SaysWhatIsAttachedToTheRecord_WithoutTheSavedSearches()
    {
        Assert.Equal(
            new MergeRecordHead(EntityKind.Genre, "SF", "12 séries · 1 album", Modified),
            Texts.Head(EntityKind.Genre, "SF", [(EntityKind.Series, 12), (EntityKind.Album, 1), (EntityKind.Universe, 0), (EntityKind.SavedSearch, 2)], Modified));
        Assert.Equal(new MergeRecordHead(EntityKind.Genre, "SF", null, Modified), Texts.Head(EntityKind.Genre, "SF", [(EntityKind.SavedSearch, 2)], Modified));
        Assert.Equal(
            new MergeRecordHead(EntityKind.Author, "Gotlib", "crédité sur 2 séries", Modified), Texts.Head(EntityKind.Author, "Gotlib", [(EntityKind.Series, 2)], Modified, "crédité sur {0}"));
        Assert.Equal(
            [(EntityKind.Album, 2), (EntityKind.SavedSearch, 1)],
            MergeTexts.Of([new MergeLinkCount(EntityKind.Album, 3, 1, 2, 0), new MergeLinkCount(EntityKind.SavedSearch, 1, 0, 1, 0)], MergeSide.Second));
    }

    // Every merge counts the saved searches that designated either record (#708), named here, last of what passes to the record.
    [Fact]
    public void Links_OfTheSavedSearches_AreNamedForEveryMerge()
    {
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Album, 2, 2, 0, 0), new MergeLinkCount(EntityKind.SavedSearch, 3, 3, 1, 1)])
            .Add(p => p.FirstName, "Gotlib").Add(p => p.SecondName, "Marcel Gotlib")
            .Add(p => p.Count, link => $"Crédité sur {link.Total} albums"));

        Assert.Equal(
            ["Crédité sur 2 albums les 2 de «\u00A0Gotlib\u00A0»",
             "3 recherches enregistrées les 3 de «\u00A0Gotlib\u00A0» et celle de «\u00A0Marcel Gotlib\u00A0», dont 1 commune aux deux fiches"],
            links.FindAll(".merge-links li").Select(line => line.TextContent.Trim()));
    }

    // The confirmation says what the record will be linked to, then the saved searches that will designate it, last in the order
    // of the entity types, then what else the page says, then, apart, what the merge will delete.
    [Fact]
    public void Confirmation_SaysTheSavedSearchesThatWillDesignateTheRecord_AfterWhatItWillBeLinkedTo()
    {
        var confirmation = Render<MergeConfirmation>(parameters => parameters
            .Add(p => p.Kept, "Gotlib")
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Album, 26, 24, 3, 1), new MergeLinkCount(EntityKind.SavedSearch, 2, 1, 1, 0)])
            .Add(p => p.Linked, (kept, linked) => $"{kept} sera crédité sur {linked}.")
            .Add(p => p.Lines, ["Autre chose."]).Add(p => p.Removals, ["1 genre : «\u00A0Humour\u00A0», de «\u00A0B\u00A0»"]));

        Assert.Equal("La fusion est définitive.", confirmation.Find("p").TextContent);
        Assert.Equal(
            [
                "Les deux fiches n'en feront plus qu'une\u00A0: «\u00A0Gotlib\u00A0».",
                "«\u00A0Gotlib\u00A0» sera crédité sur les 26 albums des deux fiches.",
                "Les 2 recherches enregistrées des deux fiches désigneront «\u00A0Gotlib\u00A0».",
                "Autre chose.",
            ],
            confirmation.FindAll(".merge-impact li").Select(line => line.TextContent));
        Assert.Equal(["1 genre : «\u00A0Humour\u00A0», de «\u00A0B\u00A0»"], confirmation.FindAll(".merge-removals li").Select(line => line.TextContent));
    }

    [Fact]
    public void Designating_OneSavedSearch_OrNone()
    {
        Assert.Equal("La recherche enregistrée des deux fiches désignera «\u00A0SF\u00A0».",
            Texts.Designating([new MergeLinkCount(EntityKind.SavedSearch, 1, 1, 1, 1)], "SF"));
        Assert.Null(Texts.Designating([new MergeLinkCount(EntityKind.SavedSearch, 0, 0, 0, 0)], "SF"));
        Assert.Null(Texts.Designating([new MergeLinkCount(EntityKind.Album, 2, 2, 0, 0)], "SF"));
        // Not with what the record will be linked to.
        Assert.Null(Texts.Linked([new MergeLinkCount(EntityKind.SavedSearch, 2, 2, 0, 0)]));
    }

    // Each ISBN of a label an option or a line of the merge cites is in a block that a line never breaks, however many labels a
    // text cites (fonctionnel/presentation/libelle-d-une-edition.md, #710).
    [Fact]
    public void Texts_ThatCiteTheLabelOfAnEdition_KeepEachIsbnInABlock()
    {
        const string first = "Dupuis [1987] - ISBN\u00A02-8001-1234-5";
        const string second = "Dupuis [1987] - ISBN\u00A0978-2-8001-1234-5";
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-isbn").Add(p => p.Label, "ISBN").Add(p => p.FirstRecord, first).Add(p => p.SecondRecord, second)
            .Add(p => p.First, "ISBN\u00A02-8001-1234-5").Add(p => p.Second, "ISBN\u00A0978-2-8001-1234-5"));
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.PurchaseIntent, 2, 1, 1, 0)])
            .Add(p => p.FirstName, first).Add(p => p.SecondName, second).Add(p => p.Count, link => $"{link.Total} intentions")
            .Add(p => p.Withdrawn, [$"L'intention d'acquisition de l'édition «\u00A0{second}\u00A0» sera retirée."]));
        var confirmation = Render<MergeConfirmation>(parameters => parameters
            .Add(p => p.Kept, first).Add(p => p.Links, [new MergeLinkCount(EntityKind.PurchaseIntent, 1, 1, 0, 0)])
            .Add(p => p.Linked, (kept, linked) => $"{kept} aura {linked}.").Add(p => p.Removals, [$"1 visuel : Couverture, de «\u00A0{second}\u00A0»"]));

        Assert.Equal(4, choice.FindAll(".label-isbn").Count);
        Assert.Equal(["ISBN\u00A02-8001-1234-5", "ISBN\u00A0978-2-8001-1234-5"], links.Find(".merge-links-detail").QuerySelectorAll(".label-isbn").Select(i => i.TextContent));
        Assert.Single(links.Find(".merge-links-withdrawn").QuerySelectorAll(".label-isbn"));
        Assert.Equal(2, confirmation.FindAll(".merge-impact .label-isbn").Count);
        Assert.Single(confirmation.FindAll(".merge-removals .label-isbn"));
    }

    [Fact]
    public void Choice_OfAnImpossibleValue_PresentsIt_WithoutLettingItBeChosen_AndSaysWhy()
    {
        var choice = Render<MergeChoice>(parameters => parameters
            .Add(p => p.Id, "merge-parent").Add(p => p.Label, "Univers parent").Add(p => p.FirstRecord, "Corto Maltese").Add(p => p.SecondRecord, "Corto")
            .Add(p => p.First, "Univers Hugo Pratt").Add(p => p.Second, "Univers Hugo Pratt › Corto Maltese")
            .Add(p => p.Selected, MergeSide.First).Add(p => p.Impossible, MergeSide.Second).Add(p => p.ImpossibleReason, "Impossible."));

        Assert.True(choice.Find("input[value=Second]").HasAttribute("disabled"));
        Assert.False(choice.Find("input[value=First]").HasAttribute("disabled"));
        Assert.Equal(["Impossible."], choice.FindAll(".merge-choice-reason").Select(r => r.TextContent));
    }

    [Fact]
    public void Links_OfSubUniverses_SayTheHomonymsCommon()
    {
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Universe, 3, 2, 3, 2)])
            .Add(p => p.FirstName, "Star Wars").Add(p => p.SecondName, "Star wars")
            .Add(p => p.Count, link => $"{link.Total} sous-univers"));

        Assert.Equal("les 2 de «\u00A0Star Wars\u00A0» et les 3 de «\u00A0Star wars\u00A0», dont 2 communs aux deux fiches", links.Find(".merge-links-detail").TextContent);
    }

    [Fact]
    public void Confirmation_EnumeratesMoreThanTwoTypes()
    {
        Assert.Equal("les 5 séries, les 38 albums et les 5 sous-univers des deux fiches", Texts.Linked(
            [new MergeLinkCount(EntityKind.Series, 5, 4, 2, 1), new MergeLinkCount(EntityKind.Album, 38, 31, 9, 2), new MergeLinkCount(EntityKind.Universe, 5, 3, 4, 2)]));
    }

    // What passes to the record names each type in full, as the confirmation does, when the head of the two records names it short,
    // as the columns of the lists do (decision of the user, #718).
    [Fact]
    public void Links_NameEachTypeInFull_TheHeadShort()
    {
        var links = Render<MergeLinks>(parameters => parameters
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Series, 3, 2, 1, 0), new MergeLinkCount(EntityKind.PurchaseIntent, 3, 2, 1, 0)])
            .Add(p => p.FirstName, "Dargaud").Add(p => p.SecondName, "dargaud"));

        Assert.Equal(["3 séries", "3 intentions d'acquisition"], links.FindAll(".merge-links strong").Select(total => total.TextContent));
        Assert.Equal("3 intentions", Texts.Count(EntityKind.PurchaseIntent, 3));
        Assert.Equal("1 intention d'acquisition", Texts.Passed(EntityKind.PurchaseIntent, 1));
    }

    // A record that holds what passes to it « réunira » it, whatever its type; a genre and an author say their own relation
    // (decision of the user, #718).
    [Fact]
    public void Confirmation_OfARecordThatHoldsWhatPassesToIt_SaysItWillGatherIt()
    {
        var confirmation = Render<MergeConfirmation>(parameters => parameters
            .Add(p => p.Kept, "Dargaud")
            .Add(p => p.Links, [new MergeLinkCount(EntityKind.Series, 3, 2, 1, 0), new MergeLinkCount(EntityKind.PurchaseIntent, 3, 2, 1, 0)]));

        Assert.Contains("« Dargaud » réunira les 3 séries et les 3 intentions d'acquisition des deux fiches.",
            confirmation.FindAll(".merge-impact li").Select(line => line.TextContent));
    }

    // The duplicates the merge makes one with it are said the same, collections of a publisher and sub-universes of a universe,
    // each under the name it keeps (decision of the user, #718).
    [Fact]
    public void Homonyms_SayTheDuplicatesMadeOne_UnderTheNameEachKeeps()
    {
        Assert.Equal("Les collections homonymes n'en feront plus qu'une chacune\u00A0: « Aire Libre » et « Repérages ».",
            Texts.Homonyms(EntityKind.PublisherCollection, ["Aire Libre", "Repérages"]));
        Assert.Equal("Les sous-univers homonymes n'en feront plus qu'un chacun\u00A0: « Clone Wars › Les Jedi ».",
            Texts.Homonyms(EntityKind.Universe, ["Clone Wars › Les Jedi"]));
        Assert.Null(Texts.Homonyms(EntityKind.PublisherCollection, []));
    }

    // A sort key following the title is said as the entry form says it (decision of the user, #718).
    [Fact]
    public void SortKey_FollowingTheTitle_IsSaidAsTheEntryFormSaysIt() =>
        Assert.Equal("Auto, calculée à partir du titre", Texts.AutoSortKey);

    // Every type a merge links is named by the texts of the merge.
    [Theory]
    [InlineData(EntityKind.Series)]
    [InlineData(EntityKind.Album)]
    [InlineData(EntityKind.PublisherCollection)]
    [InlineData(EntityKind.Edition)]
    [InlineData(EntityKind.PurchaseIntent)]
    [InlineData(EntityKind.Universe)]
    [InlineData(EntityKind.SavedSearch)]
    public void Texts_NameEveryTypeAMergeLinks(EntityKind kind) => Assert.True(Texts.Names(kind));
}
