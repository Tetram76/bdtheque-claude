using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Bdtheque.ValidationGuide;

/// <summary>
/// The pages of the guide, rendered by the server: the themes, the welcome of a theme, each step, and the recap. The script of
/// the guide (<c>wwwroot/guide.js</c>) keeps the remarks in the browser and opens the screens in windows of their width.
/// </summary>
public static class GuidePages
{
    /// <summary>The sizes of the windows of a step, those of the reference captures (choix-implementation/socle/themes.md).</summary>
    public static readonly IReadOnlyDictionary<string, (int Width, int Height, string Label)> Windows =
        new Dictionary<string, (int, int, string)>(StringComparer.Ordinal)
        {
            ["wide"] = (1440, 900, "Ouvrir sur grand écran"),
            ["phone"] = (414, 896, "Ouvrir à la largeur d'un smartphone"),
        };

    private static readonly HtmlEncoder Html = HtmlEncoder.Default;

    public static string Home(GuideContent content, GuideOptions options)
    {
        var themes = new StringBuilder();
        foreach (var guide in content.Guides)
        {
            themes.Append(
                $"""<li><a href="/{Encode(guide.Theme.Key)}">{Encode(guide.Name)}</a> <span class="muted">— {guide.Steps.Count} étapes</span></li>""");
        }

        return Page("Guide de validation d'un thème", options, $"""
            <h1>Guide de validation d'un thème</h1>
            <p>Ce guide vous mène, étape par étape, sur les écrans réels de la version en validation, dans le thème que vous jugez.
            Chaque étape ouvre un écran déjà dans ce thème et dans l'état à regarder, sur grand écran comme à la largeur d'un
            smartphone ; vous y notez vos remarques, que le guide récapitule à la fin.</p>
            <h2>Quel thème validez-vous ?</h2>
            <ul class="themes">{themes}</ul>
            """);
    }

    public static string ThemeWelcome(ThemeGuide guide, GuideOptions options)
    {
        var steps = new StringBuilder();
        foreach (var step in guide.Steps)
        {
            steps.Append(
                $"""<li data-state="{Encode(step.State.Id)}"><a href="{StepHref(guide, step.Number)}">{Encode(step.State.Screen)}</a>{ReviewMark(guide, step, options)} <span class="mark"></span></li>""");
        }

        return Page($"Valider « {guide.Name} »", options, $"""
            <h1>Valider « {Encode(guide.Name)} »</h1>
            <p>Le parcours compte <strong>{guide.Steps.Count} étapes</strong>. Il retient les écrans qui, ensemble, montrent chaque
            élément graphique du thème au moins une fois : un mécanisme commun à plusieurs écrans n'est vu qu'une fois, et chaque
            étape dit ce qu'elle couvre aussi, que vous n'avez pas à ouvrir.</p>
            <p>À chaque étape, regardez l'écran en entier, sur grand écran puis à la largeur d'un smartphone, et jugez la cohérence
            de tous ses éléments, entre eux et avec les écrans déjà vus.</p>
            {Credentials(options)}
            <ol class="steps" data-theme-steps>{steps}</ol>
            <p class="navigation"><a class="button primary" href="{StepHref(guide, 1)}">Commencer</a>
            <a class="button" href="/{Encode(guide.Theme.Key)}/recap">Récapitulatif</a></p>
            """, guide);
    }

    public static string Step(ThemeGuide guide, GuideStep step, GuideOptions options, IReadOnlyDictionary<string, Guid>? landmarks)
    {
        var state = step.State;
        var themeKey = Encode(guide.Theme.Key);
        var sections = new StringBuilder();
        sections.Append($"""<section><h2>À découvrir</h2><p>{Encode(state.Discovers)}</p></section>""");
        if (step.Notes.Count > 0)
            sections.Append($"""<section><h2>Dans ce thème</h2>{List(step.Notes)}</section>""");
        var actions = state.ActionsOrNone.Select(action => action.Instruction).Concat(step.Interactions.Select(InteractionInstruction)).ToList();
        if (actions.Count > 0)
            sections.Append($"""<section><h2>À faire sur l'écran</h2>{List(actions)}</section>""");
        if (step.AlsoCovers.Count > 0)
            sections.Append($"""<section><h2>Couvre aussi</h2><p class="muted">Ces écrans ne montrent rien que le parcours ne montre déjà ; vous n'avez pas à les ouvrir.</p>{List(step.AlsoCovers)}</section>""");

        var previous = step.Number > 1 ? $"""<a class="button" href="{StepHref(guide, step.Number - 1)}">Étape précédente</a>""" : "";
        var next = step.Number < guide.Steps.Count
            ? $"""<a class="button primary" href="{StepHref(guide, step.Number + 1)}" data-seen>Étape suivante</a>"""
            : $"""<a class="button primary" href="/{themeKey}/recap" data-seen>Récapitulatif</a>""";

        return Page($"Étape {step.Number} — {state.Screen}", options, $"""
            <p class="where"><a href="/{themeKey}">« {Encode(guide.Name)} »</a> · étape {step.Number} sur {guide.Steps.Count}</p>
            {Progress(guide, step)}
            <h1>{Encode(state.Screen)}</h1>
            {ReviewMark(guide, step, options)}<p class="review-remark" hidden>À revoir : vous y aviez fait une remarque sur une version précédente.</p>
            {Opening(guide, step, options, landmarks)}
            {sections}
            <section>
              <h2><label for="remark">Votre remarque (facultative)</label></h2>
              <textarea id="remark" rows="5" data-remark="{Encode(state.Id)}" placeholder="Ce qui ne va pas, ou ce qui vous surprend, sur cet écran."></textarea>
              <p class="navigation"><button type="button" class="button" data-erase-remark hidden>Effacer la remarque</button></p>
            </section>
            <p class="navigation">{previous} {next}</p>
            """, guide, step);
    }

