using System.Reflection.Metadata;
using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests;

/// <summary>
/// The lines of a component its symbols designate, from which the coverage is measured. For markup within a larger C# expression
/// (a condition, an argument), the Razor compiler places the end of the statement by the length of the code it generates, not of
/// the source: the coverage then counts lines that hold no code, some of them beyond the end of the file, which SonarQube Cloud
/// refuses. Markup that is the whole expression of its own member is free of it.
/// </summary>
public sealed class ComponentSequencePointsTests
{
    private const string ProjectFolder = "src/Bdtheque.Frontend/";

    [Fact]
    public void NoStatementOfAComponentIsPlacedOnLinesThatAreNotItsOwn()
    {
        var statements = ReadComponentStatements();

        Assert.NotEmpty(statements);
        var sources = statements.Select(statement => statement.Component).Distinct()
            .ToDictionary(component => component, component => File.ReadAllLines(Path.Combine(RepositoryRoot(), component)));
        var misplaced = statements
            .Where(statement => IsMisplaced(statement, sources[statement.Component]))
            .Select(statement => $"{statement.Component}:{statement.StartLine}")
            .Distinct().Order(StringComparer.Ordinal).ToList();

        Assert.True(misplaced.Count == 0,
            $"Markup within a larger C# expression, to move to a member of its own (RenderFragment Name() => @<…>;):{Environment.NewLine}"
            + string.Join(Environment.NewLine, misplaced));
    }

    private static bool IsMisplaced(Statement statement, string[] source) =>
        statement.EndLine > source.Length
        || (statement.EndLine > statement.StartLine
            && source[(statement.StartLine - 1)..statement.EndLine].Any(line =>
                line.Contains("@<", StringComparison.Ordinal) || line.Contains("__builder", StringComparison.Ordinal)));

    private static List<Statement> ReadComponentStatements()
    {
        using var symbols = File.OpenRead(Path.ChangeExtension(typeof(AppPaths).Assembly.Location, ".pdb"));
        using var provider = MetadataReaderProvider.FromPortablePdbStream(symbols);
        var reader = provider.GetMetadataReader();

        return
        [
            .. from handle in reader.MethodDebugInformation
               let method = reader.GetMethodDebugInformation(handle)
               where !method.SequencePointsBlob.IsNil
               from point in method.GetSequencePoints()
               where !point.IsHidden
               let document = reader.GetString(reader.GetDocument(point.Document).Name).Replace('\\', '/')
               where document.EndsWith(".razor", StringComparison.Ordinal)
               // The root is that of the build, which the CI replaces by a fixed one (ContinuousIntegrationBuild).
               select new Statement(document[document.LastIndexOf(ProjectFolder, StringComparison.Ordinal)..], point.StartLine, point.EndLine),
        ];
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Bdtheque.slnx")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root (Bdtheque.slnx) not found.");
    }

    private sealed record Statement(string Component, int StartLine, int EndLine);
}
