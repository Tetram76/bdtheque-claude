using Bdtheque.Contracts.Catalog;
using Bdtheque.Frontend.Components.Presentation;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Presentation;

/// <summary>
/// The presentation components shared by the screens. They are told apart by what does not depend on the theme (element,
/// role, link, accessible name, the attribute a theme hooks onto), never by their look.
/// </summary>
public sealed class PresentationTests : BunitContext
{
    public PresentationTests() => Services.AddLocalization().AddSingleton<Bdtheque.Frontend.Formatting.Citation>();

    [Fact]
    public void Block_IsASectionTitledAtItsLevel_WithItsContent()
    {
        var block = Render<Block>(parameters => parameters
            .Add(p => p.Title, "Plutôt quel genre ?")
            .Add(p => p.HeadingLevel, 3)
            .AddChildContent("<p>Contenu</p>"));

        var section = block.Find("section.block");
        Assert.Equal("Plutôt quel genre ?", section.QuerySelector("h3.block-title")?.TextContent);
        Assert.NotNull(section.QuerySelector("p"));
        Assert.Null(section.QuerySelector(".block-kicker"));
        Assert.False(section.ClassList.Contains("block-raised"));
    }

    [Fact]
    public void Block_AndButton_AClassOfTheirCaller_IsAddedToTheirOwn()
    {
        // Their own class carries the styles of the theme: a class of the caller (e.g. to place the block) adds to it, never
        // replaces it.
        var block = Render<Block>(parameters => parameters
            .Add(p => p.Title, "Les visuels")
            .Add(p => p.Raised, true)
            .AddUnmatched("class", "edition-visuals")
            .AddUnmatched("id", "visuals"));
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Enregistrer")
            .AddUnmatched("class", "save-bar-save"));

