using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// Every text of the application follows the rules of its language (fonctionnel/presentation/langue-et-culture-d-affichage.md,
/// choix-implementation/socle/transverse/internationalisation.md): the resources without culture, in French, carry themselves
/// the no-break spaces of French punctuation, so that a sign never goes alone to the next line.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class ResourceTypographyTests
{
    private const char NoBreakSpace = '\u00A0';
    private const char NarrowNoBreakSpace = '\u202F';

    [Fact]
    public void FrenchResources_SeparateTheirPunctuationByTheNoBreakSpacesOfFrench()
    {
        var faults = FrenchTexts().SelectMany(text => FaultsOf(text.Value).Select(fault => $"{text.Source}: {fault} in « {text.Value} »")).ToList();

        Assert.True(faults.Count == 0, $"{faults.Count} text(s) break the spacing of French punctuation:{Environment.NewLine}{string.Join(Environment.NewLine, faults)}");
    }

    [Theory]
    [InlineData("Entrez donc, il y a de quoi lire !", "a space other than U+202F before « ! »")]
    [InlineData("Supprimer ce visuel?", "a space other than U+202F before « ? »")]
    [InlineData("Glissez un visuel ; les types se suivent", "a space other than U+202F before « ; »")]
    [InlineData("{0} %", "a space other than U+202F before « % »")]
    [InlineData("Par la série :", "a space other than U+00A0 before « : »")]
    [InlineData("{0}\u202F:\u00A0{1}", "a space other than U+00A0 before « : »")]
    [InlineData("Revenir à « {0}\u00A0»", "a space other than U+00A0 after « « »")]
    [InlineData("Revenir à «\u00A0{0} »", "a space other than U+00A0 before « » »")]
    public void Faults_NameTheSignAndTheSpaceItLacks(string text, string fault) =>
        Assert.Equal([fault], FaultsOf(text));

    [Theory]
    [InlineData("Entrez donc, il y a de quoi lire\u202F!")]
    [InlineData("Vraiment\u202F?!")]
    [InlineData("Par la série\u00A0:")]
    [InlineData("{0:N0} éditions")]
    [InlineData("Une adresse web complète, commençant par https:// ou http://.")]
    [InlineData("{0}\u202F%")]
    [InlineData("«\u00A0{0}\u00A0»")]
    public void Faults_NoneForATextThatFollowsTheRules(string text) =>
        Assert.Empty(FaultsOf(text));

    private static IEnumerable<(string Source, string Value)> FrenchTexts()
    {
        var sources = Path.Combine(RepositoryFiles.Root, "src");
        // A resource file without culture in its name (« Citation.resx », not « Citation.en.resx ») holds the French texts.
        foreach (var file in Directory.EnumerateFiles(sources, "*.resx", SearchOption.AllDirectories)
                     .Where(file => !BuildOutput().IsMatch(file) && Path.GetFileNameWithoutExtension(file).IndexOf('.') < 0))
        {
            foreach (var data in XDocument.Load(file).Root!.Elements("data"))
                yield return ($"{Path.GetRelativePath(RepositoryFiles.Root, file)} {data.Attribute("name")!.Value}", data.Element("value")?.Value ?? "");
        }
    }

    private static List<string> FaultsOf(string text)
    {
        // A format item (« {0:N0} ») is no punctuation: it stands as one character before the sign it may precede.
        var plain = FormatItem().Replace(text, "0");
        var faults = new List<string>();
        for (var i = 0; i < plain.Length; i++)
        {
            var before = i > 0 ? plain[i - 1] : (char?)null;
            switch (plain[i])
            {
                case ';' or '!' or '?' or '%' when before is not null and not NarrowNoBreakSpace and not '!' and not '?':
                    faults.Add($"a space other than U+202F before « {plain[i]} »");
                    break;
                case ':' when before is not null and not NoBreakSpace && !plain.AsSpan(i).StartsWith("://"):
                    faults.Add("a space other than U+00A0 before « : »");
                    break;
                case '«' when i + 1 < plain.Length && plain[i + 1] != NoBreakSpace:
                    faults.Add("a space other than U+00A0 after « « »");
                    break;
                case '»' when before is not null and not NoBreakSpace:
                    faults.Add("a space other than U+00A0 before « » »");
                    break;
            }
        }

        return faults;
    }

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex FormatItem();

    [GeneratedRegex(@"[\\/](bin|obj)[\\/]")]
    private static partial Regex BuildOutput();
}
