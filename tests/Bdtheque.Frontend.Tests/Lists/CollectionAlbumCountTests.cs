using System.Globalization;
using Bdtheque.Frontend.Components.Lists;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// The albums and those of them in the collection, in the phrase of every list (visuel/listes/liste-par-liste.md, séries and
/// auteurs), whose part « dont… » is a box of its own, which a column puts on its own line where its row is already high enough
/// (visuel/listes/principes-communs.md, partie « dont… » à la ligne).
/// </summary>
public sealed class CollectionAlbumCountTests : BunitContext, IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public CollectionAlbumCountTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        Services.AddLocalization().AddScoped<BrowserTimeZone>().AddScoped<DisplayFormatter>();
    }

    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = _previous;
        Dispose();
    }

    [Theory]
    [InlineData(9, 4, "9 albums dont 4 dans la collection", "dont 4 dans la collection")]
    [InlineData(1234, 1000,"1 234 albums dont 1 000 dans la collection", "dont 1 000 dans la collection")]
    [InlineData(7, 7, "7 albums dans la collection", null)]
    [InlineData(1, 1, "1 album dans la collection", null)]
    [InlineData(9, 0, "9 albums", null)]
    public void Phrase_ItsPartDontAloneInABoxOfItsOwn(int albums, int inCollection, string phrase, string? share)
    {
        var count = Render<CollectionAlbumCount>(parameters => parameters
            .Add(p => p.AlbumCount, albums)
            .Add(p => p.InCollectionCount, inCollection));

        Assert.Equal(phrase, Normalized(string.Concat(count.Nodes.Select(node => node.TextContent))));
        Assert.Equal(share, count.FindAll(".collection-share").SingleOrDefault() is { } box ? Normalized(box.TextContent) : null);
    }

    [Fact]
    public void Phrase_WithoutAlbum_TheDashOfAZero()
    {
        var count = Render<CollectionAlbumCount>(parameters => parameters.Add(p => p.AlbumCount, 0).Add(p => p.InCollectionCount, 0));

        Assert.Equal("Aucun album", count.Find(".not-set .visually-hidden").TextContent);
        Assert.Empty(count.FindAll(".collection-share"));
    }

    [Theory]
    [InlineData(9, 4, "9 albums dont 4 dans la collection")]
    [InlineData(7, 7, "7 albums dans la collection")]
    [InlineData(9, 0, "9 albums")]
    [InlineData(0, 0, "Aucun album")]
    public void Text_ThePhraseOnOneLine_ForWhatPresentsItOutsideAColumn(int albums, int inCollection, string expected)
    {
        var texts = Services.GetRequiredService<IStringLocalizer<CollectionAlbumCount>>();

        Assert.Equal(expected, Normalized(CollectionAlbumCount.Text(texts, Services.GetRequiredService<DisplayFormatter>(), albums, inCollection)));
    }

    // The group separator of the French culture is a narrow no-break space, compared as a plain space.
    private static string Normalized(string text) => text.Replace(' ', ' ').Replace(' ', ' ');
}
