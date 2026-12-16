using System.Text.Json;

namespace Bdtheque.ValidationGuide;

/// <summary>
/// What the validation environment tells the guide (section <c>Guide</c>, docker/validation/compose.yaml), all of it about
/// the environment it runs in, nothing about the themes.
/// </summary>
public sealed class GuideOptions
{
    /// <summary>The address of the frontend for the browser of the user, which the steps open.</summary>
    public string FrontendAddress { get; set; } = "http://localhost:8180";

    /// <summary>The file in which the load of the validation data writes its landmarks; absent without the data.</summary>
    public string LandmarksFile { get; set; } = "/landmarks/landmarks.json";

    /// <summary>The commit validated, which the recap names.</summary>
    public string Commit { get; set; } = "unknown";

    /// <summary>The command that started the environment, to start it again with or without the data.</summary>
    public string StartCommand { get; set; } = "./scripts/Start-Validation.ps1";

    /// <summary>The account of the administration, fixed and fictitious.</summary>
    public string? AdminLogin { get; set; }

    public string? AdminPassword { get; set; }

    /// <summary>
    /// The files changed since the commit the environment ran before, for the same pull request, separated by spaces: the steps
    /// they designate are to review after a correction.
    /// </summary>
    public string? ChangedFiles { get; set; }

    /// <summary>
    /// The commit the environment ran before, for the same pull request, against which <see cref="ChangedFiles"/> are
    /// counted: a step seen on it, and not to review, stays seen. None for a first start.
    /// </summary>
    public string? BaseCommit { get; set; }

    public IReadOnlySet<string> ChangedFileSet =>
        (ChangedFiles ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The landmarks of the validation data, read at each request: the data are loaded after the guide has started, and a
    /// start that keeps the data keeps them. None without the data.
    /// </summary>
    public IReadOnlyDictionary<string, Guid>? ReadLandmarks() =>
        File.Exists(LandmarksFile)
            ? JsonSerializer.Deserialize<Dictionary<string, Guid>>(File.ReadAllText(LandmarksFile))
                ?? throw new InvalidDataException($"{LandmarksFile} is empty.")
            : null;
}
