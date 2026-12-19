using Bdtheque.ValidationGuide;
using Microsoft.Extensions.Options;

// The guide of validation of a theme, served by the validation environment alone (docker/validation/compose.yaml), never by
// production: it leads the user, step by step, over the real screens of the version under validation, in the theme judged
// (choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md).
var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<GuideOptions>(builder.Configuration.GetSection("Guide"));
builder.Services.AddSingleton(_ => GuideContent.Load(AppContext.BaseDirectory));

var app = builder.Build();

// Read at start, so that a content the guide cannot read stops the environment rather than a step.
_ = app.Services.GetRequiredService<GuideContent>();

app.Use(async (context, next) =>
{
    // The guide opens the screens in windows of their own, never in a frame: the frontend refuses to be framed.
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers.CacheControl = "no-store";
    await next(context);
});
app.UseStaticFiles();
// Routing after the files of wwwroot: matched first, the route of a theme (/{theme}) would take /guide.css for a theme,
// and the files, which serve no request already given an endpoint, would never be served.
app.UseRouting();

app.MapGet("/", (GuideContent content, IOptionsSnapshot<GuideOptions> options) =>
    Html(GuidePages.Home(content, options.Value)));

// A theme leads straight to its first step: each step gives the state of the whole path (decision of the user, #806).
app.MapGet("/{theme}", (string theme, GuideContent content, IOptionsSnapshot<GuideOptions> options) =>
    content.GuideOf(theme) is { } guide
        ? Results.Redirect($"/{guide.Theme.Key}/1")
        : NotFound(options.Value, $"Aucun thème offert n'a la clé « {theme} »."));

app.MapGet("/{theme}/recap", (string theme, GuideContent content, IOptionsSnapshot<GuideOptions> options) =>
    content.GuideOf(theme) is { } guide
        ? Html(GuidePages.Recap(guide, options.Value))
        : NotFound(options.Value, $"Aucun thème offert n'a la clé « {theme} »."));

app.MapGet("/{theme}/{number:int}", (string theme, int number, GuideContent content, IOptionsSnapshot<GuideOptions> options) =>
    StepOf(content, theme, number) is { } found
        ? Html(GuidePages.Step(found.Guide, found.Step, options.Value, options.Value.ReadLandmarks()))
        : NotFound(options.Value, $"Le guide du thème « {theme} » n'a pas d'étape {number}."));

// The real screen of a step, in the theme and the state to look at: a redirection, the address depending on the records of
// the data loaded.
app.MapGet("/{theme}/{number:int}/open/{window}", (
    string theme, int number, string window, GuideContent content, IOptionsSnapshot<GuideOptions> options) =>
{
    if (StepOf(content, theme, number) is not { } found || !GuidePages.Windows.ContainsKey(window))
        return NotFound(options.Value, $"Le guide du thème « {theme} » n'a pas d'étape {number} à ouvrir ainsi.");
    // The step itself when the environment cannot show its screen: it says how to start it again.
    return GuidePages.AddressToOpen(found.Step.State, options.Value.ReadLandmarks()) is not { } address
        ? Results.Redirect($"/{Uri.EscapeDataString(theme)}/{number}")
        : Results.Redirect(options.Value.FrontendAddress.TrimEnd('/') + GuideContent.InTheme(address, theme));
});

// The landmarks of the data loaded, for the computation of the path (scripts/Update-ThemeValidationPath.ps1).
app.MapGet("/landmarks", (IOptionsSnapshot<GuideOptions> options) => Results.Json(options.Value.ReadLandmarks()));

await app.RunAsync();

static (ThemeGuide Guide, GuideStep Step)? StepOf(GuideContent content, string theme, int number) =>
    content.GuideOf(theme) is { } guide && number >= 1 && number <= guide.Steps.Count ? (guide, guide.Steps[number - 1]) : null;

static IResult Html(string page) => Results.Content(page, "text/html; charset=utf-8");

static IResult NotFound(GuideOptions options, string what) =>
    Results.Content(GuidePages.NotFound(options, what), "text/html; charset=utf-8", statusCode: StatusCodes.Status404NotFound);
