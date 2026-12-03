namespace Bdtheque.Infrastructure.Tests;

/// <summary>
/// A fact that needs a shell script to stand for a program of the path, such as docker, which Process.Start finds on the
/// path only outside Windows, where it looks for an executable file. The CI runs it on Linux.
/// </summary>
internal sealed class UnixFactAttribute : FactAttribute
{
    public UnixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
            Skip = "A shell script stands for a program of the path: Unix only.";
    }
}
