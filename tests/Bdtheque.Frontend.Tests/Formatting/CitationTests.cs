using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Formatting;

/// <summary>
/// A title or a name cited in a message, between quotation marks separated from it by no-break spaces, so that a line never
/// breaks between them (fonctionnel/presentation/noms-cites-dans-un-message.md).
/// </summary>
public sealed class CitationTests
{
    private readonly Citation _citation =
        new ServiceCollection().AddLogging().AddLocalization().AddSingleton<Citation>().BuildServiceProvider().GetRequiredService<Citation>();

    [Theory]
    [InlineData("Gotlib", "« Gotlib »")]
    [InlineData("L'Iris blanc (Astérix - T. 40)", "« L'Iris blanc (Astérix - T. 40) »")]
    public void ANameCited_IsBetweenQuotationMarksAndNoBreakSpaces(string name, string cited) =>
        Assert.Equal(cited, _citation.Of(name));
}
