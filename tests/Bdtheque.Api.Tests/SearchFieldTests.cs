using System.Linq.Expressions;
using Bdtheque.Api.Search;
using Bdtheque.Domain.Entities;
using static Bdtheque.Contracts.Search.SearchComparison;

namespace Bdtheque.Api.Tests;

/// <summary>The comparisons a data allows, read at each criterion checked and in the loops of the optimizer.</summary>
public sealed class SearchFieldTests
{
    private static readonly Expression<Func<Album, bool>> IsSpecialIssue = album => album.IsSpecialIssue;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Comparisons_AreBuiltOnce(bool isOptional)
    {
        var field = new BooleanField("specialIssue", IsSpecialIssue, isOptional);

        Assert.Equal(isOptional ? [Is, IsNot, IsSet, IsNotSet] : [Is, IsNot], field.Comparisons);
        Assert.Same(field.Comparisons, field.Comparisons);
    }
}
