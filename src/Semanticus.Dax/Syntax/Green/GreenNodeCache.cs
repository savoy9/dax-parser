using System.Numerics;
using System.Runtime.CompilerServices;

namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// Per-parse, zero-retention structural deduplication cache for diagnostic-free immutable green nodes and small lists.
/// Owned by a pooled <see cref="Parsing.Parser"/> instance and cleared via bitmasks in <c>Parser.Dispose()</c>
/// so zero references are retained across parses.
/// </summary>
internal sealed class GreenNodeCache
{
    private const int CacheSize = 128;
    private const int CacheMask = CacheSize - 1;

    private struct Entry
    {
        internal GreenNode? S0;
        internal GreenNode? S1;
        internal GreenNode? S2;
        internal GreenSyntaxNode? Node;
        internal SyntaxKind Kind;
        internal byte Arity; // 1, 2, 3 for nodes; 11, 13 for lists of 1 or 3 slots
    }

    private readonly Entry[] _entries = new Entry[CacheSize];
    private ulong _dirtyLo;
    private ulong _dirtyHi;

    internal GreenSyntaxNode GetOrAdd(SyntaxKind kind, GreenNode? s0)
    {
        if (s0 is { ContainsDiagnostics: true })
            return GreenSyntaxNode.Create(kind, s0);

        var hash = ((int)kind * 397) ^ RuntimeHelpers.GetHashCode(s0);
        var slot = (hash ^ (hash >> 7)) & CacheMask;
        ref var entry = ref _entries[slot];
        if (entry.Node is { } cached &&
            entry.Arity == 1 &&
            entry.Kind == kind &&
            ReferenceEquals(entry.S0, s0))
        {
            return cached;
        }

        var created = GreenSyntaxNode.Create(kind, s0);
        entry.S0 = s0;
        entry.S1 = null;
        entry.S2 = null;
        entry.Node = created;
        entry.Kind = kind;
        entry.Arity = 1;
        MarkDirty(slot);
        return created;
    }

    internal GreenSyntaxNode GetOrAdd(SyntaxKind kind, GreenNode? s0, GreenNode? s1)
    {
        if ((s0 is { ContainsDiagnostics: true }) || (s1 is { ContainsDiagnostics: true }))
            return GreenSyntaxNode.Create(kind, s0, s1);

        var hash = ((int)kind * 397) ^ RuntimeHelpers.GetHashCode(s0);
        hash = (hash * 397) ^ RuntimeHelpers.GetHashCode(s1);
        var slot = (hash ^ (hash >> 7)) & CacheMask;
        ref var entry = ref _entries[slot];
        if (entry.Node is { } cached &&
            entry.Arity == 2 &&
            entry.Kind == kind &&
            ReferenceEquals(entry.S0, s0) &&
            ReferenceEquals(entry.S1, s1))
        {
            return cached;
        }

        var created = GreenSyntaxNode.Create(kind, s0, s1);
        entry.S0 = s0;
        entry.S1 = s1;
        entry.S2 = null;
        entry.Node = created;
        entry.Kind = kind;
        entry.Arity = 2;
        MarkDirty(slot);
        return created;
    }

    internal GreenSyntaxNode GetOrAdd(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2)
    {
        if ((s0 is { ContainsDiagnostics: true }) ||
            (s1 is { ContainsDiagnostics: true }) ||
            (s2 is { ContainsDiagnostics: true }))
        {
            return GreenSyntaxNode.Create(kind, s0, s1, s2);
        }

        var hash = ((int)kind * 397) ^ RuntimeHelpers.GetHashCode(s0);
        hash = (hash * 397) ^ RuntimeHelpers.GetHashCode(s1);
        hash = (hash * 397) ^ RuntimeHelpers.GetHashCode(s2);
        var slot = (hash ^ (hash >> 7)) & CacheMask;
        ref var entry = ref _entries[slot];
        if (entry.Node is { } cached &&
            entry.Arity == 3 &&
            entry.Kind == kind &&
            ReferenceEquals(entry.S0, s0) &&
            ReferenceEquals(entry.S1, s1) &&
            ReferenceEquals(entry.S2, s2))
        {
            return cached;
        }

        var created = GreenSyntaxNode.Create(kind, s0, s1, s2);
        entry.S0 = s0;
        entry.S1 = s1;
        entry.S2 = s2;
        entry.Node = created;
        entry.Kind = kind;
        entry.Arity = 3;
        MarkDirty(slot);
        return created;
    }

    internal GreenSyntaxList GetOrAddList(GreenNode? s0)
    {
        if (s0 is { ContainsDiagnostics: true })
            return GreenSyntaxList.Create(s0);

        var hash = 11 * 397 ^ RuntimeHelpers.GetHashCode(s0);
        var slot = (hash ^ (hash >> 7)) & CacheMask;
        ref var entry = ref _entries[slot];
        if (entry.Node is GreenSyntaxList cached &&
            entry.Arity == 11 &&
            ReferenceEquals(entry.S0, s0))
        {
            return cached;
        }

        var created = GreenSyntaxList.Create(s0);
        entry.S0 = s0;
        entry.S1 = null;
        entry.S2 = null;
        entry.Node = created;
        entry.Kind = SyntaxKind.None;
        entry.Arity = 11;
        MarkDirty(slot);
        return created;
    }

    internal GreenSyntaxList GetOrAddList(GreenNode? s0, GreenNode? s1, GreenNode? s2)
    {
        if ((s0 is { ContainsDiagnostics: true }) ||
            (s1 is { ContainsDiagnostics: true }) ||
            (s2 is { ContainsDiagnostics: true }))
        {
            return GreenSyntaxList.Create(s0, s1, s2);
        }

        var hash = 13 * 397 ^ RuntimeHelpers.GetHashCode(s0);
        hash = (hash * 397) ^ RuntimeHelpers.GetHashCode(s1);
        hash = (hash * 397) ^ RuntimeHelpers.GetHashCode(s2);
        var slot = (hash ^ (hash >> 7)) & CacheMask;
        ref var entry = ref _entries[slot];
        if (entry.Node is GreenSyntaxList cached &&
            entry.Arity == 13 &&
            ReferenceEquals(entry.S0, s0) &&
            ReferenceEquals(entry.S1, s1) &&
            ReferenceEquals(entry.S2, s2))
        {
            return cached;
        }

        var created = GreenSyntaxList.Create(s0, s1, s2);
        entry.S0 = s0;
        entry.S1 = s1;
        entry.S2 = s2;
        entry.Node = created;
        entry.Kind = SyntaxKind.None;
        entry.Arity = 13;
        MarkDirty(slot);
        return created;
    }

    internal void Clear()
    {
        var lo = _dirtyLo;
        while (lo != 0)
        {
            var bit = BitOperations.TrailingZeroCount(lo);
            _entries[bit] = default;
            lo &= lo - 1;
        }
        _dirtyLo = 0;

        var hi = _dirtyHi;
        while (hi != 0)
        {
            var bit = BitOperations.TrailingZeroCount(hi);
            _entries[bit + 64] = default;
            hi &= hi - 1;
        }
        _dirtyHi = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MarkDirty(int slot)
    {
        if (slot < 64) _dirtyLo |= 1UL << slot;
        else _dirtyHi |= 1UL << (slot - 64);
    }
}
