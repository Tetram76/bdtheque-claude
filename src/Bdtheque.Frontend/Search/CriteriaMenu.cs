using System.Globalization;
using System.Text;
using Bdtheque.Contracts.Enums;
using Bdtheque.Contracts.Search;

namespace Bdtheque.Frontend.Search;

/// <summary>How the menu names a data and a link of an entity, as the screen names them (<see cref="CriteriaTexts"/>).</summary>
public sealed record MenuNames(Func<EntityKind, SearchFieldDescription, string> Field, Func<EntityKind, SearchLinkDescription, string> Link);

/// <summary>What the menu offers at a step: the data of the record reached, its linked records, then its linked lists.</summary>
public sealed record MenuStep(
    SearchEntityDescription Entity, IReadOnlyList<SearchFieldDescription> Fields, IReadOnlyList<SearchLinkDescription> Records,
    IReadOnlyList<SearchLinkDescription> Lists);

/// <summary>
/// A data, or a link, chosen in the menu, at the end of the links followed from the record of the group of the condition (its
/// route, links to several records included, which only the search goes through).
/// </summary>
public sealed record MenuChoice(IReadOnlyList<SearchLinkDescription> Route, SearchFieldDescription? Field, SearchLinkDescription? Link)
{
    /// <summary>
    /// The condition the choice makes, on the record reached after the last link to several records of the route, by the links
    /// to a single record that follow it (its path): on the data chosen, its first comparison; on the link chosen, its first test,
    /// or a block of the list.
    /// </summary>
    public CriteriaCondition Condition(SearchSchema schema)
    {
        CriteriaCondition condition = Field is { } field ? CriteriaRule.On(field) : CriteriaLink.On(Link!, schema);
        condition.Path.AddRange(Route.Skip(LastList() + 1));
        return condition;
    }

    /// <summary>
    /// <paramref name="condition"/> within a block of each link to several records of the route, the outermost first, each
    /// block led by the links to a single record before it (« ont au moins une édition qui remplit toutes les conditions suivantes :
    /// Éditeur › Nom… »); the condition itself without any.
    /// </summary>
    public CriteriaNode Wrapped(CriteriaCondition condition, SearchSchema schema)
    {
        CriteriaNode inner = condition;
        var end = LastList();
        while (end >= 0)
        {
            var start = LastList(end - 1);
            var block = CriteriaLink.On(Route[end], schema);
            block.Path.AddRange(Route.Skip(start + 1).Take(end - start - 1));
            block.EnsureConditions().Children.Add(inner);
            inner = block;
            end = start;
        }

        return inner;
    }

    // The index of the last link to several records of the route up to before, -1 without any.
    private int LastList(int? before = null)
    {
        for (var index = before ?? Route.Count - 1; index >= 0; index--)
        {
            if (Route[index].IsMultiple)
                return index;
        }

        return -1;
    }
}

/// <summary>
/// The menu of the data of a condition (visuel/recherche-avancee/recherche-avancee.md, decision of the user, #768), from the record
/// of its group (<paramref name="Scope"/>): at each step, the data of the record reached (the record itself first where it is
/// <paramref name="Designates"/>d, at the record of the group), its linked records, where one goes down step by step, and its
/// linked lists, whose choice makes a block; and the search of a data at any depth, each result with its path. The record of the
/// group is reached <paramref name="Through"/> the link of its linked list, if any, which the menu never offers to go back by.
/// </summary>
public sealed record CriteriaMenu(SearchSchema Schema, SearchEntityDescription Scope, bool Designates, MenuNames Names, SearchLinkDescription? Through = null)
{
    /// <summary>The most results the search presents, the shortest paths first: a query narrows them.</summary>
    public const int MostResults = 50;

    // The most paths the search looks at: the paths the rule of the search allows grow about threefold at each step (constaté on
    // the schema of the API: 262 paths of four links from an album, 2564 of six), and a query that matches nothing would otherwise
    // look at them all, some millions.
    private const int MostPaths = 5000;

    /// <summary>What the menu offers after <paramref name="position"/>, links to a single record from the record of the group.</summary>
    public MenuStep At(IReadOnlyList<SearchLinkDescription> position)
    {
        var entity = EntityAt(position);
        var links = Onward(entity, position.Count == 0 ? Through : position[^1]).ToList();
        return new MenuStep(
            entity, [.. CriteriaFields.Of(entity, Designates && position.Count == 0)], [.. links.Where(l => !l.IsMultiple)],
            [.. links.Where(l => l.IsMultiple)]);
    }

    /// <summary>
    /// The links a record of <paramref name="entity"/> offers once reached <paramref name="through"/> a link (decision of the user,
    /// visuel/recherche-avancee/recherche-avancee.md): never a linked record leading back to the record left, the reverse of that link to
    /// a single record, nor one the link says is never set on the records it reaches; all of them from the record of the search.
    /// </summary>
    public static IEnumerable<SearchLinkDescription> Onward(SearchEntityDescription entity, SearchLinkDescription? through) =>
        through is null
            ? entity.Links
            : entity.Links.Where(l => l.IsMultiple || (l.Key != through.Reverse && through.Unset?.Contains(l.Key) != true));

