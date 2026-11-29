using System.Text.RegularExpressions;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The address a page is expected to reach, asserted by <c>Assertions.Expect(page).ToHaveURLAsync</c>, which the driver
/// polls in a single call: on failure, it tells the address reached. Never through the waits of the client that check what
/// they received before subscribing to what comes, and lose what arrives in between (BannedSymbols.txt).
/// </summary>
internal static class PageAddress
{
    /// <summary>The address of <paramref name="path"/> with exactly <paramref name="query"/>, none by default.</summary>
    public static Regex Of(string path, string query = "") => new($@"^[a-z]+://[^/]+{Regex.Escape(path + query)}$");

    /// <summary>
    /// The list at <paramref name="path"/> back from the saving of <paramref name="saved"/> (visuel/listes/principes-communs.md,
    /// fiche enregistrée): narrowed by <paramref name="criteria"/>, with exactly them, its page kept; without, the whole list
    /// placed on the page of the record, whichever it is in a base shared by the tests. A record created, whose identifier the
    /// test does not know (<paramref name="saved"/> <c>null</c>), is any record.
    /// </summary>
    public static Regex BackFromSaving(string path, Guid? saved = null, string criteria = "")
    {
        var record = saved?.ToString() ?? "[0-9a-f-]{36}";
        return criteria.Length > 0
            ? new($@"^[a-z]+://[^/]+{Regex.Escape($"{path}?{criteria}&saved=")}{record}$")
            : new($@"^[a-z]+://[^/]+{Regex.Escape(path)}\?(page=\d+&)?saved={record}$");
    }

    /// <summary>The address of <paramref name="path"/>, whatever its query.</summary>
    public static Regex OfPath(string path) => new($@"^[a-z]+://[^/]+{Regex.Escape(path)}(\?.*)?$");
}
