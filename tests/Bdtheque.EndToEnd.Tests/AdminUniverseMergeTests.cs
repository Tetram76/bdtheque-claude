extern alias frontend;

using System.Net.Http.Json;
using Bdtheque.Contracts.Admin;
using frontend::Bdtheque.Frontend.Navigation;

namespace Bdtheque.EndToEnd.Tests;

/// <summary>
/// The merge of two universes and of their homonymous sub-universes (visuel/fusion/fusion-de-deux-fiches.md), on the application of
/// the merges (<see cref="MergeApplication"/>): from the dialog of the list to the merge, the data of the universe and of each pair
/// chosen, the confirmation and the list again; and the merge of a universe with one of its sub-universes, whose parent cannot be
/// kept. Its captures are in <see cref="Captures.AdminMergeCaptureTests"/>.
/// </summary>
[Collection(MergeApplication.Name)]
public sealed class AdminUniverseMergeTests(MergeApplication application) : BrowserTest<MergeApplication>(application)
{
    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Theory, InEachTheme]
    public async Task Merge_FromTheDialogOfTheList_MergesTheHomonymousSubUniverses_AndLeadsBackToTheList(string theme)
    {
        // Homonyms under two parents, the name of a universe being unique under its parent.
        var first = await CreateAsync($"Star Wars {_marker}");
        var second = await CreateAsync($"Star wars {_marker}", (await CreateAsync($"Lucasfilm {_marker}")).Id);
        var cloneWars = await CreateAsync("Clone Wars", first.Id);
        var twin = await CreateAsync("Clone wars", second.Id);
        var page = await OpenAsync(theme, $"{AppPaths.AdminUniverses}?q={_marker}&merge={first.Id}&mergeQ={Uri.EscapeDataString($"Star wars {_marker}")}");

        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Fusionner deux univers" });
        await dialog.GetByRole(AriaRole.Radio, new() { Name = $"Star wars {_marker}" }).CheckAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.Of(AppPaths.AdminMergeUniverses, $"?other={second.Id}&universe={first.Id}"));
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Fusionner deux univers");
        // The names of the universes and of the pair differ, and the parent is set on one side only, retained at once.
        await Assertions.Expect(page.Locator(".save-bar-state-long")).ToHaveTextAsync("2 données restent à choisir");
        var pair = page.GetByRole(AriaRole.Region, new() { Name = "Clone Wars" });
        await Assertions.Expect(pair).ToBeVisibleAsync();

        // The names differ by their case only: the value of each radio says its record.
        await page.GetByRole(AriaRole.Radiogroup, new() { Name = "Nom", Exact = true }).First.Locator("input[value=First]").CheckAsync();
        await pair.GetByRole(AriaRole.Radiogroup, new() { Name = "Nom", Exact = true }).Locator("input[value=Second]").CheckAsync();
        await Assertions.Expect(page.Locator(".save-bar-state-long")).ToHaveTextAsync("Tout est choisi");
        await page.GetByRole(AriaRole.Button, new() { Name = "Fusionner…" }).ClickAsync();

        var confirmation = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Fusionner les deux univers ?" });
        await Assertions.Expect(confirmation).ToContainTextAsync($"Les deux fiches n'en feront plus qu'une : «\u00A0Star Wars {_marker}\u00A0».");
        await Assertions.Expect(confirmation).ToContainTextAsync("Les sous-univers homonymes n'en feront plus qu'un chacun : «\u00A0Clone Wars\u00A0».");
        await confirmation.GetByRole(AriaRole.Button, new() { Name = "Fusionner définitivement" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(PageAddress.BackFromSaving(AppPaths.AdminUniverses, first.Id, $"q={_marker}"));
        using var api = Application.CreateApiClient();
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await api.GetAsync($"/admin/universes/{second.Id}")).StatusCode);
        // As many data of each sub-universe kept: the first one remains, with the name of the second.
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await api.GetAsync($"/admin/universes/{twin.Id}")).StatusCode);
        var keptPair = (await api.GetFromJsonAsync<UniverseForm>($"/admin/universes/{cloneWars.Id}"))!;
        Assert.Equal(("Clone wars", first.Id), (keptPair.Name, keptPair.ParentId));
    }

    // A universe and its sub-universe of the same name, without description: the parent of the sub-universe cannot be kept, so
    // that nothing is to choose but their homonymous sub-universes, whose block, the first presented, says the detail of the two
    // universes above its pairs (visuel/fusion/fusion-de-deux-fiches.md, #707); once every data is presented, the block of their
    // data says it.
    [Theory, InEachTheme]
    public async Task Merge_WithTheHomonymsAloneToChoose_SaysTheDetailOfBothUniversesAboveThePairs(string theme)
    {
        var first = await CreateAsync($"Star Wars {_marker}");
        var second = await CreateAsync($"Star Wars {_marker}", first.Id);
        await CreateAsync("Clone Wars", first.Id);
        await CreateAsync("Clone wars", second.Id);
        var page = await OpenAsync(theme, $"{AppPaths.AdminMergeUniverses}?universe={first.Id}&other={second.Id}");
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var pairs = page.Locator(".merge-group", new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Sous-univers homonymes" }) });
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ce que garde la fiche" })).ToBeHiddenAsync();
        await Assertions.Expect(pairs.Locator(".merge-records-lead")).ToBeVisibleAsync();
        await Assertions.Expect(pairs.Locator(".merge-records-detail").First).ToContainTextAsync("2 sous-univers · modifié le");

        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Tout afficher" }).CheckAsync();
        await Assertions.Expect(pairs.Locator(".merge-records-lead")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(".merge-records-detail:visible")).ToHaveCountAsync(2);
    }

    // Pairs of homonymous sub-universes at two levels: the name of each pair is chosen on its own, a choice in one never changing
    // that of the other (each its own group of radios, reported by the user).
    [Theory, InEachTheme]
    public async Task Merge_ThePairsOfSeveralLevels_EachChosenOnItsOwn(string theme)
    {
        var first = await CreateAsync($"Ombre {_marker}");
        var second = await CreateAsync($"ombre {_marker}", (await CreateAsync($"West {_marker}")).Id);
        var archipelago = await CreateAsync("Archipel", first.Id);
        var archipelagoTwin = await CreateAsync("archipel", second.Id);
        await CreateAsync("Port-Grisé", archipelago.Id);
        await CreateAsync("Port-grisé", archipelagoTwin.Id);
        var page = await OpenAsync(theme, $"{AppPaths.AdminMergeUniverses}?universe={first.Id}&other={second.Id}");
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        var upper = page.GetByRole(AriaRole.Region, new() { Name = "Archipel", Exact = true }).GetByRole(AriaRole.Radiogroup, new() { Name = "Nom", Exact = true });
        var lower = page.GetByRole(AriaRole.Region, new() { Name = "Archipel › Port-Grisé" }).GetByRole(AriaRole.Radiogroup, new() { Name = "Nom", Exact = true });
        await upper.Locator("input[value=First]").CheckAsync();
        await lower.Locator("input[value=Second]").CheckAsync();

        await Assertions.Expect(upper.Locator("input[value=First]")).ToBeCheckedAsync();
        await Assertions.Expect(lower.Locator("input[value=Second]")).ToBeCheckedAsync();

        // The rule above each pair is as far from what precedes it as from the path of the pair under it.
        var gaps = await page.EvaluateAsync<double[][]>("""
            () => [...document.querySelectorAll('.merge-pair')].map(pair => [
                pair.getBoundingClientRect().top - pair.previousElementSibling.getBoundingClientRect().bottom,
                parseFloat(getComputedStyle(pair).paddingBlockStart),
            ])
            """);
        Assert.Equal(2, gaps.Length);
        Assert.All(gaps, gap => Assert.Equal(gap[1], gap[0], 1));
    }

    [Theory, InEachTheme]
    public async Task Merge_WithOneOfItsSubUniverses_PresentsItsParentAsImpossible_AndRetainsTheOther(string theme)
    {
        var pratt = await CreateAsync($"Univers Hugo Pratt {_marker}");
        var first = await CreateAsync("Corto Maltese", pratt.Id);
        var second = await CreateAsync("Corto", first.Id);
        var page = await OpenAsync(theme, $"{AppPaths.AdminMergeUniverses}?universe={first.Id}&other={second.Id}");
        await PageReadiness.WaitUntilEntryFormInteractiveAsync(page);

        // Nothing to choose: left out of the reduced display, the default; presented by « Tout afficher ».
        var parent = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Univers parent" });
        await Assertions.Expect(parent).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Tout afficher" }).CheckAsync();
        await Assertions.Expect(parent.Locator("input[value=Second]")).ToBeDisabledAsync();
        await Assertions.Expect(parent.Locator("input[value=First]")).ToBeCheckedAsync();
        await Assertions.Expect(parent).ToContainTextAsync("Impossible : l'univers qui reste en serait son propre ancêtre.");
    }

    private async Task<IPage> OpenAsync(string theme, string path)
    {
        var page = await NewPageAsync(theme);
        await ApplicationHost.SignInAsync(page, path);
        await PageReadiness.WaitAsync(page);
        return page;
    }

    private async Task<UniverseForm> CreateAsync(string name, Guid? parentId = null)
    {
        using var api = Application.CreateApiClient();
        var response = await api.PostAsJsonAsync("/admin/universes", new CreateUniverseRequest(name, null, parentId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UniverseForm>())!;
    }
}
