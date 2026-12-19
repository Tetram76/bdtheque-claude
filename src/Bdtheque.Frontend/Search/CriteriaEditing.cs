using Bdtheque.Contracts.Search;

namespace Bdtheque.Frontend.Search;

/// <summary>
/// What the conditions of a group are on: an entity, and whether the record itself is designated there, at the level of the entity
/// searched and in the conditions on the records of a link to several, a record at the end of a link to a single one being
/// designated by its link (visuel/recherche-avancee/recherche-avancee.md); and the link of the linked list it is reached
/// <paramref name="Through"/>, which its menu never offers to go back by.
/// </summary>
public sealed record CriteriaScope(SearchEntityDescription Entity, bool Designates, SearchLinkDescription? Through = null)
{
    /// <summary>The data of the entity a condition of the group compares.</summary>
    public IEnumerable<SearchFieldDescription> Fields => CriteriaFields.Of(Entity, Designates);

    /// <summary>The data a condition added starts on: the first of the entity, the record itself being chosen rather than imposed.</summary>
    public SearchFieldDescription First => Fields.First(f => f.Type != SearchDataType.Record);
}

/// <summary>
/// The panel of a condition (visuel/recherche-avancee/recherche-avancee.md, decision of the user, #768): every setting of the
/// condition is made on a copy of it, which takes its place in its group once validated, the criteria left as they are until then;
/// a condition added takes its place at the end of its group. Its data is chosen in the menu, step by step from the record of its
/// group, or found at any depth, a data reached through a linked list making a block of that list.
/// </summary>
public sealed class CriteriaEditing(SearchSchema schema, CriteriaGroup group, CriteriaScope scope, CriteriaCondition? original)
{
    public SearchSchema Schema => schema;

    /// <summary>The group the condition is, or is added, in.</summary>
    public CriteriaGroup Group => group;

    public CriteriaScope Scope => scope;

    /// <summary>The condition edited; <c>null</c> for one added, which has no line yet but the one of its panel.</summary>
    public CriteriaCondition? Original => original;

    /// <summary>The condition as the panel sets it; <c>null</c> until a data is chosen for a condition added.</summary>
    public CriteriaCondition? Draft { get; private set; } = original?.Copy();

    /// <summary>The data chosen in the menu, which the draft is on; <c>null</c> while it is that of the condition edited.</summary>
    public MenuChoice? Choice { get; private set; }

    /// <summary>The links followed in the menu from the record of the group, each to a single record.</summary>
    public List<SearchLinkDescription> Position { get; } = [];

    /// <summary>What the menu searches at any depth; empty for the steps.</summary>
    public string Query { get; set; } = "";

    /// <summary>The links followed in the menu of the other data, from the record of the data compared.</summary>
    public List<SearchLinkDescription> OtherPosition { get; } = [];

    /// <summary>What the menu of the other data searches.</summary>
    public string OtherQuery { get; set; } = "";

    /// <summary>The menu of the data, from the record of the group.</summary>
    public CriteriaMenu Menu(MenuNames names) => new(schema, scope.Entity, scope.Designates, names, scope.Through);

    /// <summary>The link the record of the data of the draft is reached through: the last of its route, or that of the group.</summary>
    public SearchLinkDescription? LeafThrough => Route.Count > 0 ? Route[^1] : scope.Through;

    /// <summary>
    /// The record the draft is on before its path: that of the group, or, for a data chosen through linked lists, the record of the
    /// last of them, whose block the draft is in.
    /// </summary>
    public SearchEntityDescription Base =>
        Choice?.Route.LastOrDefault(l => l.IsMultiple) is { } list ? CriteriaGroup.Describe(schema, list.Target) : scope.Entity;

    /// <summary>The record the draft is on, at the end of its path: that of its data.</summary>
    public SearchEntityDescription Leaf => Draft is { Path.Count: > 0 } draft ? CriteriaGroup.Describe(schema, draft.Path[^1].Target) : Base;

    /// <summary>
    /// The links from the record of the group to the data of the draft: through the linked lists of a data chosen so, then its
    /// path; the field of the panel names it by them.
    /// </summary>
    public IReadOnlyList<SearchLinkDescription> Route => Choice?.Route ?? Draft?.Path ?? [];

    /// <summary>
    /// The data chosen in the menu: a condition of its own, on its first comparison or test, the settings of the draft dropped, a
    /// data of one type meaning nothing to another; the same data as the draft's keeps them. The menu starts again from the record
    /// of the group.
    /// </summary>
    public void Choose(MenuChoice choice)
    {
        Position.Clear();
        Query = "";
        if (Draft is not null && Same(choice))
            return;

        Choice = choice;
        Draft = choice.Condition(schema);
        OtherPosition.Clear();
        OtherQuery = "";
    }

    /// <summary>
    /// Validates the panel: the draft, within the blocks of the linked lists it was chosen through, takes the place of the condition
    /// edited in its group, or that of a condition added at its end; <c>null</c>, nothing changed, while no data is chosen.
    /// </summary>
    public CriteriaNode? Apply()
    {
        if (Draft is not { } draft)
            return null;

        var node = Choice is { } choice ? choice.Wrapped(draft, schema) : draft;
        if (original is null)
            group.Children.Add(node);
        else
            group.Children[group.Children.IndexOf(original)] = node;
        return node;
    }

    // Whether the data chosen is that of the draft, at the same place: its route and its data or its link.
    private bool Same(MenuChoice choice)
    {
        var (field, link) = Draft switch
        {
            CriteriaRule rule => (rule.Field.Key, (string?)null),
            CriteriaLink condition => (null, condition.Link.Key),
            _ => (null, null),
        };
        return choice.Field?.Key == field && choice.Link?.Key == link
            && choice.Route.Select(l => l.Key).SequenceEqual(Route.Select(l => l.Key));
    }
}