    public static string Recap(ThemeGuide guide, GuideOptions options) =>
        Page($"Récapitulatif — « {guide.Name} »", options, $"""
            <p class="where"><a href="/{Encode(guide.Theme.Key)}">« {Encode(guide.Name)} »</a> · récapitulatif</p>
            {Progress(guide, null)}
            <h1>Récapitulatif</h1>
            <p>Copiez ce texte et transmettez-le à l'agent : il porte vos remarques, étape par étape, ou votre validation explicite
            du thème s'il n'y en a aucune.</p>
            <p class="unseen" hidden></p>
            <textarea id="recap" rows="14" readonly></textarea>
            <p class="navigation"><button type="button" class="button primary" data-copy="recap">Copier</button>
            <span class="copied" data-copied="recap" hidden></span></p>
            """, guide);

    /// <summary>
    /// The address of the real screen of a state, in the environment as it runs; null when it cannot show it: a state of the
    /// data without them, of an empty collection with them, or whose landmarks the data loaded miss.
    /// </summary>
    public static string? AddressToOpen(ValidationState state, IReadOnlyDictionary<string, Guid>? landmarks) =>
        (state.Environment == StateEnvironment.Empty) == (landmarks is null)
            ? GuideContent.Resolve(state, landmarks ?? new Dictionary<string, Guid>()).Address
            : null;

    public static string NotFound(GuideOptions options, string what) =>
        Page("Introuvable", options, $"""<h1>Introuvable</h1><p>{Encode(what)}</p><p><a href="/">Retour aux thèmes</a></p>""");

    private static string Opening(ThemeGuide guide, GuideStep step, GuideOptions options, IReadOnlyDictionary<string, Guid>? landmarks)
    {
        var state = step.State;
        if (state.Environment == StateEnvironment.Empty && landmarks is not null)
        {
            return $"""
                <p class="notice">Cette étape montre l'écran d'une collection vide : l'environnement tourne avec les données de
                validation. Relancez-le sans elles, puis revenez à cette étape (vos remarques sont conservées) :</p>
                {Command($"{options.StartCommand} -Empty")}
                """;
        }

        if (state.Environment == StateEnvironment.Data && landmarks is null)
        {
            return $"""
                <p class="notice">Cette étape demande les données de validation : l'environnement tourne sans elles. Relancez-le
                avec elles, puis revenez à cette étape (vos remarques sont conservées) :</p>
                {Command(options.StartCommand)}
                """;
        }

        if (AddressToOpen(state, landmarks) is null)
        {
            return $"""
                <p class="notice">Les données de validation de l'environnement ont été chargées par une version qui ne connaît pas
                cet écran. Relancez l'environnement sans garder ses données, puis revenez à cette étape :</p>
                {Command(options.StartCommand)}
                """;
        }

        // Each button with whether its width was seen on this version, which the script of the guide writes.
        var buttons = string.Join(" ", Windows.Select(window =>
            $"""<span class="window"><a class="button primary" href="/{Encode(guide.Theme.Key)}/{step.Number}/open/{window.Key}" data-window="{window.Key}" data-width="{window.Value.Width}" data-height="{window.Value.Height}" target="bdtheque-{window.Key}">{Encode(window.Value.Label)}</a> <span class="opened" data-opened="{window.Key}"></span></span>"""));
        var signIn = state.SignedIn ? Credentials(options) : "";
        return $"""<p class="open">{buttons}</p>{signIn}""";
    }

