using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Components.Pages.Admin;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Tests.Audience;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Bdtheque.Frontend.Tests.Pages;

/// <summary>
/// The address of each merge written by hand: what it carries that cannot be read is left out, as in the address of a list,
/// instead of failing the request with a technical error (found by the pentest audit, #759).
/// </summary>
public sealed class MergeAddressTests : BunitContext
{
    private static readonly Guid Record = Guid.Parse("01900000-0000-7000-8000-0000000000a1");

    private readonly FakeAdminApi _api = new(new FakeAudienceApi());
    private readonly TestRequest _request = new(
        new Dictionary<string, string> { [BrowserVisit.CookieName] = new BrowserVisit(new DateOnly(2026, 11, 3), "planche", new DateOnly(2026, 11, 3)).Format() },
        authenticated: true);

    public MergeAddressTests()
    {
        _api.AddServices(Services, _request);
        Services.AddScoped<RecordSearch>();
        Services.AddSingleton(TimeProvider.System);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    public static TheoryData<Type, string, string, string> Merges => new()
    {
        { typeof(AdminMergeAlbums), AppPaths.AdminMergeAlbums, "album", AppPaths.AdminAlbums },
        { typeof(AdminMergeSeries), AppPaths.AdminMergeSeries, "series", AppPaths.AdminSeries },
        { typeof(AdminMergeEditions), AppPaths.AdminMergeEditions, "edition", AppPaths.AdminEditions },
        { typeof(AdminMergeAuthors), AppPaths.AdminMergeAuthors, "author", AppPaths.AdminAuthors },
        { typeof(AdminMergePublishers), AppPaths.AdminMergePublishers, "publisher", AppPaths.AdminPublishers },
        { typeof(AdminMergeGenres), AppPaths.AdminMergeGenres, "genre", AppPaths.AdminGenres },
        { typeof(AdminMergeUniverses), AppPaths.AdminMergeUniverses, "universe", AppPaths.AdminUniverses },
    };

    [Theory, MemberData(nameof(Merges))]
    public void MalformedRecord_LeadsToTheList(Type page, string path, string record, string list) =>
        AssertLeadsToTheList(page, $"{path}?{record}={Record}w&other={Record}&suggested=true", list);

    [Theory, MemberData(nameof(Merges))]
    public void MalformedOtherRecord_LeadsToTheList(Type page, string path, string record, string list) =>
        AssertLeadsToTheList(page, $"{path}?{record}={Record}&other={Record}w&suggested=maybe", list);

    private void AssertLeadsToTheList(Type page, string address, string list)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);

        Render(builder =>
        {
            builder.OpenComponent<CascadingValue<Microsoft.AspNetCore.Http.HttpContext>>(0);
            builder.AddComponentParameter(1, "Value", _request.Context);
            builder.AddComponentParameter(2, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent(0, page);
                content.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.Equal(list, new Uri(navigation.Uri).AbsolutePath);
        Assert.DoesNotContain(_api.Requested, path => path.Contains("/merge", StringComparison.Ordinal));
    }
}