    /// <summary>The entity of the record reached after <paramref name="route"/>.</summary>
    public SearchEntityDescription EntityAt(IReadOnlyList<SearchLinkDescription> route) =>
        route.Count == 0 ? Scope : CriteriaGroup.Describe(Schema, route[^1].Target);

    /// <summary>
    /// Whether a link is chosen itself, as a data: a list, a block; a linked record, what its condition tests, if anything (its
    /// records designated, or whether it is set). A linked record with nothing to test (the edition of a visual) is only gone through.
    /// </summary>
    public static bool Choosable(SearchLinkDescription link) => link.IsMultiple || CriteriaLink.Tests(link).Count > 0;

    /// <summary>
    /// The data and the links whose name holds <paramref name="query"/>, case and accents ignored, at any depth, through links to a
    /// single record as to several: the shortest paths first, never the same link twice in the same direction, never straight back
    /// by the reverse of a link to several records (the album of an edition of the album), whose results only say again shorter
    /// ones (decision of the user, #768), and only through the links each record offers (<see cref="Onward"/>).
    /// </summary>
    public IReadOnlyList<MenuChoice> Search(string query)
    {
        var wanted = Folded(query);
        if (wanted.Length == 0)
            return [];

        var found = new List<MenuChoice>();
        Walk(Schema, Scope, Through, (entity, route) =>
        {
            var designates = route.Count == 0 ? Designates : route[^1].IsMultiple;
            found.AddRange(CriteriaFields.Of(entity, designates)
                .Where(field => Folded(Names.Field(entity.Entity, field)).Contains(wanted, StringComparison.Ordinal))
                .Select(field => new MenuChoice(route, field, null)));
            found.AddRange(Onward(entity, route.Count == 0 ? Through : route[^1])
                .Where(link => Choosable(link) && Folded(Names.Link(entity.Entity, link)).Contains(wanted, StringComparison.Ordinal))
                .Select(link => new MenuChoice(route, null, link)));
            return found.Count < MostResults;
        }, _ => true);
        return [.. found.Take(MostResults)];
    }

    /// <summary>What the menu of the other data offers after <paramref name="position"/>: the data <paramref name="operand"/> may be compared to there, then the linked records that lead to some.</summary>
    public static MenuStep ComparedAt(CriteriaOperand operand, IReadOnlyList<SearchLinkDescription> position) =>
        new(operand.EntityAlong(position), [.. operand.FieldsAlong(position)], [.. operand.LinksAlong(position)], []);

    /// <summary>
    /// The other data <paramref name="operand"/> may be compared to whose name holds <paramref name="query"/>, at any depth through links
    /// to a single record, the shortest paths first (visuel/recherche-avancee/recherche-avancee.md, comparison to another data).
    /// </summary>
    public static IReadOnlyList<MenuChoice> Compared(CriteriaOperand operand, string query, MenuNames names)
    {
        var wanted = Folded(query);
        if (wanted.Length == 0)
            return [];

        var found = new List<MenuChoice>();
        Walk(operand.Schema, operand.Origin, operand.Through, (entity, route) =>
        {
            found.AddRange(operand.FieldsAlong(route)
                .Where(field => Folded(names.Field(entity.Entity, field)).Contains(wanted, StringComparison.Ordinal))
                .Select(field => new MenuChoice(route, field, null)));
            return found.Count < MostResults;
        }, link => !link.IsMultiple);
        return [.. found.Take(MostResults)];
    }

    // The paths from a record reached through a link, or none, breadth first: each step one link more, the shortest paths visited
    // first, until visit has enough or the paths looked at reach their bound.
    private static void Walk(
        SearchSchema schema, SearchEntityDescription from, SearchLinkDescription? through,
        Func<SearchEntityDescription, IReadOnlyList<SearchLinkDescription>, bool> visit, Func<SearchLinkDescription, bool> follows)
    {
        var paths = new Queue<Path>([new Path(from, [], [], through)]);
        var looked = 0;
        while (looked++ < MostPaths && paths.TryDequeue(out var path))
        {
            if (!visit(path.Entity, path.Route))
                return;

            foreach (var link in Onward(path.Entity, path.Through).Where(follows))
            {
                if (path.Followed.Contains((path.Entity.Entity, link.Key)) || (path.Through is { IsMultiple: true } list && link.Key == list.Reverse))
                    continue;
                paths.Enqueue(new Path(
                    CriteriaGroup.Describe(schema, link.Target), [.. path.Route, link], [.. path.Followed, (path.Entity.Entity, link.Key)], link));
            }
        }
    }

    // A path of the search: the record reached, the links followed and from which entity, and the link it was reached through.
    private sealed record Path(
        SearchEntityDescription Entity, IReadOnlyList<SearchLinkDescription> Route, IReadOnlyList<(EntityKind From, string Link)> Followed,
        SearchLinkDescription? Through);

    // A name as the search compares it: case and accents ignored, as the search of a list does.
    private static string Folded(string text)
    {
        var decomposed = text.Trim().ToLower(CultureInfo.InvariantCulture).Normalize(NormalizationForm.FormD);
        return new string([.. decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]);
    }
}
