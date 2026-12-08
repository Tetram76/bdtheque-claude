using Bdtheque.Frontend.Api;
using Bdtheque.Frontend.Audience;
using Bdtheque.Frontend.Components;
using Bdtheque.Frontend.Components.Controls;
using Bdtheque.Frontend.Formatting;
using Bdtheque.Frontend.Hosting;
using Bdtheque.Frontend.Lists;
using Bdtheque.Frontend.Navigation;
using Bdtheque.Frontend.Security;
using Bdtheque.Frontend.Theming;
using Bdtheque.Frontend.Visits;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // Tells the circuit which messages of the browser are an action of the administrator, which keeps its session alive.
    .AddHubOptions(options => options.AddFilter(new AdminCircuitActionFilter()))
    // An interactive component keeps the time zone of the request that opened its circuit, which brings no cookie.
    .RegisterPersistentService<BrowserTimeZone>(RenderMode.InteractiveServer)
    // Nor does it bring the visit of the audience measurement, in which it records its actions.
    .RegisterPersistentService<CircuitAudienceVisit>(RenderMode.InteractiveServer);

// No text shown to the user is written in the code: each component reads its own
// (choix-implementation/socle/transverse/internationalisation.md). The display culture is a setting of the application,
// French of France the only one
// offered (fonctionnel/presentation/langue-et-culture-d-affichage.md): never the one the browser asks for.
builder.Services.AddLocalization();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.SetDefaultCulture(DisplayCulture.Name).AddSupportedCultures(DisplayCulture.Name).AddSupportedUICultures(DisplayCulture.Name);
    options.RequestCultureProviders.Clear();
});
// The time zone of the browser, which its cookie brings to every request (choix-implementation/socle/transverse/internationalisation.md),
// re-executed error pages included.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(services => new BrowserTimeZone
{
    Name = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.Cookies[BrowserTimeZone.CookieName],
});
builder.Services.AddScoped<DisplayFormatter>();
builder.Services.AddSingleton<RecordLabels>();
builder.Services.AddSingleton<Citation>();
// The ranges of the International ISBN Agency, downloaded from its site at the start then every day (IsbnRangesRefresher).
builder.Services.AddSingleton<IsbnFormatter>();
builder.Services.AddOptions<IsbnRangesOptions>().Bind(builder.Configuration.GetSection(IsbnRangesOptions.SectionName));
builder.Services.AddHttpClient(IsbnRangesRefresher.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHostedService<IsbnRangesRefresher>();
builder.Services.AddSingleton<ValueLabels>();
builder.Services.AddSingleton<Bdtheque.Frontend.Search.CriteriaTexts>();
// Formats the values of the criteria as the request does.
builder.Services.AddScoped<Bdtheque.Frontend.Search.CriteriaExplanation>();
builder.Services.AddScoped<EditionTraitTexts>();
builder.Services.AddScoped<Bdtheque.Frontend.Components.Lists.AlbumCandidates>();
// Depends on the formatting of the request, in the time zone of its browser.
builder.Services.AddScoped<ChangeLogTexts>();
builder.Services.AddSingleton<AudienceFunctionNames>();
// What the pages draw at random at each display (e.g. the greeting of the dashboard), which the tests fix.
builder.Services.AddSingleton(Random.Shared);
builder.Services.AddScoped<RecordSearch>();
builder.Services.AddSingleton(new PageAssemblies([]));
builder.Services.AddScoped<VisitCookie>();
builder.Services.AddScoped<ListMemory>();
builder.Services.AddScoped<Bdtheque.Frontend.Entries.EntryHandover>();
builder.Services.AddScoped<BrowserWelcome>();
if (builder.Environment.IsEnvironment(FrontendEnvironments.Validation))
{
    builder.Services.AddScoped<VisitThemeSelector>();
    builder.Services.AddScoped<IThemeSelector, ChosenThemeSelector>();
}
else
{
    builder.Services.AddScoped<IThemeSelector, VisitThemeSelector>();
}
// The colours of the day of a theme painted by the cover of the spotlight, read by the root of the page.
builder.Services.AddScoped<IDayColorsSource, SpotlightDayColors>();
builder.Services.AddScoped<PageDayColors>();
builder.Services.AddScoped<AudienceOpposition>();
builder.Services.AddScoped<CircuitAudienceVisit>();
builder.Services.AddScoped<AudienceRecorder>();
builder.Services.AddSingleton(TimeProvider.System);

// The authentication cookie is owned exclusively by this container (BFF):
// `api` has no knowledge of the user (see choix-implementation/socle/transverse/authentification-mise-en-oeuvre.md).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Bdtheque.Auth";
        options.LoginPath = AppPaths.AdminLogin;
        options.AccessDeniedPath = AppPaths.AdminLogin;
        // Sliding over the idle timeout, bounded by the maximum lifetime that AdminSessions checks.
        options.ExpireTimeSpan = AdminSessions.IdleTimeout;
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            if (context.Principal is { } principal
                && context.HttpContext.RequestServices.GetRequiredService<AdminSessions>().IsCurrent(principal))
                return;
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        };
    });
