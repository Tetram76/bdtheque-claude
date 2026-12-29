using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Bdtheque.ValidationPath;

/// <summary>A style rule of a stylesheet, under the key that names it the same in its source and in the browser.</summary>
/// <param name="Key">Its file, the at-rules it is under, and its selector, made unique by its rank among its homonyms.</param>
/// <param name="File">Its source file, from the root of the repository.</param>
/// <param name="Selector">Its selector, as the browser reads it (scope attributes included), to find its elements in a page.</param>
/// <param name="Start">The offset of its selector in the text of its sheet.</param>
/// <param name="End">The offset of the end of its block.</param>
/// <param name="Contracts">The custom properties its declarations read (<c>var(--…)</c>): the contracts of the themes among them.</param>
public sealed record CssRule(string Key, string File, string Selector, int Start, int End, IReadOnlyList<string> Contracts)
{
    /// <summary>The interactions its selector waits for, which the measurement brings about (<see cref="Interactions"/>).</summary>
    public IReadOnlyList<string> States => Interactions.Of(Selector);
}

/// <summary>
/// The style rules of the stylesheets of the frontend, read from their sources or from the text the browser received, and
/// named alike in both: the key of a rule is its source file, the at-rules it is under and its selector, without what the
/// compilation of the scoped styles adds (the scope attributes, <c>::deep</c>).
/// </summary>
public static partial class CssInventory
{
    /// <summary>The folder of the stylesheets of the frontend, from the root of the repository.</summary>
    public const string FrontendFolder = "src/Bdtheque.Frontend";

    /// <summary>The sheets every theme loads (Components/App.razor), besides its own and the scoped styles of the components.</summary>
    public static readonly IReadOnlyList<string> SharedSheets = ["wwwroot/app.css", "wwwroot/themes/base.css"];

    // The separators of the paths of the machine, to split one into its folders.
    private static readonly char[] PathSeparators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    /// <summary>The bundle of the scoped styles, as the browser loads it.</summary>
    public const string ScopedBundle = "Bdtheque.Frontend.styles.css";

