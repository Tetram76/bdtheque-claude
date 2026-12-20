using System.Text.RegularExpressions;
using Bdtheque.Frontend.Components.Pages.Admin;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Bdtheque.Frontend.Tests.Lists;

/// <summary>
/// A line break never separates a number from what it counts: the column of the numbers only wraps between two of
/// them (visuel/listes/principes-communs.md, Nombres). The page tests read their texts with plain spaces, so only these
/// tests pin the non-breaking space of the texts themselves.
/// </summary>
public sealed partial class ListCountTextsTests
{
    private static readonly IServiceProvider Services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();

    public static TheoryData<Type> Lists() =>
        [typeof(AdminAlbums), typeof(AdminSeries), typeof(AdminAuthors), typeof(AdminPublishers), typeof(AdminGenres), typeof(AdminUniverses)];

    [Theory]
    [MemberData(nameof(Lists))]
    public void EveryNumber_IsGluedToWhatItCounts(Type list)
    {
        var localizer = (IStringLocalizer)Services.GetRequiredService(typeof(IStringLocalizer<>).MakeGenericType(list));
        var texts = localizer.GetAllStrings(includeParentCultures: true).ToList();

        // The texts of the list are read, whether or not one of them counts (a list of the administration has no count, #824).
        Assert.NotEmpty(texts);
        Assert.Empty(texts.Where(text => BreakableNumber().IsMatch(text.Value)).Select(text => $"{text.Name}: {text.Value}"));
    }

    [Fact]
    // The pattern takes a number followed by a plain space, never one glued to its word, so the theory above checks something.
    public void BreakableNumber_TakesThePlainSpaceOnly()
    {
        Assert.Equal(
            (true, false, true, false),
            (BreakableNumber().IsMatch("{0} albums"), BreakableNumber().IsMatch("{0}\u00A0albums"),
                BreakableNumber().IsMatch("3 tomes"), BreakableNumber().IsMatch("3\u00A0tomes")));
    }

    // A number, written or to come, followed by a word.
    [GeneratedRegex(@"(\{\d+\}|\b\d+) (?=\p{L})")]
    private static partial Regex BreakableNumber();
}