builder.Services.AddAuthorization();
// The single administrator account, from the environment: missing, or without the second factor a deployment exposed in
// HTTPS requires, the application does not start.
builder.Services.AddOptions<AdminAccountOptions>()
    .Bind(builder.Configuration.GetSection(AdminAccountOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate<IOptions<PublicAddressOptions>>(
        (account, publicAddress) => AdminSecondFactor.AreSettingsValid(account, publicAddress.Value),
        "AdminAccount:TotpSecret must be a Base32 secret of at least 160 bits, and is required with an https PublicAddress:Url.")
    .ValidateOnStart();
builder.Services.AddSingleton<AdminCredentials>();
// One for the application: a code accepted once is refused to every later request.
builder.Services.AddSingleton<AdminSecondFactor>();
builder.Services.AddSingleton<AdminSessions>();
builder.Services.AddSingleton<AdminSignIn>();
// An interactive circuit keeps its principal for as long as it lives: the same session limits, checked again in it.
builder.Services.AddOptions<AdminCircuitOptions>();
builder.Services.AddScoped<AdminCircuitSession>();
builder.Services.AddScoped<CircuitHandler, AdminCircuitActivityHandler>();
builder.Services.AddScoped<AuthenticationStateProvider, AdminCircuitAuthenticationStateProvider>();
// One for the application: the failures of every request count against the same window.
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddScoped<AdminRecordCounts>();
builder.Services.AddCascadingAuthenticationState();
// Secure on an HTTPS request only, like the authentication cookie: never Secure by default, and always Secure would
// not be sent back by the browser on the internal deployment in HTTP
// (choix-implementation/deploiement/frontend-derriere-le-reverse-proxy-du-nas.md).
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

builder.Services.AddOptions<PublicAddressOptions>()
    .Bind(builder.Configuration.GetSection(PublicAddressOptions.SectionName))
    .Validate(options => options.IsValid(), "PublicAddress:Url must be an absolute http or https address, without path, query, fragment nor user information.")
    .ValidateOnStart();

builder.Services.AddOptions<InternalApiKeyOptions>()
    .Bind(builder.Configuration.GetSection(InternalApiKeyOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<ApiOptions>()
    .Bind(builder.Configuration.GetSection(ApiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// HTTP client for `api`, only reachable over the internal Docker network, whose connection the relay of the media shares.
builder.Services.AddTransient<InternalApiKeyHandler>();
builder.Services.AddHttpClient<ApiClient>(ApiClient.HttpClientName, (services, client) =>
        client.BaseAddress = new Uri(services.GetRequiredService<IOptions<ApiOptions>>().Value.BaseUrl))
    .ConfigurePrimaryHttpMessageHandler(VisualMediaRelay.CreateHandler)
    .AddHttpMessageHandler<InternalApiKeyHandler>();
// The uploads of visuals, through the client of the API itself, whose connection, secret and address they share, without its
// fixed timeout: a heavy scan sent over a slow connection would exceed it, the upload being cancelled with the form that sends it
// instead.
builder.Services.AddTransient(services =>
{
    var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(ApiClient.HttpClientName);
    http.Timeout = Timeout.InfiniteTimeSpan;
    return new ApiUploadClient(http);
});
builder.Services.AddHttpForwarder();

builder.Services.AddHealthChecks();

var app = builder.Build();

// TLS is terminated by the reverse proxy of the NAS, and the internal deployment is reached in HTTP: neither
// UseHttpsRedirection nor UseHsts (choix-implementation/deploiement/frontend-derriere-le-reverse-proxy-du-nas.md).
// Before any other middleware, so that everything follows the public address rather than the connection of the proxy.
if (app.Services.GetRequiredService<IOptions<PublicAddressOptions>>().Value.ParsedUrl is { } publicAddress)
{
    var host = HostString.FromUriComponent(publicAddress);
    app.Use((context, next) =>
    {
        context.Request.Scheme = publicAddress.Scheme;
        context.Request.Host = host;
        return next(context);
    });
}

// Every response, static assets, error pages and redirects included, with the policy of the request as the public address
// gives it (choix-implementation/socle/frontend/en-tetes-de-securite.md).
app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error");

app.UseRequestLocalization();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// After the status code pages, so that a page re-executed for its status code reads them too, in its own scope.
PageDayColors.ReadBeforeRendering(app);

app.MapHealthChecks("/health");

app.MapStaticAssets();
app.MapVisualMediaRelay();
app.MapRazorComponents<App>()
    // The frame-ancestors directive Blazor adds by itself is in the one policy of every response (SecurityHeaders).
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null)
    .AddAdditionalAssemblies([.. app.Services.GetRequiredService<PageAssemblies>().Additional]);

app.Run();
