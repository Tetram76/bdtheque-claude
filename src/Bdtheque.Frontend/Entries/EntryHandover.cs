namespace Bdtheque.Frontend.Entries;

/// <summary>
/// The state a form leaves behind when one of its actions leads to an address that renders the form anew (the panel of a saved
/// search, whose criteria the screen under it presents again, after its reload or when the criteria entered are taken again):
/// handed over, within the circuit, to the form that takes its place, which goes on from it, offering again under each datum what
/// the user had entered (visuel/saisie-album/contenu.md, #329).
/// </summary>
/// <remarks>
/// Scoped to the circuit, which the navigation keeps: the form rendered anew finds there what the one it replaces kept, and
/// takes it once. The prerendering of the address, a request of its own, finds nothing.
/// </remarks>
public sealed class EntryHandover
{
    private readonly Dictionary<(Type State, Guid Record), object> _left = [];

    /// <summary>Keeps what the form of <paramref name="record"/> left behind, for the form rendered anew.</summary>
    public void Keep<TState>(Guid record, TState state) where TState : class =>
        _left[(typeof(TState), record)] = state;

    /// <summary>What the form of <paramref name="record"/> left behind, taken once; <c>null</c> for nothing.</summary>
    public TState? Take<TState>(Guid record) where TState : class =>
        _left.Remove((typeof(TState), record), out var state) ? (TState)state : null;
}
