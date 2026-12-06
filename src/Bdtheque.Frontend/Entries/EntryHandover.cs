namespace Bdtheque.Frontend.Entries;

/// <summary>
/// The entry a form leaves behind when its reload, after the record was modified meanwhile, leads to an address that renders
/// the form anew (the panel of a saved search, whose criteria the screen under it presents again): handed over, within the
/// circuit, to the form that takes its place, which offers it again under each datum (visuel/saisie-album/contenu.md, #329).
/// </summary>
/// <remarks>
/// Scoped to the circuit, which the navigation keeps: the form rendered anew finds there what the one it replaces kept, and
/// takes it once. The prerendering of the address, a request of its own, finds nothing.
/// </remarks>
public sealed class EntryHandover
{
    private readonly Dictionary<(Type Entry, Guid Record), object> _left = [];

    /// <summary>Keeps what the form of <paramref name="record"/> left behind, for the form rendered anew.</summary>
    public void Keep<TEntry>(Guid record, (TEntry Read, TEntry Entry) abandoned) where TEntry : class =>
        _left[(typeof(TEntry), record)] = abandoned;

    /// <summary>What the form of <paramref name="record"/> left behind, taken once; <c>null</c> for nothing.</summary>
    public (TEntry Read, TEntry Entry)? Take<TEntry>(Guid record) where TEntry : class =>
        _left.Remove((typeof(TEntry), record), out var abandoned) ? ((TEntry Read, TEntry Entry))abandoned : null;
}
