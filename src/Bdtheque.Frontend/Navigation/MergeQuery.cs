using Microsoft.AspNetCore.WebUtilities;

namespace Bdtheque.Frontend.Navigation;

/// <summary>
/// What the address of a merge carries (visuel/fusion/fusion-de-deux-fiches.md): the record it was asked from, under the name
/// of its type (e.g. <c>genre</c>), and the other one, chosen in the dialog of the list.
/// </summary>
/// <param name="Record">The record the merge was asked from, in the list; none when the address does not give it.</param>
/// <param name="Other">The other record, chosen in the dialog of the merge; none when the address does not give it.</param>
/// <param name="Suggested">Whether the other record is one the dialog proposed from its opening, rather than one its search found.</param>
public sealed record MergeQuery(Guid? Record, Guid? Other, bool Suggested)
{
    internal const string OtherName = "other";
    internal const string SuggestedName = "suggested";

    /// <summary>
    /// The merge the address carries, its record under the name <paramref name="recordName"/>; what it cannot read, which only an
    /// address written by hand carries, is left out. Blazor would throw on it (<c>SupplyParameterFromQuery</c> of a
    /// <see cref="Guid"/> or a <see cref="bool"/>), and the request would fail with a technical error.
    /// </summary>
    public static MergeQuery Parse(string address, string recordName)
    {
        var values = QueryHelpers.ParseQuery(new Uri(address).Query);
        return new MergeQuery(Id(recordName), Id(OtherName), bool.TryParse(Value(SuggestedName), out var suggested) && suggested);

        string? Value(string name) => values.TryGetValue(name, out var value) ? value.ToString() : null;

        Guid? Id(string name) => Guid.TryParse(Value(name), out var id) ? id : null;
    }
}