    /// <summary>
    /// The rules of the sheets every theme shares, read from their sources: the rules the path covers, the sheet of each theme
    /// being left to its guide (choix-implementation/deploiement/guide-de-validation-d-un-theme.md).
    /// </summary>
    public static IReadOnlyList<CssRule> SharedRules(string repository)
    {
        var frontend = Path.Combine(repository, FrontendFolder);
        var rules = new List<CssRule>();
        foreach (var sheet in SharedSheets)
            rules.AddRange(Read(SourceFile(sheet), File.ReadAllText(Path.Combine(frontend, sheet))));
        var components = Directory.EnumerateFiles(frontend, "*.razor.css", SearchOption.AllDirectories)
            .Where(file => !file.Split(PathSeparators).Any(part => part is "bin" or "obj"))
            .Select(file => Path.GetRelativePath(frontend, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);
        foreach (var component in components)
            rules.AddRange(Read(SourceFile(component), File.ReadAllText(Path.Combine(frontend, component))));
        return rules;
    }

    /// <summary>The rules of the sheet of a theme, read from its source.</summary>
    public static IReadOnlyList<CssRule> ThemeRules(string repository, string stylesheet) =>
        Read(SourceFile("wwwroot/" + stylesheet), File.ReadAllText(Path.Combine(repository, FrontendFolder, "wwwroot", stylesheet)));

    /// <summary>The file of the repository a stylesheet of the frontend comes from.</summary>
    public static string SourceFile(string frontendPath) => $"{FrontendFolder}/{frontendPath}";

    /// <summary>
    /// The rules of a sheet the browser received, named after their sources: the bundle of the scoped styles marks the
    /// start of the rules of each component by a comment that names it; another sheet is its source file.
    /// </summary>
    /// <param name="url">Its address, without the fingerprint the assets of the frontend carry.</param>
    /// <param name="text">Its text.</param>
    /// <returns>Its rules, none for a sheet that is not the frontend's.</returns>
    public static IReadOnlyList<CssRule> Received(string url, string text)
    {
        var path = new Uri(url).AbsolutePath.TrimStart('/');
        path = FingerprintPattern().Replace(path, "$1");
        if (path == ScopedBundle)
        {
            var rules = new List<CssRule>();
            var marks = ComponentMarkPattern().Matches(text).ToList();
            for (var index = 0; index < marks.Count; index++)
            {
                var start = marks[index].Index + marks[index].Length;
                var end = index + 1 < marks.Count ? marks[index + 1].Index : text.Length;
                var file = SourceFile(marks[index].Groups["file"].Value + ".css");
                rules.AddRange(Read(file, text, start, end));
            }
            return rules;
        }

        return path.EndsWith(".css", StringComparison.Ordinal) ? Read(SourceFile("wwwroot/" + path), text) : [];
    }

    /// <summary>The fingerprint of a set of rules and of the states measured on them: what a path is computed from.</summary>
    public static string Fingerprint(IEnumerable<string> keys, IEnumerable<string> states)
    {
        var text = string.Join('\n', keys.Order(StringComparer.Ordinal)) + "\n--\n" + string.Join('\n', states);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>The style rules of a text of CSS, between two offsets.</summary>
    public static IReadOnlyList<CssRule> Read(string file, string text, int from = 0, int to = -1) =>
        new SheetReader(file, text, from, to < 0 ? text.Length : to).Rules();

    /// <summary>
    /// A reading of a text of CSS, character by character: comments and strings skipped, at-rules stacked as the context of the
    /// rules they hold, and each style rule named by its key.
    /// </summary>
    private sealed class SheetReader(string file, string text, int from, int to)
    {
        private static readonly HashSet<string> OpaqueAtRules =
            new(["@keyframes", "@font-face", "@page", "@property", "@counter-style"], StringComparer.Ordinal);

        private readonly List<CssRule> _rules = [];
        private readonly Dictionary<string, int> _occurrences = new(StringComparer.Ordinal);
        private readonly Stack<(string Prelude, bool Opaque)> _context = new();
        private int _position = from;
        private int _preludeStart = from;

        public List<CssRule> Rules()
        {
            while (_position < to)
            {
                var character = text[_position];
                if (CommentEnd(text, _position, to) is var close and >= 0)
                    SkipComment(close);
                else if (character is '"' or '\'')
                    _position = SkipString(text, _position, to);
                else if (character == '{')
                    Open();
                else
                {
                    if (character == ';')
                        // A statement at-rule (@import, @charset): no block.
                        _preludeStart = _position + 1;
                    else if (character == '}')
                        Close();
                    _position++;
                }
            }
            return _rules;
        }

        // A comment before a prelude is no part of it.
        private void SkipComment(int close)
        {
            _position = close;
            if (text.AsSpan(_preludeStart, Math.Max(0, _position - _preludeStart)).Trim().StartsWith("/*"))
                _preludeStart = _position;
        }

        private void Open()
        {
            var prelude = Normalize(StripComments(text[_preludeStart.._position]));
            var opaque = _context.Count > 0 && _context.Peek().Opaque;
            if (prelude.StartsWith('@'))
            {
                // The blocks whose content is no style rule: the steps of a keyframe, the descriptors of a font.
                _context.Push((prelude, opaque || OpaqueAtRules.Contains(prelude.Split(' ', 2)[0])));
                _position++;
                _preludeStart = _position;
                return;
            }

            var end = BlockEnd(text, _position, to);
            if (!opaque)
                _rules.Add(RuleOf(end));
            _position = end;
            _preludeStart = end;
        }

        private void Close()
        {
            if (_context.Count > 0)
                _context.Pop();
            _preludeStart = _position + 1;
        }

        private CssRule RuleOf(int end)
        {
            var selector = text[_preludeStart.._position].Trim();
            var under = string.Join(" | ", _context.Reverse().Select(entry => entry.Prelude));
            var identity = $"{file} :: {under} :: {SourceSelector(selector)}";
            var rank = _occurrences[identity] = _occurrences.GetValueOrDefault(identity) + 1;
            var key = rank == 1 ? identity : $"{identity} #{rank}";
            var contracts = ReadVariables(StripComments(text[(_position + 1)..Math.Max(_position + 1, end - 1)]));
            return new CssRule(key, file, StripComments(selector), SkipBlank(text, _preludeStart), end, contracts);
        }
    }

    // The offset after the comment that starts at the given one, or -1 if none starts there.
    private static int CommentEnd(string text, int position, int to)
    {
        if (text[position] != '/' || position + 1 >= to || text[position + 1] != '*')
            return -1;
        var close = text.IndexOf("*/", position + 2, StringComparison.Ordinal);
        return close < 0 ? to : close + 2;
    }

    /// <summary>
    /// A selector as written in its source: without the scope attributes and the <c>::deep</c> of the scoped styles, its blanks
    /// and combinators written one way.
    /// </summary>
    public static string SourceSelector(string selector) =>
        Normalize(ScopePattern().Replace(StripComments(selector).Replace("::deep", " ", StringComparison.Ordinal), ""));

    private static string Normalize(string text)
    {
        var collapsed = BlankPattern().Replace(text, " ").Trim();
        return CombinatorPattern().Replace(collapsed, "$1");
    }

    private static string StripComments(string text) => CommentPattern().Replace(text, " ");

    private static int SkipBlank(string text, int position)
    {
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position]))
            {
                position++;
            }
            else if (CommentEnd(text, position, text.Length) is var close and >= 0)
            {
                position = close;
            }
            else
            {
                break;
            }
        }
        return position;
    }

    private static int SkipString(string text, int position, int to)
    {
        var quote = text[position];
        position++;
        while (position < to && text[position] != quote)
            position += text[position] == '\\' ? 2 : 1;
        return Math.Min(position + 1, to);
    }

    // The offset after the brace that closes the block opened at the given one; the declarations of a style rule nest no
    // rule (the frontend writes no nested CSS: choix-implementation/frontend/rendu-et-styles.md).
    private static int BlockEnd(string text, int open, int to)
    {
        var depth = 0;
        var position = open;
        while (position < to)
        {
            var character = text[position];
            if (character is '"' or '\'')
            {
                position = SkipString(text, position, to);
                continue;
            }
            if (CommentEnd(text, position, to) is var close and >= 0)
            {
                position = close;
                continue;
            }
            if (character == '{')
                depth++;
            else if (character == '}' && --depth == 0)
                return position + 1;
            position++;
        }
        return to;
    }

    /// <summary>
    /// The contracts of the themes: the custom properties the base theme declares (choix-implementation/socle/themes.md), which
    /// every theme gives its values and the screens read.
    /// </summary>
    public static IReadOnlySet<string> Contracts(string repository) =>
        DeclarationPattern().Matches(StripComments(File.ReadAllText(Path.Combine(repository, FrontendFolder, "wwwroot", "themes", "base.css"))))
            .Select(match => match.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);

    // The custom properties the declarations of a block read, those that declare a custom property excepted: a value given to
    // a custom property is not drawn by the rule, but by the rules that read it.
    private static List<string> ReadVariables(string block) =>
        [.. block.Split(';')
            .Select(declaration => declaration.Split(':', 2))
            .Where(parts => parts.Length == 2 && !parts[0].Trim().StartsWith("--", StringComparison.Ordinal))
            .SelectMany(parts => VariablePattern().Matches(parts[1]).Select(match => match.Groups["name"].Value))
            .Distinct(StringComparer.Ordinal)];

    [GeneratedRegex(@"var\(\s*(?<name>--[\w-]+)")]
    private static partial Regex VariablePattern();

    [GeneratedRegex(@"(?<![\w-])(?<name>--[\w-]+)\s*:")]
    private static partial Regex DeclarationPattern();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"\[b-[a-z0-9]{10}\]")]
    private static partial Regex ScopePattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex BlankPattern();

    [GeneratedRegex(@"\s*([>+~,])\s*")]
    private static partial Regex CombinatorPattern();

    // The fingerprint MapStaticAssets puts in the name of an asset, before its extensions (app.abc123def4.css,
    // Bdtheque.Frontend.abc123def4.styles.css).
    [GeneratedRegex(@"\.[a-z0-9]{10}((?:\.[a-z]+)+)$")]
    private static partial Regex FingerprintPattern();

    // The comment the compilation of the scoped styles puts before the rules of each component, its path from the root of the
    // project (/Components/…), or from its static assets when the bundle is that of a library (_content/<project>/…).
    [GeneratedRegex(@"/\* (?:_content/Bdtheque\.Frontend)?/(?<file>[^ ]+\.razor)\.rz\.scp\.css \*/")]
    private static partial Regex ComponentMarkPattern();
}