        Assert.Equal(("block block-raised edition-visuals", "visuals"), (block.Find("section").ClassName, block.Find("section").Id));
        Assert.Equal("button save-bar-save", button.Find("button").ClassName);
    }

    [Fact]
    public void Block_CarriesItsKicker_AboveItsTitle_AndCanBeRaised()
    {
        var block = Render<Block>(parameters => parameters
            .Add(p => p.Title, "Saisir à partir d'un ISBN")
            .Add(p => p.Kicker, "Saisie")
            .Add(p => p.Raised, true));

        var header = block.Find("section.block > header");
        Assert.Equal(["block-kicker", "block-title"], header.Children.Select(child => child.ClassName));
        Assert.Equal("H2", header.Children[1].TagName);
        Assert.Contains("block-raised", block.Find("section").ClassList);
    }

    [Fact]
    public void Button_WithAnAddress_IsALink()
    {
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Nouvel album")
            .Add(p => p.Href, "/admin/albums/new")
            .Add(p => p.Variant, ButtonVariant.Primary));

        var link = button.Find("a.button");
        Assert.Equal("/admin/albums/new", link.GetAttribute("href"));
        Assert.Equal("primary", link.GetAttribute("data-variant"));
        Assert.Equal("Nouvel album", link.TextContent.Trim());
    }

    [Fact]
    public async Task Button_WithoutAddress_IsAButtonOfItsType()
    {
        var clicked = false;
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Supprimer définitivement")
            .Add(p => p.Variant, ButtonVariant.Delete)
            .Add(p => p.OnClick, () => clicked = true));

        var element = button.Find("button.button");
        Assert.Equal("button", element.GetAttribute("type"));
        Assert.Equal("delete", element.GetAttribute("data-variant"));
        await button.ClickAsync("button.button");
        Assert.True(clicked);
    }

    [Fact]
    public void Button_ReducedToItsIconOnASmartphone_KeepsItsLabelAsItsName()
    {
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Modifier")
            .Add(p => p.Icon, IconName.Edit)
            .Add(p => p.IconOnlyOnSmartphone, true)
            .Add(p => p.Href, "/admin/albums/1"));

        var link = button.Find("a");
        Assert.NotNull(link.GetAttribute("data-icon-only-on-smartphone"));
        Assert.Equal("true", link.QuerySelector("svg")?.GetAttribute("aria-hidden"));
        Assert.Equal("Modifier", link.QuerySelector(".button-label")?.TextContent);
    }

    [Fact]
    public void Button_ReducedToItsIcon_KeepsItsLabelAsItsNameAndItsTooltip()
    {
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Éditions")
            .Add(p => p.Icon, IconName.Edition)
            .Add(p => p.IconOnly, true)
            .Add(p => p.Href, "/admin/albums/1/editions"));

        var link = button.Find("a");
        Assert.NotNull(link.GetAttribute("data-icon-only"));
        Assert.Equal("Éditions", link.GetAttribute("title"));
        Assert.Equal("Éditions", link.QuerySelector(".button-label")?.TextContent);
    }

    [Fact]
    public void Button_SecondaryByDefault_CanBeDisabled()
    {
        var button = Render<Button>(parameters => parameters
            .Add(p => p.Label, "Enregistrer")
            .Add(p => p.Type, "submit")
            .Add(p => p.Disabled, true));

        var element = button.Find("button");
        Assert.Equal("secondary", element.GetAttribute("data-variant"));
        Assert.Equal("submit", element.GetAttribute("type"));
        Assert.True(element.HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(TagVariant.Filled, "filled")]
    [InlineData(TagVariant.Dashed, "dashed")]
    [InlineData(TagVariant.Possession, "possession")]
    public void Tag_CarriesItsVariant_AndNoRemovalByDefault(TagVariant variant, string expected)
    {
        var tag = Render<Tag>(parameters => parameters.Add(p => p.Variant, variant).Add(p => p.Text, "Possédé"));

        var element = tag.Find(".tag");
        Assert.Equal(expected, element.GetAttribute("data-variant"));
        Assert.Equal("Possédé", element.TextContent.Trim());
        Assert.Empty(tag.FindAll("a"));
    }

    [Fact]
    public void RemovableTag_LeadsToItsRemoval_NamedAfterItsText()
    {
        var tag = Render<Tag>(parameters => parameters
            .Add(p => p.RemoveHref, "/admin/albums?genre=")
            .Add(p => p.Text, "Genre : Aventure"));

        var removal = tag.Find(".tag a");
        Assert.Equal("/admin/albums?genre=", removal.GetAttribute("href"));
        Assert.Equal("Retirer «\u00A0Genre : Aventure\u00A0»", removal.GetAttribute("aria-label"));
    }

    [Fact]
    public void Cover_OfAVisual_IsItsDisplayMedia_RelayedByTheFrontend()
    {
        var visual = Guid.CreateVersion7();

        var cover = Render<Cover>(parameters => parameters.Add(p => p.VisualId, visual));

        var image = cover.Find("img.cover");
        Assert.Equal(VisualMediaRoutes.Display(visual), image.GetAttribute("src"));
        Assert.Equal("", image.GetAttribute("alt"));
        Assert.Empty(cover.FindAll("svg"));
    }

    [Fact]
    public void Cover_WithoutVisual_IsTheGenericVisual()
    {
        var cover = Render<Cover>();

        Assert.Empty(cover.FindAll("img"));
        // The stripes of the mockups, painted by the theme (--cover-generic), nothing drawn in it.
        var generic = cover.Find("svg.cover.cover-generic");
        Assert.Equal("true", generic.GetAttribute("aria-hidden"));
        Assert.Empty(generic.Children);
    }

    // The generic visual of an edition à l'italienne has the shape of a horizontal cover
    // (fonctionnel/regles-metier/visuel-par-defaut.md); that of any other edition, of an upright one.
    [Theory]
    [InlineData(false, "cover cover-generic", "0 0 30 40")]
    [InlineData(true, "cover cover-generic cover-landscape", "0 0 40 30")]
    public void Cover_WithoutVisual_HasTheShapeOfTheEdition(bool landscape, string classes, string viewBox)
    {
        var generic = Render<Cover>(parameters => parameters.Add(p => p.Landscape, landscape)).Find("svg");

        Assert.Equal((classes, viewBox), (generic.GetAttribute("class"), generic.GetAttribute("viewBox")));
    }

    [Fact]
    public void CoverPile_PresentsAVolumeInLandscape()
    {
        var pile = Render<CoverPile>(parameters => parameters.Add(p => p.Covers, [TestCovers.LandscapeGeneric, TestCovers.Generic]));

        // The first volume in front, hence the last.
        Assert.Equal(
            ["cover cover-blank", "cover cover-generic", "cover cover-generic cover-landscape"],
            pile.FindAll(".cover").Select(cover => cover.GetAttribute("class")));
    }

    [Fact]
    public void Cover_OfAPlaceWithoutAlbum_IsABlankCard()
    {
        var cover = Render<Cover>(parameters => parameters.Add(p => p.Blank, true));

        var blank = cover.Find("svg.cover.cover-blank");
        Assert.Equal("true", blank.GetAttribute("aria-hidden"));
        Assert.Empty(cover.FindAll(".cover-generic"));
    }

    [Fact]
    public void Cover_ThatAPagePutsForward_IsAnAlbumInVolume_WhoseSpineIsTheDeepColorOfItsCover()
    {
        var cover = Render<Cover>(parameters => parameters
            .Add(p => p.VisualId, Guid.CreateVersion7())
            .Add(p => p.Palette, TestCovers.Palette)
            .Add(p => p.Volume, true));

        var slot = cover.Find(".cover-slot.cover-volume");
        Assert.Equal("--cover-spine: #14295A;", slot.GetAttribute("style"));
    }

    [Fact]
    public void Cover_InAList_IsNoAlbumInVolume()
    {
        var cover = Render<Cover>(parameters => parameters
            .Add(p => p.VisualId, Guid.CreateVersion7())
            .Add(p => p.Palette, TestCovers.Palette));

        Assert.Empty(cover.FindAll(".cover-volume"));
        Assert.Null(cover.Find(".cover-slot").GetAttribute("style"));
    }

    [Fact]
    public void CoverPile_TellsAVolumeWithoutCoverFromAPlaceBeyondTheVolumes()
    {
        var first = new AlbumCover(Guid.CreateVersion7(), TestCovers.Palette);

        // Two regular volumes, the second without cover: the third place has no album.
        var pile = Render<CoverPile>(parameters => parameters.Add(p => p.Covers, [first, TestCovers.Generic]));

        Assert.Equal(
            ["cover cover-blank", "cover cover-generic", "cover"],
            pile.FindAll(".cover").Select(cover => cover.GetAttribute("class")));
    }

    [Fact]
    public void Cover_WithAText_NamesTheGenericVisualAsSuch()
    {
        var withVisual = Render<Cover>(parameters => parameters
            .Add(p => p.VisualId, Guid.CreateVersion7())
            .Add(p => p.Alt, "Couverture du Lotus bleu"));
        var generic = Render<Cover>(parameters => parameters.Add(p => p.Alt, "Couverture du Lotus bleu"));

        Assert.Equal("Couverture du Lotus bleu", withVisual.Find("img").GetAttribute("alt"));
        var svg = generic.Find("svg");
        Assert.Equal("img", svg.GetAttribute("role"));
        Assert.Equal("Pas de couverture", svg.GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(GrammaticalGender.Masculine, "Non renseigné")]
    [InlineData(GrammaticalGender.Feminine, "Non renseignée")]
    public void NotSet_AgreesWithTheData_ItStandsFor(GrammaticalGender gender, string expected)
    {
        var mention = Render<NotSet>(parameters => parameters.Add(p => p.Gender, gender));

        Assert.Equal(expected, mention.Find(".not-set").TextContent);
    }

    // In a column of a list, which a mention would crowd: a dash, which a screen reader reads as the mention
    // (visuel/listes/principes-communs.md).
    [Fact]
    public void NotSet_Brief_IsADash_ReadAsTheMention()
    {
        var mention = Render<NotSet>(parameters => parameters.Add(p => p.Gender, GrammaticalGender.Feminine).Add(p => p.Brief, true));

        Assert.Equal("—", mention.Find(".not-set [aria-hidden=true]").TextContent);
        Assert.Equal("Non renseignée", mention.Find(".not-set .visually-hidden").TextContent);
    }

    [Theory]
    [InlineData("Gibelin", "Christophe", null, "CG")]
    [InlineData("Gibrat", "Jean-Pierre", null, "JG")]
    [InlineData("Van Hamme", "Jean", null, "JV")]
    [InlineData("Franquin", null, null, "F")]
    [InlineData("Gotlieb", "Marcel", "Gotlib", "G")]
    [InlineData(null, null, "bob de Moor", "BM")]
    [InlineData("Œuvre", "élise", null, "ÉŒ")]
    [InlineData(null, null, "...Et après", "EA")]
    [InlineData(null, null, "13", "1")]
    public void Monogram_TheInitialsOfTheMainIdentifier(string? lastName, string? firstName, string? pseudonym, string expected)
    {
        // A pseudonym stands for the name, as in the main identifier
        // (fonctionnel/presentation/tri-et-navigation-par-initiale.md#artistes): the initials of its first and last words;
        // otherwise the initials of the first name and of the last name.
        var monogram = Render<Monogram>(parameters => parameters
            .Add(p => p.LastName, lastName).Add(p => p.FirstName, firstName).Add(p => p.Pseudonym, pseudonym));

        var mark = monogram.Find(".monogram");
        Assert.Equal(expected, mark.TextContent);
        // Decorative: the name next to it names the author.
        Assert.Equal("true", mark.GetAttribute("aria-hidden"));
    }

    [Theory]
    [InlineData("Franquin", null, null, "monogram monogram-tone-1")]
    [InlineData(null, null, "Moebius", "monogram monogram-tone-2")]
    [InlineData("Remi", "Georges", "Hergé", "monogram monogram-tone-3")]
    [InlineData("Gibelin", "Christophe", null, "monogram monogram-tone-4")]
    [InlineData("Franquin", "André", null, "monogram monogram-tone-5")]
    [InlineData("Gibrat", "Jean-Pierre", null, "monogram monogram-tone-6")]
    public void Monogram_TakesTheToneOfTheNameOfItsAuthor(string? lastName, string? firstName, string? pseudonym, string expected)
    {
        // The tone follows the main identifier of the author, never its place in a list nor its identifier, drawn at random at
        // each creation: the same author keeps its color whatever the order, the search, the page or the run.
        var monogram = Render<Monogram>(parameters => parameters
            .Add(p => p.LastName, lastName).Add(p => p.FirstName, firstName).Add(p => p.Pseudonym, pseudonym));

        Assert.Equal(expected, monogram.Find(".monogram").GetAttribute("class"));
    }

    [Fact]
    public void Icon_IsDecorative()
    {
        var icon = Render<Icon>(parameters => parameters.Add(p => p.Name, IconName.Add));

        var svg = icon.Find("svg");
        Assert.Equal("true", svg.GetAttribute("aria-hidden"));
        Assert.Equal("false", svg.GetAttribute("focusable"));
        Assert.NotEmpty(svg.QuerySelectorAll("path"));
    }

    [Fact]
    public void EveryIcon_IsDrawn()
    {
        foreach (var name in Enum.GetValues<IconName>())
            Assert.NotEmpty(Render<Icon>(parameters => parameters.Add(p => p.Name, name)).FindAll("path"));
    }

    [Fact]
    public void LabelText_KeepsTheIsbnOfALabelInABlockOfItsOwn_TheTextUnchanged()
    {
        Services.AddLogging().AddSingleton<Bdtheque.Frontend.Formatting.IsbnFormatter>().AddSingleton<Bdtheque.Frontend.Formatting.RecordLabels>();

        var text = Render<LabelText>(parameters => parameters.Add(p => p.Text, "Dargaud [1978] - ISBN\u00A0978-2-205-01234-5"));

        // A single block that a line never breaks (fonctionnel/presentation/libelle-d-une-edition.md), copied as it reads.
        Assert.Equal("ISBN\u00A0978-2-205-01234-5", text.Find(".label-isbn").TextContent);
        Assert.Equal("Dargaud [1978] - ISBN\u00A0978-2-205-01234-5", text.TextContent());
    }

    // Every ISBN of a text, wherever it is and however many labels the text cites (the two editions of a merge), the text
    // unchanged (#710).
    [Fact]
    public void LabelText_KeepsEachIsbnOfAText_InABlockOfItsOwn()
    {
        const string text = "«\u00A0Dupuis - ISBN\u00A02-8001-1234-5\u00A0» et «\u00A0Dupuis - ISBN\u00A0978-2-8001-1234-5\u00A0»";

        var label = Render<LabelText>(parameters => parameters.Add(p => p.Text, text));

        Assert.Equal(["ISBN\u00A02-8001-1234-5", "ISBN\u00A0978-2-8001-1234-5"], label.FindAll(".label-isbn").Select(isbn => isbn.TextContent));
        Assert.Equal(text, label.TextContent());
    }

    // Beside an ISBN or not, « T. » and its number are a block too (#822).
    [Fact]
    public void LabelText_KeepsTheVolumeOfALabel_InABlockOfItsOwn_TheTextUnchanged()
    {
        const string text = "Buddy Longway - T. 2 · Dupuis - ISBN\u00A02-8001-1234-5";

        var label = Render<LabelText>(parameters => parameters.Add(p => p.Text, text));

        Assert.Equal("T. 2", label.Find(".label-volume").TextContent);
        Assert.Equal("ISBN\u00A02-8001-1234-5", label.Find(".label-isbn").TextContent);
        Assert.Equal(text, label.TextContent());
    }

    // The greeting of the home page is a title of level 2 that looks like that of a page (visuel/dashboard/contenu-commun.md, #822).
    [Fact]
    public void Block_Leading_KeepsItsLevel_AndIsMarkedForTheTheme()
    {
        var block = Render<Block>(parameters => parameters.Add(p => p.Title, "Entrez donc").Add(p => p.Leading, true));

        Assert.Equal("Entrez donc", block.Find("h2.block-title.block-title-leading").TextContent);
        Assert.Empty(Render<Block>(parameters => parameters.Add(p => p.Title, "Les fiches")).FindAll(".block-title-leading"));
    }

    // A tag may present the label of an edition (the record a filter of the change log is set on): its ISBN stays in a block.
    [Fact]
    public void Tag_KeepsTheIsbnOfItsText_InABlock()
    {
        var tag = Render<Tag>(parameters => parameters.Add(p => p.Text, "Fiche : Édition Dupuis - ISBN\u00A0978-2-8001-1234-5").Add(p => p.RemoveHref, "/admin/change-log"));

        Assert.Equal("ISBN\u00A0978-2-8001-1234-5", tag.Find(".tag-text .label-isbn").TextContent);
        Assert.Equal("Fiche : Édition Dupuis - ISBN\u00A0978-2-8001-1234-5", tag.Find(".tag-text").TextContent);
    }

    [Fact]
    public void LabelText_WithoutIsbn_IsTheTextAlone()
    {
        Services.AddLogging().AddSingleton<Bdtheque.Frontend.Formatting.IsbnFormatter>().AddSingleton<Bdtheque.Frontend.Formatting.RecordLabels>();

        var text = Render<LabelText>(parameters => parameters.Add(p => p.Text, "Dargaud [1978]"));

        Assert.Empty(text.FindAll(".label-isbn"));
        Assert.Equal("Dargaud [1978]", text.Markup);
    }

    [Fact]
    public void EditionLabelText_ThePublisherLeadsToItsWebsite_TheRestOfTheLabelInText_ItsIsbnInABlock()
    {
        Services.AddLogging().AddSingleton<Bdtheque.Frontend.Formatting.IsbnFormatter>().AddSingleton<Bdtheque.Frontend.Formatting.RecordLabels>();

        var label = Render<EditionLabelText>(parameters => parameters
            .Add(p => p.Edition, new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "Casterman", Guid.NewGuid(), "Ligne rouge", 1990, "9782203337039"))
            .Add(p => p.PublisherWebsite, "https://www.casterman.com"));

        // The label not being a link itself, the name of its publisher leads to its site, as any publisher
        // (fonctionnel/presentation/libelle-d-une-edition.md): by the one presentation of a publisher, the rest in text.
        var publisher = label.Find("a.publisher");
        Assert.Equal(("Casterman, site externe", "https://www.casterman.com"), (publisher.TextContent, publisher.GetAttribute("href")));
        Assert.Single(label.FindAll("a"));
        Assert.Equal("Casterman, site externe (Ligne rouge) [1990] - ISBN 9782203337039", label.TextContent());
        Assert.Equal("ISBN 9782203337039", label.Find(".label-isbn").TextContent);
    }

    [Fact]
    public void EditionLabelText_WithoutWebsite_IsTheLabelInText()
    {
        Services.AddLogging().AddSingleton<Bdtheque.Frontend.Formatting.IsbnFormatter>().AddSingleton<Bdtheque.Frontend.Formatting.RecordLabels>();

        var label = Render<EditionLabelText>(parameters => parameters
            .Add(p => p.Edition, new EditionSummary(Guid.NewGuid(), Guid.NewGuid(), "Bulles & Cie", null, null, null, null))
            .Add(p => p.PublisherWebsite, null));

        Assert.Empty(label.FindAll("a"));
        Assert.Equal("Bulles & Cie", label.TextContent());
    }

    [Fact]
    public void PublisherName_WithAWebsite_LeadsToIt_InANewTab_AnnouncedAsLeavingTheApplication()
    {
        var publisher = Render<PublisherName>(parameters => parameters
            .Add(p => p.Name, "Casterman")
            .Add(p => p.Website, "https://www.casterman.com"));

        // A site out of the application opens beside it, without access to the page that opened it
        // (choix-implementation/socle/frontend/listes-de-l-administration.md, site extérieur), and screen readers are told it leaves the application.
        var link = publisher.Find("a.publisher");
        Assert.Equal(("https://www.casterman.com", "_blank", "noopener noreferrer"),
            (link.GetAttribute("href"), link.GetAttribute("target"), link.GetAttribute("rel")));
        Assert.Equal("Casterman, site externe", link.TextContent);
        // Its name followed by the mark of a link leading out of the application.
        Assert.Equal("external-mark", link.LastElementChild?.ClassName);
    }

    [Fact]
    public void ExternalMark_IsAGlobe_NeitherTheIconOfTheUniversesNorTheArrow_AnnouncedAsLeavingTheApplication()
    {
        // visuel/charte-graphique/liens-qui-font-sortir-de-l-application.md: a small globe, the only globe of the application
        // (the universes have a thought bubble), told apart from the arrow of a link that stays in the application, and
        // « site externe » for screen readers.
        var mark = Render<ExternalMark>().Find(".external-mark");

        Assert.Equal(", site externe", mark.QuerySelector(".visually-hidden")?.TextContent);
        var globe = mark.QuerySelector("svg.icon path")?.GetAttribute("d");
        Assert.Equal(IconPath(IconName.Website), globe);
        Assert.NotEqual(IconPath(IconName.Universe), globe);
        Assert.NotEqual(IconPath(IconName.Exit), globe);
    }

    private string? IconPath(IconName name) =>
        Render<Icon>(parameters => parameters.Add(p => p.Name, name)).Find("path").GetAttribute("d");

    [Fact]
    public void PublisherName_WithoutWebsite_IsItsNameAlone_NoLink()
    {
        var publisher = Render<PublisherName>(parameters => parameters
            .Add(p => p.Name, "Bulles & Cie")
            .Add(p => p.Website, null));

        Assert.Empty(publisher.FindAll("a"));
        Assert.Equal("Bulles & Cie", publisher.Find("span.publisher").TextContent);
    }
}
