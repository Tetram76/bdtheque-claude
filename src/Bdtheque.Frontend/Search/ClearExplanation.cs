namespace Bdtheque.Frontend.Search;

/// <summary>
/// A part of a sentence of the explanation: words, the value a variable condition asks at each replay, a data by its path, in bold
/// as in the plan, or the conjunction that begins a line after the first of its group.
/// </summary>
public sealed record ClearPart(string Text, bool IsAsked = false, bool IsData = false, bool IsJoin = false);

/// <summary>A line of the explanation: its sentence, then, set in under it, the lines of the conditions it heads.</summary>
public sealed record ClearLine(IReadOnlyList<ClearPart> Sentence, IReadOnlyList<ClearLine> Lines);

/// <summary>The explanation in plain words of criteria: its lead (« Cette recherche retient les albums : »), then its lines.</summary>
public sealed record ClearExplanation(string Lead, IReadOnlyList<ClearLine> Lines);
