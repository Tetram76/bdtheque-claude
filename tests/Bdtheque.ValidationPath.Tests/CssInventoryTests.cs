using System.Reflection;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>The rules of a stylesheet are named alike in their source and in the text the browser receives.</summary>
public sealed class CssInventoryTests
{
    private const string Source = """
        /* The list. */
        .list { color: red; }

        .list ::deep .entry:hover,
        .list > .other {
            content: "{ not a block }";
        }

        @container list (min-width: 40rem) {
            .list { display: grid; }
        }

        @media (prefers-reduced-motion: reduce) {
            .list { animation: none; }
        }

        @keyframes slide {
            from { opacity: 0; }
            to { opacity: 1; }
        }

        .list { margin: 0; }
        """;

    // As the compilation of the scoped styles writes it into the bundle: a scope attribute on each selector, after its pseudo-
    // classes, ::deep resolved.
    private const string Bundle = """
        /* /Components/List.razor.rz.scp.css */
        /* The list. */
        .list[b-abcde12345] { color: red; }

        .list[b-abcde12345] .entry:hover,
        .list > .other[b-abcde12345] {
            content: "{ not a block }";
        }

        @container list (min-width: 40rem) {
            .list[b-abcde12345] { display: grid; }
        }

        @media (prefers-reduced-motion: reduce) {
            .list[b-abcde12345] { animation: none; }
        }

        @keyframes slide {
            from { opacity: 0; }
            to { opacity: 1; }
        }

        .list[b-abcde12345] { margin: 0; }
        /* /Components/Other.razor.rz.scp.css */
        .other[b-0123456789] { color: blue; }
        """;

    [Fact]
    public void Read_NamesEachStyleRule_ByItsFile_ItsAtRules_AndItsSelector()
    {
        var keys = CssInventory.Read("src/Bdtheque.Frontend/Components/List.razor.css", Source).Select(rule => rule.Key).ToList();

        Assert.Equal(
        [
            "src/Bdtheque.Frontend/Components/List.razor.css ::  :: .list",
            "src/Bdtheque.Frontend/Components/List.razor.css ::  :: .list .entry:hover,.list>.other",
            "src/Bdtheque.Frontend/Components/List.razor.css :: @container list (min-width: 40rem) :: .list",
            "src/Bdtheque.Frontend/Components/List.razor.css :: @media (prefers-reduced-motion: reduce) :: .list",
            "src/Bdtheque.Frontend/Components/List.razor.css ::  :: .list #2",
        ], keys);
    }

    [Fact]
    public void Received_NamesTheRulesOfTheBundle_AsTheirSources()
    {
        var received = CssInventory.Received("http://localhost:8180/Bdtheque.Frontend.abcdef1234.styles.css", Bundle);
        var source = CssInventory.Read("src/Bdtheque.Frontend/Components/List.razor.css", Source);

        Assert.Equal(source.Select(rule => rule.Key), received.Where(rule => rule.File.EndsWith("List.razor.css", StringComparison.Ordinal)).Select(rule => rule.Key));
        Assert.Equal("src/Bdtheque.Frontend/Components/Other.razor.css ::  :: .other", Assert.Single(received, rule => rule.File.EndsWith("Other.razor.css", StringComparison.Ordinal)).Key);
    }

    [Fact]
    public void Received_GivesEachRule_TheOffsetsOfItsTextInTheSheet()
    {
        var rule = CssInventory.Received("http://localhost:8180/Bdtheque.Frontend.styles.css", Bundle)[0];

        Assert.Equal(".list[b-abcde12345] { color: red; }", Bundle[rule.Start..rule.End]);
    }

    [Fact]
    public void Received_NamesAThemeSheet_AsItsSource_WithoutTheFingerprintOfTheAsset()
    {
        var rule = Assert.Single(CssInventory.Received("http://localhost:8180/themes/magazine.k3j5h7g9f1.css", ".a:hover { color: red; }"));

        Assert.Equal("src/Bdtheque.Frontend/wwwroot/themes/magazine.css ::  :: .a:hover", rule.Key);
        Assert.Equal([Interactions.Hover], rule.States);
    }

    [Fact]
    public void SharedRules_ReadEverySheetOfTheComponents_AndTheSharedSheets()
    {
        var files = CssInventory.SharedRules(Repository.Root).Select(rule => rule.File).ToHashSet(StringComparer.Ordinal);

        Assert.Contains("src/Bdtheque.Frontend/wwwroot/themes/base.css", files);
        Assert.Contains("src/Bdtheque.Frontend/wwwroot/app.css", files);
        Assert.Contains(files, file => file.EndsWith(".razor.css", StringComparison.Ordinal));
        Assert.DoesNotContain(files, file => file.Contains("/themes/", StringComparison.Ordinal) && !file.EndsWith("base.css", StringComparison.Ordinal));
    }

    [Fact]
    public void Received_NamesEveryRuleOfTheBundleTheFrontendCompiles_AsInItsSource()
    {
        // The bundle of the scoped styles of the build of the tests, as the compilation of Razor writes it.
        var configuration = typeof(CssInventoryTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var bundle = Path.Combine(Repository.Root, CssInventory.FrontendFolder, "obj", configuration, "net10.0", "scopedcss", "bundle", CssInventory.ScopedBundle);
        var sources = CssInventory.SharedRules(Repository.Root).Select(rule => rule.Key).ToHashSet(StringComparer.Ordinal);

        var received = CssInventory.Received("http://localhost:8180/Bdtheque.Frontend.lcki5ach3u.styles.css", File.ReadAllText(bundle));

        Assert.NotEmpty(received);
        Assert.All(received, rule => Assert.Contains(rule.Key, sources));
    }

    [Theory]
    [InlineData(".a:hover", ".a:where(*)")]
    [InlineData(".a:is(:hover, [aria-selected=\"true\"]) .b", ".a:is(:where(*), [aria-selected=\"true\"]) .b")]
    [InlineData(".a:hover::before", ".a:where(*)")]
    [InlineData(".a:focus-visible", ".a:where(*)")]
    public void ElementsOf_IsTheSelectorOfTheElements_ThatTheInteractionStyles(string selector, string elements) =>
        Assert.Equal(elements, Interactions.ElementsOf(selector));
}
