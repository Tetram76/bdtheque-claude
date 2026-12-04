using System.Text.Json;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Frontend.Tests.Search;

/// <summary>Conditions compared as the API reads them, by their JSON: their lists are compared by their elements, not by reference.</summary>
internal sealed class ConditionComparer : IEqualityComparer<SearchCondition?>
{
    public static readonly ConditionComparer Instance = new();

    public bool Equals(SearchCondition? x, SearchCondition? y) => Json(x) == Json(y);

    public int GetHashCode(SearchCondition? obj) => Json(obj).GetHashCode(StringComparison.Ordinal);

    public static string Json(SearchCondition? condition) => JsonSerializer.Serialize(condition, JsonSerializerOptions.Web);
}
