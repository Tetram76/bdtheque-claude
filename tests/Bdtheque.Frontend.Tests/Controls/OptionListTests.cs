using Bdtheque.Frontend.Components.Controls;

namespace Bdtheque.Frontend.Tests.Controls;

/// <summary>
/// The list of the options of a combobox, anchored to its field, as wide as what it shows whatever the width of the field
/// (choix-implementation/socle/frontend/controles.md): the element of its combobox names the anchor that the list takes.
/// </summary>
public sealed class OptionListTests : BunitContext
{
    [Theory]
    [InlineData("f-collection-suggestions", "--f-collection-suggestions")]
    [InlineData("Input.Series_Id", "--Input_2e_Series_5f_Id")]
    [InlineData("criterion-12-records-suggestions", "--criterion-12-records-suggestions")]
    public void TheNameOfItsAnchor_IsADashedIdentifierOfItsIdentifier(string id, string anchor) =>
        Assert.Equal(anchor, OptionList.AnchorOf(id));

    [Fact]
    public void TwoIdentifiers_NeverGiveTheSameAnchor() =>
        Assert.NotEqual(OptionList.AnchorOf("a.b"), OptionList.AnchorOf("a_2e_b"));

    [Fact]
    public void TheList_TakesTheAnchorThatItsComboboxNames()
    {
        var list = Render<OptionList>(parameters => parameters.Add(p => p.Id, "f-series-suggestions").Add(p => p.Label, "Suggestions"));

        Assert.Equal("position-anchor: --f-series-suggestions", list.Find("ul").GetAttribute("style"));
    }
}
