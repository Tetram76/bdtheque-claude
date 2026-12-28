using Bdtheque.Frontend.Navigation;

namespace Bdtheque.Frontend.Tests.Navigation;

/// <summary>What the address of a merge carries, and what it cannot read, left out.</summary>
public sealed class MergeQueryTests
{
    private static readonly Guid First = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Second = Guid.Parse("01900000-0000-7000-8000-0000000000a2");

    [Fact]
    public void Parse_ReadsTheTwoRecords_AndWhetherTheOtherWasSuggested()
    {
        Assert.Equal(new MergeQuery(First, Second, true), Parse($"?genre={First}&other={Second}&suggested=true"));
        Assert.Equal(new MergeQuery(First, Second, false), Parse($"?genre={First}&other={Second}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?genre=&other=&suggested=")]
    [InlineData("?genre=01900000-0000-7000-8000-0000000000w1&other=1&suggested=maybe")]
    [InlineData("?genre=01900000-0000-7000-8000-0000000000a1&genre=01900000-0000-7000-8000-0000000000a2&suggested=true&suggested=true")]
    public void Parse_LeavesOutWhatItCannotRead(string query) =>
        Assert.Equal(new MergeQuery(null, null, false), Parse(query));

    private static MergeQuery Parse(string query) => MergeQuery.Parse($"http://localhost{AppPaths.AdminMergeGenres}{query}", "genre");
}
