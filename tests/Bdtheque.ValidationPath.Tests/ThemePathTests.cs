using System.Reflection;
using System.Text.RegularExpressions;
using Bdtheque.ValidationGuide;
using Microsoft.AspNetCore.Components;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>
/// The path of validation kept in the repository is the one of the screens as they are: computed again whenever a screen,
/// a sheet of the shared styles or a state changes (scripts/Update-ThemeValidationPath.ps1), and every page of the frontend
/// opened by a state of it, or left out with its reason.
/// </summary>
public sealed class ThemePathTests
{
    private static readonly GuideContent Content = GuideContent.Load(Repository.GuideFolder);

    [Fact]
    public void Path_IsComputedFromTheStylesheetsAndTheStatesAsTheyAre()
    {
        var toCover = Selection.RulesToCover(CssInventory.SharedRules(Repository.Root), Content.Catalog);

        Assert.True(
            Selection.Fingerprint(toCover, Content.Catalog) == Content.Path.Fingerprint,
            "The stylesheets of the screens or the states of the guide changed since the path of validation of a theme was computed: "
            + "run pwsh ./scripts/Update-ThemeValidationPath.ps1 and commit src/Bdtheque.ValidationGuide/Path/theme-path.json.");
    }

    [Fact]
    public void Path_ShowsEveryRuleOfTheSharedSheets()
    {
        // A rule no state shows is given a state, or its sheet is left out with its reason (Path/states.json).
        Assert.Empty(Content.Path.Uncovered);
        Assert.Equal(Content.Path.RuleCount, Content.Path.Steps.Sum(step => step.NewRules));
    }

    [Fact]
    public void Path_OpensTheScreensOfTheIdentityFirst_AndTheEmptyCollectionLast()
    {
        var states = Content.Path.Steps.Select(step => Content.State(step.State)!).ToList();
        var identity = states.TakeWhile(state => state.Identity && state.Environment == StateEnvironment.Data).Count();

        Assert.Equal(Content.Catalog.States.Count(state => state.Identity && state.Environment == StateEnvironment.Data), identity);
        Assert.Equal(states.OrderBy(state => state.Environment == StateEnvironment.Empty), states);
    }

    [Fact]
    public void EveryPageOfTheFrontend_IsOpenedByAState_OrLeftOutWithItsReason()
    {
        var routes = typeof(Bdtheque.Frontend.Navigation.AppPaths).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .Distinct()
            .ToList();
        var excluded = Content.Catalog.ExcludedRoutes.Select(route => route.Route).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var paths = Content.Catalog.States.Select(state => state.Address.Split('?')[0]).ToList();

        var unopened = routes.Where(route => !excluded.Contains(route) && !paths.Any(path => Matches(route, path))).ToList();

        Assert.Empty(unopened);
        // A route left out that no page has any more is taken out of the catalogue.
        Assert.All(excluded, route => Assert.Contains(route, routes, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void EveryOfferedTheme_HasItsGuide_WithEveryStepOfThePath_AndItsName()
    {
        Assert.NotEmpty(Content.Guides);
        foreach (var guide in Content.Guides)
        {
            Assert.Equal(Content.Path.Steps.Select(step => step.State), guide.Steps.Take(Content.Path.Steps.Count).Select(step => step.State.Id));
            Assert.NotEqual(guide.Theme.Key, guide.Name);
        }
    }

    // A route template matches the path of a state, its parameters standing for one segment each, as the landmarks do.
    private static bool Matches(string route, string path)
    {
        var pattern = "^" + string.Join("/", route.Split('/').Select(segment =>
            segment.StartsWith('{') ? "[^/]+" : Regex.Escape(segment))) + "$";
        return Regex.IsMatch(path, pattern, RegexOptions.IgnoreCase);
    }
}
