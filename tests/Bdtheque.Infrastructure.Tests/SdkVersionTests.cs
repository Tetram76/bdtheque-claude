using System.Text.RegularExpressions;

namespace Bdtheque.Infrastructure.Tests;

[Trait("Category", RepositoryFiles.Category)]
public sealed partial class SdkVersionTests
{
    [Fact]
    public void Workflows_UseTheSdkOfTheDockerfiles()
    {
        // The CI vouches for the images only if it builds with their SDK; global.json, a minimum for
        // the development machines, cannot carry that exact version
        // (gestion-projet/depot/mises-a-jour-des-dependances.md).
        var dockerfiles = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, "docker"), "Dockerfile", SearchOption.AllDirectories);
        var workflows = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, ".github", "workflows"), "*.yml");

        var imageVersions = dockerfiles.SelectMany(file => Versions(SdkImage(), file)).ToList();
        var workflowVersions = workflows.SelectMany(file => Versions(WorkflowSdk(), file)).ToList();

        Assert.NotEmpty(imageVersions);
        Assert.NotEmpty(workflowVersions);
        var expected = imageVersions[0].Version;
        Assert.All(imageVersions.Concat(workflowVersions), found => Assert.Equal((found.File, expected), found));
    }

    [Fact]
    public void Workflows_ReuseTheSdkOfTheRunnerImage()
    {
        // The runner image already holds the exact SDK of the workflows: reusing it spares each job two downloads
        // (the SDK, and the LTS runtime of the pre-pass) and their failures, and an SDK the image lacks is still
        // installed online.
        var steps = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, ".github", "workflows"), "*.yml")
            .SelectMany(file => SetupDotnetStep().Matches(File.ReadAllText(file))
                .Select(match => (File: Path.GetRelativePath(RepositoryFiles.Root, file), Inputs: match.Groups["inputs"].Value)))
            .ToList();

        Assert.NotEmpty(steps);
        Assert.All(steps, step =>
        {
            Assert.True(CheckLatestOff().IsMatch(step.Inputs), $"{step.File}: setup-dotnet without check-latest: false.");
            Assert.True(LtsPrepassSkipped().IsMatch(step.Inputs), $"{step.File}: setup-dotnet without skip-lts-prepass: true.");
        });
    }

    private static IEnumerable<(string File, string Version)> Versions(Regex pattern, string file) =>
        pattern.Matches(File.ReadAllText(file))
            .Select(match => (Path.GetRelativePath(RepositoryFiles.Root, file), match.Groups["version"].Value));

    [GeneratedRegex(@"mcr\.microsoft\.com/dotnet/sdk:(?<version>[^\s-]+)")]
    private static partial Regex SdkImage();

    [GeneratedRegex(@"dotnet-version:\s*""?(?<version>[^\s""]+)")]
    private static partial Regex WorkflowSdk();

    // The step's own lines: those after its uses line, up to the next step of the list or the end of the file.
    [GeneratedRegex(@"uses:\s*actions/setup-dotnet@[^\n]*\n(?<inputs>(?:[ \t]*(?!- )[^\n]*\n)*?)(?=[ \t]*- |\z)")]
    private static partial Regex SetupDotnetStep();

    [GeneratedRegex(@"^\s*check-latest:\s*false\s*$", RegexOptions.Multiline)]
    private static partial Regex CheckLatestOff();

    [GeneratedRegex(@"^\s*skip-lts-prepass:\s*true\s*$", RegexOptions.Multiline)]
    private static partial Regex LtsPrepassSkipped();
}
