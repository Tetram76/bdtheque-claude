namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// A fact that runs a script of a page with Node.js, which a development machine may not have. The runners of the CI have
/// it: there, its absence is a failure, never a test silently skipped.
/// </summary>
internal sealed class NodeFactAttribute : FactAttribute
{
    public NodeFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CI") is null && !IsInstalled())
            Skip = "Node.js is not on the path.";
    }

    private static bool IsInstalled()
    {
        var program = OperatingSystem.IsWindows() ? "node.exe" : "node";
        return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Any(folder => File.Exists(Path.Combine(folder, program)));
    }
}
