using System.Numerics;
using System.Runtime.CompilerServices;

namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// Per-parse, zero-retention structural deduplication cache for diagnostic-free immutable green nodes and small lists.
/// Uses a deterministic structural hash (independent of process-randomized object hash codes) and bitmask clearing in
/// <c>Parser.Dispose()</c> so behavior is identical across runs and zero references are retained across parses.
/// </summary>
internal sealed class GreenNodeCache
{
    private const int CacheSize = 256;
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
    private ulong _dirty0;
    private ulong _dirty1;
    private ulong _dirty2;
    private ulong _dirty3;

    internal GreenSyntaxNode GetOrAdd(SyntaxKind kind, GreenNode? s0)
    {
        if (s0 is { ContainsDiagnostics: true })
            return GreenSyntaxNode.Create(kind, s0);

        var hash = (((int)kind * 397) ^ NodeHash(s0)) * 397 ^ 1;
        var slot = (hash ^ (hash >> 8)) & CacheMask;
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

        var hash = (((int)kind * 397) ^ NodeHash(s0)) * 397 ^ NodeHash(s1);
        var slot = (hash ^ (hash >> 8)) & CacheMask;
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

        var hash = (((((int)kind * 397) ^ NodeHash(s0)) * 397) ^ NodeHash(s1)) * 397 ^ NodeHash(s2);
        var slot = (hash ^ (hash >> 8)) & CacheMask;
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

        var hash = (11 * 397) ^ NodeHash(s0);
        var slot = (hash ^ (hash >> 8)) & CacheMask;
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

        var hash = ((((13 * 397) ^ NodeHash(s0)) * 397) ^ NodeHash(s1)) * 397 ^ NodeHash(s2);
        var slot = (hash ^ (hash >> 8)) & CacheMask;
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
        ClearMask(ref _dirty0, 0);
        ClearMask(ref _dirty1, 64);
        ClearMask(ref _dirty2, 128);
        ClearMask(ref _dirty3, 192);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ClearMask(ref ulong mask, int offset)
    {
        var m = mask;
        while (m != 0)
        {
            var bit = BitOperations.TrailingZeroCount(m);
            _entries[offset + bit] = default;
            m &= m - 1;
        }
        mask = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MarkDirty(int slot)
    {
        var bit = 1UL << (slot & 63);
        switch (slot >> 6)
        {
            case 0: _dirty0 |= bit; break;
            case 1: _dirty1 |= bit; break;
            case 2: _dirty2 |= bit; break;
            default: _dirty3 |= bit; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int NodeHash(GreenNode? node)
    {
        if (node is null) return 0;
        var h = ((int)node.Kind * 31) ^ node.FullWidth;
        if (node is GreenToken tok)
        {
            var text = tok.Text;
            var len = text.Length;
            h = (h * 31) ^ len;
            if (len > 0) h = (h * 31) ^ text[0] ^ (text[len - 1] << 7);
        }
        else
        {
            h = (h * 31) ^ node.SlotCount;
        }
        return h;
    }
}