    /// <summary>What the user is asked to do for the rules of a step that wait for an interaction.</summary>
    public static string InteractionInstruction(string interaction) => interaction switch
    {
        "hover" => "Sur grand écran, passez le pointeur sur les liens, boutons, entrées de menu et cartes de l'écran : leur survol fait partie de ce que l'étape montre.",
        "keyboard" => "Parcourez l'écran au clavier, avec la touche Tab : la marque de l'élément qui a le focus fait partie de ce que l'étape montre.",
        _ => throw new InvalidDataException($"No instruction for the interaction '{interaction}'."),
    };

    // A step to review after a correction: the files it shows first changed, or the sheet or the script of the theme, which
    // every step shows.
    private static string ReviewMark(ThemeGuide guide, GuideStep step, GuideOptions options) =>
        IsToReview(guide, step, options)
            ? """ <strong class="review">À revoir : ce qu'elle montre a changé depuis la version précédente.</strong>"""
            : "";

    private static bool IsToReview(ThemeGuide guide, GuideStep step, GuideOptions options) =>
        step.Files.Concat(ThemeFiles(guide)).Any(options.ChangedFileSet.Contains);

    private static IEnumerable<string> ThemeFiles(ThemeGuide guide) =>
        new[] { guide.Theme.Stylesheet, guide.Theme.Script }.OfType<string>().Select(file => $"src/Bdtheque.Frontend/wwwroot/{file}");

    private static string Credentials(GuideOptions options) =>
        options.AdminLogin is { } login
            ? $"""<p class="muted">L'administration demande de se connecter une fois : identifiant <code>{Encode(login)}</code>, mot de passe <code>{Encode(options.AdminPassword ?? "")}</code>.</p>"""
            : "";

    // A command the user runs, with its button that copies it: one per page, the notice of a step giving at most one.
    private static string Command(string command) =>
        $"""<div class="command"><pre id="command-1">{Encode(command)}</pre><button type="button" class="button" data-copy="command-1">Copier</button><span class="copied" data-copied="command-1" hidden></span></div>""";

    // The state of the whole path on every step and on the recap, each step a link to it: the user sees what is left to see or
    // to review, and goes to it at once. The script of the guide marks each step from what it keeps.
    private static string Progress(ThemeGuide guide, GuideStep? current)
    {
        var items = new StringBuilder();
        foreach (var step in guide.Steps)
        {
            var mark = step == current ? " aria-current=\"step\"" : "";
            items.Append(
                $"""<li data-state="{Encode(step.State.Id)}"><a href="{StepHref(guide, step.Number)}" title="Étape {step.Number} — {Encode(step.State.Screen)}"{mark}>{step.Number}</a></li>""");
        }

        var recap = current is null ? "" : $"""<a href="/{Encode(guide.Theme.Key)}/recap">Récapitulatif</a>""";
        return $"""
            <nav class="progress" aria-label="Avancement du parcours">
            <ol data-progress>{items}</ol>
            <p class="muted"><span data-progress-count></span> {recap}<br>✓ vue · ½ vue à une seule largeur · ✎ remarque · ! remarque sur une version précédente</p>
            </nav>
            """;
    }

    private static string StepHref(ThemeGuide guide, int number) => $"/{Encode(guide.Theme.Key)}/{number}";

    private static string List(IEnumerable<string> items) =>
        $"<ul>{string.Concat(items.Select(item => $"<li>{Encode(item)}</li>"))}</ul>";

    private static string Encode(string text) => Html.Encode(text);

    private static string Page(string title, GuideOptions options, string body, ThemeGuide? guide = null, GuideStep? step = null)
    {
        // What the script of the guide needs, as data rather than as a script: the policy of the page refuses any inline script.
        // Written as it is, never encoded for HTML: the content of a script is no HTML, its entities are not decoded. The encoder
        // of the serializer escapes <, > and &, so that the data never closes its element.
        // What the user saw on the version before stays seen, for the steps that show nothing changed since.
        var baseCommit = string.IsNullOrEmpty(options.BaseCommit) ? null : options.BaseCommit;
        var data = guide is null
            ? ""
            : JsonSerializer.Serialize(new
            {
                theme = guide.Theme.Key,
                name = guide.Name,
                commit = options.Commit,
                baseCommit,
                step = step?.State.Id,
                steps = guide.Steps.Select(s => new { number = s.Number, state = s.State.Id, screen = s.State.Screen, review = IsToReview(guide, s, options) }),
            });
        return $"""
            <!DOCTYPE html>
            <html lang="fr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{Encode(title)} — guide de validation</title>
            <link rel="stylesheet" href="/guide.css">
            <script src="/guide.js" defer></script>
            </head>
            <body>
            <main>
            {body}
            </main>
            <footer class="muted">Version en validation : <code>{Encode(options.Commit)}</code> · guide servi par l'environnement de validation seul</footer>
            {(data.Length > 0 ? $"""<script type="application/json" id="guide-data">{data}</script>""" : "")}
            </body>
            </html>
            """;
    }
}
