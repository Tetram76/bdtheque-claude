using System.Net;
using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using Bdtheque.Contracts.Errors;
using Bdtheque.Domain.Common;
using Bdtheque.Domain.Entities;
using Bdtheque.Domain.Enums;
using Bdtheque.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Api.Tests;

/// <summary>
/// The move of an edition to another album (<c>/admin/editions/{id}/move</c>, fonctionnel/regles-metier/deplacement-d-une-edition.md):
/// the edition passes with its identity, a targeted edition with its intent, the intent on the whole album of destination is
/// withdrawn, the album of departure stays as it is; the confirmation says it beforehand.
/// </summary>
public sealed class EditionMoveEndpointsTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task EditionMovePreview_PresentsTheEditionAndBothAlbums_WithTheirVersions()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: false);

        var preview = await PreviewAsync(seeded.Edition, seeded.To);

        Assert.Equal((seeded.Edition, 1989), (preview.Edition.Id, preview.Edition.PublicationYear));
        Assert.Equal(("Le Lotus bleu", "Tintin – Le Lotus bleu"), (preview.From.Title, preview.To.Title));
        Assert.Equal((seeded.FromVersion, seeded.ToVersion), (preview.FromVersion, preview.ToVersion));
        Assert.False(preview.IsTargeted);
        Assert.False(preview.WithdrawsPurchaseIntent);
    }

    [Fact]
    public async Task EditionMovePreview_OfTheLastOwnedEdition_SaysTheAlbumOfDepartureLeavesTheCollection()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: false);

        Assert.True((await PreviewAsync(seeded.Edition, seeded.To)).LeavesCollection);
    }

    [Fact]
    public async Task EditionMovePreview_OfATargetedEdition_SaysItMovesWithItsIntent_AndNoAlbumLeavesTheCollection()
    {
        var seeded = await SeedAsync(owned: false, destinationTargetedAsAWhole: false);

        var preview = await PreviewAsync(seeded.Edition, seeded.To);

        Assert.True(preview.IsTargeted);
        Assert.False(preview.LeavesCollection);
    }

    [Fact]
    public async Task EditionMovePreview_ToAnAlbumTargetedAsAWhole_SaysItsIntentIsWithdrawn()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: true);

        Assert.True((await PreviewAsync(seeded.Edition, seeded.To)).WithdrawsPurchaseIntent);
    }

    [Fact]
    public async Task EditionMovePreview_OfAnUnknownEdition_IsAFunctionalError()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: false);

        var response = await _client.GetAsync($"/admin/editions/{Guid.CreateVersion7()}/move?to={seeded.To}");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound, ProblemTypes.Functional);
    }

    [Fact]
    public async Task EditionMove_PassesTheEditionToTheOtherAlbum_WithItsVisuals_AndLeavesTheAlbumOfDepartureAsItIs()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: false);

        var response = await MoveAsync(seeded);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        var edition = await context.Editions.AsNoTracking().Include(e => e.Visuals).SingleAsync(e => e.Id == seeded.Edition);
        Assert.Equal(seeded.To, edition.AlbumId);
        Assert.Equal(AcquisitionMode.Purchase, edition.AcquisitionMode);
        Assert.Equal([seeded.Cover], edition.Visuals.Select(v => v.Id));
        Assert.True(await context.Albums.AnyAsync(a => a.Id == seeded.From));
    }

    [Fact]
    public async Task EditionMove_OfATargetedEdition_PassesItsIntentWithIt()
    {
        var seeded = await SeedAsync(owned: false, destinationTargetedAsAWhole: false);

        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(seeded)).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        var intent = await context.PurchaseIntents.AsNoTracking().SingleAsync(p => p.EditionId == seeded.Edition);
        Assert.Equal(seeded.To, intent.AlbumId);
        Assert.False(await context.PurchaseIntents.AnyAsync(p => p.AlbumId == seeded.From));
    }

    [Fact]
    public async Task EditionMove_ToAnAlbumTargetedAsAWhole_WithdrawsItsIntent_AndRecordsTheChanges()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: true);

        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(seeded)).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        Assert.False(await context.PurchaseIntents.AnyAsync(p => p.AlbumId == seeded.To && p.EditionId == null));
        var entries = await context.ChangeLog.Where(e => e.CreatedAt > seeded.SeededAt).ToListAsync();
        Assert.Contains(Assert.Single(entries, e => e.RecordId == seeded.Edition).Changes!, c => c.Attribute == ChangeLogAttribute.Album);
        Assert.Equal(ChangeLogOperation.Deletion, Assert.Single(entries, e => e.RecordId == seeded.WholeAlbumIntent).Operation);
    }

    [Fact]
    public async Task EditionMove_FromAStaleVersion_IsAFunctionalErrorAndMovesNothing()
    {
        var seeded = await SeedAsync(owned: true, destinationTargetedAsAWhole: false);
        var album = (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{seeded.To}"))!;
        (await _client.PutAsJsonAsync($"/admin/albums/{seeded.To}",
            new UpdateAlbumRequest(album.Content with { Summary = "Modifié entre-temps." }, album.Version))).EnsureSuccessStatusCode();

        var response = await MoveAsync(seeded);

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.Conflict, ProblemTypes.Functional);
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        Assert.Equal(seeded.From, (await context.Editions.AsNoTracking().SingleAsync(e => e.Id == seeded.Edition)).AlbumId);
    }

    [Fact]
    public async Task EditionMove_LeavingAPriceWithoutReferenceDate_IsABusinessErrorAndMovesNothing()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        var publisher = new Publisher($"Casterman {Guid.NewGuid():N}");
        var dated = new Album("Le Lotus bleu", null);
        dated.SetFirstPublicationDate(1936, null);
        var priced = new Edition(dated, publisher);
        dated.RecordAcquisition(priced, new EditionAcquisition(AcquisitionMode.Purchase, null, 10m, "EUR", false, null, null));
        var undated = new Album("Tintin – Le Lotus bleu", null);
        context.AddRange(dated, undated);
        await context.SaveChangesAsync();
        var preview = await PreviewAsync(priced.Id, undated.Id);

        // The price, dated by the first publication of its album only, in an album without date.
        var response = await _client.PostAsJsonAsync(
            $"/admin/editions/{priced.Id}/move", new EditionMoveRequest(preview.FromVersion, undated.Id, preview.ToVersion));

        await ProblemAssert.IsBusinessProblemAsync(response, DomainRules.EditionAcquisitionPriceReferenceDateRequired);
        Assert.Equal(dated.Id, (await context.Editions.AsNoTracking().SingleAsync(e => e.Id == priced.Id)).AlbumId);
    }

    private Task<HttpResponseMessage> MoveAsync(Seeded seeded) =>
        _client.PostAsJsonAsync($"/admin/editions/{seeded.Edition}/move", new EditionMoveRequest(seeded.FromVersion, seeded.To, seeded.ToVersion));

    private async Task<EditionMovePreview> PreviewAsync(Guid edition, Guid to) =>
        (await _client.GetFromJsonAsync<EditionMovePreview>($"/admin/editions/{edition}/move?to={to}"))!;

    private sealed record Seeded(
        Guid Edition, Guid Cover, Guid From, uint FromVersion, Guid To, uint ToVersion, Guid? WholeAlbumIntent, DateTimeOffset SeededAt);

    // « Le Lotus bleu », an edition of 1989, bought or targeted, with its cover; « Tintin – Le Lotus bleu », the same album entered
    // twice, without edition, targeted as a whole or not.
    private async Task<Seeded> SeedAsync(bool owned, bool destinationTargetedAsAWhole)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BdthequeDbContext>();
        var publisher = new Publisher($"Casterman {Guid.NewGuid():N}");
        var from = new Album("Le Lotus bleu", null);
        var edition = new Edition(from, publisher);
        edition.SetPublicationYear(1989);
        if (owned)
            from.RecordAcquisition(edition, new EditionAcquisition(AcquisitionMode.Purchase, new DateOnly(1990, 2, 14), 12.5m, "EUR", false, null, null));
        else
            from.AddPurchaseIntent(edition);
        var cover = edition.AppendVisual(VisualType.Cover, $"{Guid.NewGuid():N}.jpg", TestPalette.Any);
        var to = new Album("Tintin – Le Lotus bleu", null);
        var wholeAlbum = destinationTargetedAsAWhole ? to.AddPurchaseIntent() : null;
        context.AddRange(publisher, from, to);
        await context.SaveChangesAsync();

        var fromForm = (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{from.Id}"))!;
        var toForm = (await _client.GetFromJsonAsync<AlbumForm>($"/admin/albums/{to.Id}"))!;
        return new Seeded(
            edition.Id, cover.Id, from.Id, fromForm.Version, to.Id, toForm.Version, wholeAlbum?.Id, await context.ChangeLog.MaxAsync(e => e.CreatedAt));
    }
}
