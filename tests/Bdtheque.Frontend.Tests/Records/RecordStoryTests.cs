using Bdtheque.Frontend.Components.Records;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Records;

/// <summary>
/// The block of the story of a record of the consultation, its summary then its personal notes (visuel/fiche-album/contenu.md,
/// visuel/fiche-serie/contenu.md): written once for the records of an album and a series, so that its title, its mention and its
/// rule of absence are the same on both (#719); each record's own tests fix its use of the block.
/// </summary>
public sealed class RecordStoryTests : BunitContext
{
    public RecordStoryTests() => Services.AddLocalization();

    [Fact]
    public void Block_IsTitledTheSameForEveryRecord_UnderTheMentionOfTheStory()
    {
        var story = Render<RecordStory>(parameters => parameters.Add(p => p.Summary, "Un résumé.").Add(p => p.Notes, "Des notes."));

        Assert.Equal("De quoi ça parle\u202F?", story.Find("section.block .block-title").TextContent.Trim());
        Assert.Equal("Le récit", story.Find("section.block .block-kicker").TextContent.Trim());
    }

    [Fact]
    public void SummaryThenNotes_AreShown_UnderTheHeadingOfTheNotes()
    {
        var story = Render<RecordStory>(parameters => parameters.Add(p => p.Summary, "Un résumé.").Add(p => p.Notes, "Des notes."));

        var section = story.Find("section.block");
        Assert.Equal(
            ["record-summary", "record-notes-title", "record-notes"],
            section.Children.Skip(1).Select(child => child.ClassName));
        Assert.Equal("Un résumé.", section.QuerySelector(".record-summary")!.TextContent);
        Assert.Equal("Notes personnelles", section.QuerySelector(".record-notes-title")!.TextContent);
        Assert.Equal("Des notes.", section.QuerySelector(".record-notes")!.TextContent);
    }

    [Fact]
    public void SummaryOrNotes_AreEachShown_OnlyWhenSet()
    {
        var summaryOnly = Render<RecordStory>(parameters => parameters.Add(p => p.Summary, "Un résumé."));
        Assert.NotNull(summaryOnly.Find(".record-summary"));
        Assert.Empty(summaryOnly.FindAll(".record-notes-title"));
        Assert.Empty(summaryOnly.FindAll(".record-notes"));

        var notesOnly = Render<RecordStory>(parameters => parameters.Add(p => p.Notes, "Des notes."));
        Assert.Empty(notesOnly.FindAll(".record-summary"));
        Assert.NotNull(notesOnly.Find(".record-notes-title"));
        Assert.NotNull(notesOnly.Find(".record-notes"));
    }

    [Fact]
    public void Block_WithNeitherSummaryNorNotes_IsNotShown()
    {
        var story = Render<RecordStory>();

        Assert.Empty(story.Markup.Trim());
    }
}
