namespace Bdtheque.ValidationPath;

/// <summary>The repository the computation runs in, found from the current folder.</summary>
public static class Repository
{
    /// <summary>The root of the repository: the first folder up from the current one that holds the solution.</summary>
    public static string Root { get; } = Find(Directory.GetCurrentDirectory());

    /// <summary>The folder of the content of the guide, where the path is written.</summary>
    public static string GuideFolder => Path.Combine(Root, "src", "Bdtheque.ValidationGuide");

    /// <summary>The root of the repository from a folder in it.</summary>
    /// <exception cref="DirectoryNotFoundException">A folder outside of the repository.</exception>
    public static string Find(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "Bdtheque.slnx")))
                return current.FullName;
        }
        throw new DirectoryNotFoundException($"No repository of the BDthèque above {folder}.");
    }
}
