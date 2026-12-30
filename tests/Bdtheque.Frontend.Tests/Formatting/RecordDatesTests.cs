using System.Globalization;
using Bdtheque.Frontend.Components.Formatting;
using Bdtheque.Frontend.Formatting;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Formatting;

public sealed class RecordDatesTests : BunitContext
{
    private static readonly DateTimeOffset Creation = new(2026, 12, 30, 9, 13, 5, TimeSpan.Zero);

    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public RecordDatesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        Services.AddLocalization();
        Services.AddScoped(_ => new BrowserTimeZone { Name = "Europe/Paris" });
        Services.AddScoped<DisplayFormatter>();
    }

    protected override void Dispose(bool disposing)
    {
        CultureInfo.CurrentCulture = _previous;
        base.Dispose(disposing);
    }

    [Fact]
    public void DifferentDates_AreEachSaid() =>
        Assert.Equal(
            "Édition créée le 30/12/2026 10:13, entrée dans la collection le 30/12/2026 10:15, modifiée le 31/12/2026 10:13.",
            Dates(Creation.AddMinutes(2), Creation.AddDays(1)));

    [Fact]
    public void RecordNeverModifiedSinceItsCreation_IsNotSaidModified() =>
        Assert.Equal("Édition créée le 30/12/2026 10:13.", Dates(null, Creation));

    [Fact]
    public void SameDates_AreSaidOnce() =>
        Assert.Equal("Édition créée et entrée dans la collection le 30/12/2026 10:13.", Dates(Creation, Creation));

    [Fact]
    public void SameDatesOfCreationAndEntry_AreSaidOnce_BeforeTheModification() =>
        Assert.Equal("Édition créée et entrée dans la collection le 30/12/2026 10:13, modifiée le 31/12/2026 10:13.",
            Dates(Creation, Creation.AddDays(1)));

    [Fact]
    public void SameDatesOfEntryAndModification_AreSaidOnce_AfterTheCreation() =>
        Assert.Equal("Édition créée le 30/12/2026 10:13, entrée dans la collection et modifiée le 31/12/2026 10:13.",
            Dates(Creation.AddDays(1), Creation.AddDays(1)));

    // The user compares what is written: two instants a few seconds apart read as the same date and time.
    [Fact]
    public void DatesThatReadTheSame_AreTheSame() =>
        Assert.Equal("Édition créée et entrée dans la collection le 30/12/2026 10:13.", Dates(Creation.AddSeconds(1), Creation.AddSeconds(20)));

    [Fact]
    public void DatesWithoutTime_AreComparedByTheirDay_InTheTimeZoneOfTheBrowser()
    {
        Assert.Equal("Édition créée le 30/12/2026.", Dates(null, Creation.AddHours(13), dateOnly: true));
        // 23:13 in universal time, already the next day in Paris.
        Assert.Equal("Édition créée le 30/12/2026, modifiée le 31/12/2026.", Dates(null, Creation.AddHours(14), dateOnly: true));
    }

    private string Dates(DateTimeOffset? entered, DateTimeOffset modified, bool dateOnly = false) =>
        string.Concat(Render<RecordDates>(parameters => parameters
            .Add(p => p.Created, "Édition créée").Add(p => p.CreatedAt, Creation)
            .Add(p => p.Entered, "entrée dans la collection").Add(p => p.EnteredAt, entered)
            .Add(p => p.Modified, "modifiée").Add(p => p.ModifiedAt, modified)
            .Add(p => p.DateOnly, dateOnly)).Nodes.Select(node => node.TextContent)).Trim();
}
