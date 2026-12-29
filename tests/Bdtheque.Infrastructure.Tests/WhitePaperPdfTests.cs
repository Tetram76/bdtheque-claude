using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// A change of a white paper reaches main with its PDF (gestion-projet/depot/livres-blancs.md). Two builds of the same
/// text give different bytes: scripts/Build-WhitePapers.ps1 records what each PDF was built from, compared here.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class WhitePaperPdfTests
{
    private const string Remedy = "run scripts/Build-WhitePapers.ps1 and commit what it writes";

    private static readonly string Folder = Path.Combine(RepositoryFiles.Root, "docs", "livre-blanc");

    [Fact]
    public void Pdfs_AreBuiltFromTheCurrentText()
    {
        var recorded = JsonSerializer.Deserialize<Dictionary<string, Fingerprint>>(
            File.ReadAllText(Path.Combine(Folder, "pdf-fingerprints.json")), JsonSerializerOptions.Web)!;
        List<string> papers = [.. Directory.GetFiles(Folder, "*.md").Select(file => Path.GetFileNameWithoutExtension(file))];
        Assert.NotEmpty(papers);

        var violations = new List<string>();
        foreach (var paper in papers)
        {
            var pdf = Path.Combine(Folder, $"{paper}.pdf");
            if (!File.Exists(pdf) || !recorded.TryGetValue(paper, out var fingerprint))
                violations.Add($"{paper}.md has no PDF: {Remedy}");
            else if (fingerprint.Sources != Hash(Encoding.UTF8.GetBytes(Sources(paper))))
                violations.Add($"{paper}.md or one of its figures changed since its PDF was built: {Remedy}");
            else if (fingerprint.Pdf != Hash(File.ReadAllBytes(pdf)))
                violations.Add($"{paper}.pdf is not the one that was built: {Remedy}");
        }

        Assert.Empty(violations);
    }

    // The text, then each of its figures in the order of the text. A checkout may change the line endings.
    private static string Sources(string paper)
    {
        var text = Read($"{paper}.md");
        return string.Concat(FigurePattern().Matches(text).Select(figure => Read(figure.Groups["path"].Value)).Prepend(text));
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Folder, path)).Replace("\r\n", "\n");

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    [GeneratedRegex(@"!\[[^\]]*\]\((?<path>[^)\s]+)\)")]
    private static partial Regex FigurePattern();

    private sealed record Fingerprint(string Sources, string Pdf);
}
