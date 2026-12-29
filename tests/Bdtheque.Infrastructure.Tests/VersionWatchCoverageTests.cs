using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// The version watch covers every technology of the project, not only those of its code
/// (gestion-projet/depot/mises-a-jour-des-dependances.md). It reads each one where the repository names its version, so a
/// technology added elsewhere would escape it silently: these tests look for every declaration of a version that the
/// tooling can hold, and expect the watch to name it.
/// </summary>
[Trait("Category", RepositoryFiles.Category)]
public sealed partial class VersionWatchCoverageTests
{
    private static readonly string Watch = RepositoryFiles.Read(Path.Combine("scripts", "Get-DependencyUpdates.ps1"));

    [Fact]
    public void ThirdPartyImages_AreWatched()
    {
        var images = Files("docker", "Dockerfile").SelectMany(file => Matches(DockerfileImage(), file))
            .Concat(ComposeFiles().SelectMany(file => Matches(ComposeImage(), file)))
            .Concat(Files("scripts", "*.ps1").Concat(Files(Path.Combine(".github", "scripts"), "*")).SelectMany(file => Matches(RegistryImage(), file)))
            .Where(found => !OwnImage().IsMatch(found.Name))
            .ToList();

        Assert.NotEmpty(images);
        AssertWatched(images);
    }

    [Fact]
    public void ToolsInstalledByTheWorkflows_AreWatched()
    {
        var tools = Workflows().SelectMany(file => Matches(ToolVersion(), file))
            // Watched through the image of the SDK, whose version the workflows share (SdkVersionTests).
            .Where(found => found.Name != "dotnet-version")
            .ToList();

        Assert.NotEmpty(tools);
        AssertWatched(tools);
    }

    [Fact]
    public void Actions_ArePinnedInTheFormThatTheWatchReads()
    {
        var actions = Workflows().SelectMany(file => Matches(Action(), file)).Where(found => !found.Name.StartsWith("./", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(actions);
        Assert.All(actions, found => Assert.True(PinnedAction().IsMatch(found.Name),
            $"{found.File}: {found.Name} is not pinned to a commit with its version in a comment, so the version watch skips it."));
    }

    [Fact]
    public void PowerShellScripts_StateTheVersionTheyRequire()
    {
        var scripts = new[] { "scripts", ".github", Path.Combine(".claude", "hooks"), Path.Combine(".claude", "skills") }
            .SelectMany(folder => Files(folder, "*.ps1").Concat(Files(folder, "*.psm1")))
            .ToList();

        Assert.NotEmpty(scripts);
        Assert.All(scripts, file => Assert.True(RequiredPowerShell().IsMatch(File.ReadLines(file).FirstOrDefault() ?? ""),
            $"{Path.GetRelativePath(RepositoryFiles.Root, file)} does not state on its first line the version of PowerShell it requires, which the version watch reads."));
    }

    private static void AssertWatched(IEnumerable<(string File, string Name)> technologies) =>
        Assert.All(technologies, found => Assert.True(Watch.Contains(found.Name, StringComparison.Ordinal),
            $"{found.File}: '{found.Name}' is not covered by scripts/Get-DependencyUpdates.ps1."));

    private static IEnumerable<string> Files(string folder, string pattern) =>
        Directory.EnumerateFiles(Path.Combine(RepositoryFiles.Root, folder), pattern, SearchOption.AllDirectories);

    private static IEnumerable<string> Workflows() => Files(Path.Combine(".github", "workflows"), "*.yml");

    private static IEnumerable<string> ComposeFiles() =>
        [Path.Combine(RepositoryFiles.Root, "docker-compose.yml"), .. Files("docker", "compose.yaml"), .. Files(Path.Combine(".github", "pentest"), "compose.yaml")];

    private static IEnumerable<(string File, string Name)> Matches(Regex pattern, string file) =>
        pattern.Matches(File.ReadAllText(file))
            .Select(match => (Path.GetRelativePath(RepositoryFiles.Root, file), match.Groups["name"].Value));

    // An image is named without its registry nor its tag. A stage of the same Dockerfile, named without a tag, is none.
    [GeneratedRegex(@"^FROM\s+(?:--\S+\s+)*(?:[\w-]+(?:\.[\w-]+)+/)?(?<name>[\w./-]+):", RegexOptions.Multiline)]
    private static partial Regex DockerfileImage();

    [GeneratedRegex(@"^\s*image:\s*(?:[\w-]+(?:\.[\w-]+)+/)?(?<name>[\w./-]+)", RegexOptions.Multiline)]
    private static partial Regex ComposeImage();

    [GeneratedRegex(@"\b(?:mcr\.microsoft\.com|ghcr\.io|docker\.io|quay\.io)/(?<name>[\w./-]+):")]
    private static partial Regex RegistryImage();

    [GeneratedRegex(@"^(tetram76/)?bdtheque-")]
    private static partial Regex OwnImage();

    [GeneratedRegex(@"^\s+(?<name>[a-z]+-version):", RegexOptions.Multiline)]
    private static partial Regex ToolVersion();

    [GeneratedRegex(@"^\s*(?:- )?uses:\s*(?<name>[^\r\n]+)", RegexOptions.Multiline)]
    private static partial Regex Action();

    [GeneratedRegex(@"^[\w.-]+/[\w.-]+(/[\w./-]+)?@[0-9a-f]{40} # v\d+\.\d+\.\d+$")]
    private static partial Regex PinnedAction();

    [GeneratedRegex(@"^#Requires -Version \d+(\.\d+)?$")]
    private static partial Regex RequiredPowerShell();
}
