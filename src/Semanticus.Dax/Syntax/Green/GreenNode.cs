using System.Runtime.CompilerServices;
using System.Text;

namespace Semanticus.Dax.Syntax.Green;

[Flags]
internal enum GreenFlags : byte
{
    None = 0,
    Diagnostics = 1 << 0,
    Missing = 1 << 1,
    Skipped = 1 << 2,
    StructuredTrivia = 1 << 3,
    BadToken = 1 << 4,
    RecoveryNode = 1 << 5,
    Unterminated = 1 << 6,
    OwnDiagnostics = 1 << 7,
    Recovery = Missing | Skipped | BadToken | RecoveryNode
}

/// <summary>Positionless, immutable green tree element with precomputed width and aggregate flags.</summary>
internal abstract class GreenNode
{
    private static readonly ConditionalWeakTable<GreenNode, IReadOnlyList<DaxDiagnostic>> DiagnosticTable = new();

    private readonly ushort _kind;

    private protected GreenNode(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics)
    {
        _kind = (ushort)kind;
        if (diagnostics is { Count: > 0 })
            DiagnosticTable.Add(this, diagnostics);
    }

    internal SyntaxKind Kind => (SyntaxKind)_kind;
    internal IReadOnlyList<DaxDiagnostic>? Diagnostics
        => (Flags & GreenFlags.OwnDiagnostics) != 0 && DiagnosticTable.TryGetValue(this, out var list) ? list : null;
    internal int FullWidth { get; private protected set; }
    internal GreenFlags Flags { get; private protected set; }

    internal abstract int SlotCount { get; }
    internal abstract GreenNode? GetSlot(int index);
    internal abstract GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics);

    internal virtual bool IsToken => false;
    internal virtual bool IsTrivia => false;
    internal virtual bool IsList => false;

    internal bool ContainsDiagnostics => (Flags & GreenFlags.Diagnostics) != 0;
    internal bool ContainsMissing => (Flags & GreenFlags.Missing) != 0;
    internal bool ContainsSkipped => (Flags & GreenFlags.Skipped) != 0;
    internal bool ContainsStructuredTrivia => (Flags & GreenFlags.StructuredTrivia) != 0;
    internal bool ContainsBadToken => (Flags & GreenFlags.BadToken) != 0;
    internal bool ContainsRecovery => (Flags & GreenFlags.Recovery) != 0;

    /// <summary>Writes exact source text including all trivia (fast recursive up to depth 64, iterative beyond).</summary>
    internal void WriteTo(StringBuilder builder) => WriteFast(this, builder, 0);

    private static void WriteFast(GreenNode node, StringBuilder builder, int depth)
    {
        if (depth >= 64)
        {
            WriteIterative(node, builder);
            return;
        }

        if (node is GreenToken token)
        {
            var leading = token.LeadingTrivia;
            if (!token.ContainsStructuredTrivia)
            {
                for (var i = 0; i < leading.Count; i++) builder.Append(leading[i].Text);
                builder.Append(token.Text);
                var trailing = token.TrailingTrivia;
                for (var i = 0; i < trailing.Count; i++) builder.Append(trailing[i].Text);
            }
            else
            {
                for (var i = 0; i < leading.Count; i++) WriteTriviaFast(leading[i], builder, depth + 1);
                builder.Append(token.Text);
                var trailing = token.TrailingTrivia;
                for (var i = 0; i < trailing.Count; i++) WriteTriviaFast(trailing[i], builder, depth + 1);
            }
            return;
        }

        if (node is GreenTrivia trivia)
        {
            WriteTriviaFast(trivia, builder, depth);
            return;
        }

        var count = node.SlotCount;
        for (var i = 0; i < count; i++)
        {
            if (node.GetSlot(i) is { } slot)
                WriteFast(slot, builder, depth + 1);
        }
    }

    private static void WriteTriviaFast(GreenTrivia trivia, StringBuilder builder, int depth)
    {
        if (trivia.Structure is { } structure)
            WriteFast(structure, builder, depth + 1);
        else
            builder.Append(trivia.Text);
    }

    private static void WriteIterative(GreenNode root, StringBuilder builder)
    {
        var stack = new Stack<object>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var item = stack.Pop();
            if (item is string text) { builder.Append(text); continue; }

            switch ((GreenNode)item)
            {
                case GreenToken token when !token.ContainsStructuredTrivia:
                    var leading = token.LeadingTrivia;
                    for (var i = 0; i < leading.Count; i++) builder.Append(leading[i].Text);
                    builder.Append(token.Text);
                    var trailing = token.TrailingTrivia;
                    for (var i = 0; i < trailing.Count; i++) builder.Append(trailing[i].Text);
                    break;

                case GreenToken token:
                    for (var i = token.TrailingTrivia.Count - 1; i >= 0; i--) stack.Push(token.TrailingTrivia[i]);
                    stack.Push(token.Text);
                    for (var i = token.LeadingTrivia.Count - 1; i >= 0; i--) stack.Push(token.LeadingTrivia[i]);
                    break;

                case GreenTrivia { Structure: { } structure }:
                    stack.Push(structure);
                    break;

                case GreenTrivia trivia:
                    builder.Append(trivia.Text);
                    break;

                case var node:
                    for (var i = node.SlotCount - 1; i >= 0; i--)
                        if (node.GetSlot(i) is { } slot)
                            stack.Push(slot);
                    break;
            }
        }
    }

    internal string ToFullString()
    {
        if (FullWidth == 0) return string.Empty;
        if (this is GreenToken tok && tok.LeadingTrivia.Count == 0 && tok.TrailingTrivia.Count == 0)
            return tok.Text;
        return string.Create(FullWidth, this, static (span, root) =>
        {
            var offset = 0;
            WriteToSpanFast(root, span, ref offset, 0);
        });
    }

    private static void WriteToSpanFast(GreenNode node, Span<char> destination, ref int offset, int depth)
    {
        if (depth >= 64)
        {
            WriteToSpanIterative(node, destination, ref offset);
            return;
        }

        if (node is GreenToken token)
        {
            if (!token.ContainsStructuredTrivia)
            {
                var text = token.Text;
                if (token.FullWidth == text.Length)
                {
                    CopyString(text, destination, ref offset);
                    return;
                }

                WriteTriviaListToSpan(token.LeadingTrivia, destination, ref offset);
                CopyString(text, destination, ref offset);
                WriteTriviaListToSpan(token.TrailingTrivia, destination, ref offset);
            }
            else
            {
                var leading = token.LeadingTrivia;
                for (var i = 0; i < leading.Count; i++) WriteTriviaToSpanFast(leading[i], destination, ref offset, depth + 1);
                CopyString(token.Text, destination, ref offset);
                var trailing = token.TrailingTrivia;
                for (var i = 0; i < trailing.Count; i++) WriteTriviaToSpanFast(trailing[i], destination, ref offset, depth + 1);
            }
            return;
        }

        if (node is GreenTrivia trivia)
        {
            WriteTriviaToSpanFast(trivia, destination, ref offset, depth);
            return;
        }

        var count = node.SlotCount;
        for (var i = 0; i < count; i++)
        {
            if (node.GetSlot(i) is { } slot)
                WriteToSpanFast(slot, destination, ref offset, depth + 1);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteTriviaListToSpan(IReadOnlyList<GreenTrivia> list, Span<char> destination, ref int offset)
    {
        if (list is GreenTrivia[] arr)
        {
            for (var i = 0; i < arr.Length; i++)
                CopyString(arr[i].Text, destination, ref offset);
            return;
        }
        for (var i = 0; i < list.Count; i++)
            CopyString(list[i].Text, destination, ref offset);
    }

    private static void WriteTriviaToSpanFast(GreenTrivia trivia, Span<char> destination, ref int offset, int depth)
    {
        if (trivia.Structure is { } structure)
            WriteToSpanFast(structure, destination, ref offset, depth + 1);
        else
            CopyString(trivia.Text, destination, ref offset);
    }

    private static void WriteToSpanIterative(GreenNode root, Span<char> destination, ref int offset)
    {
        var stack = new Stack<object>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var item = stack.Pop();
            if (item is string text) { CopyString(text, destination, ref offset); continue; }

            switch ((GreenNode)item)
            {
                case GreenToken token when !token.ContainsStructuredTrivia:
                    var leading = token.LeadingTrivia;
                    for (var i = 0; i < leading.Count; i++) CopyString(leading[i].Text, destination, ref offset);
                    CopyString(token.Text, destination, ref offset);
                    var trailing = token.TrailingTrivia;
                    for (var i = 0; i < trailing.Count; i++) CopyString(trailing[i].Text, destination, ref offset);
                    break;

                case GreenToken token:
                    for (var i = token.TrailingTrivia.Count - 1; i >= 0; i--) stack.Push(token.TrailingTrivia[i]);
                    stack.Push(token.Text);
                    for (var i = token.LeadingTrivia.Count - 1; i >= 0; i--) stack.Push(token.LeadingTrivia[i]);
                    break;

                case GreenTrivia { Structure: { } structure }:
                    stack.Push(structure);
                    break;

                case GreenTrivia trivia:
                    CopyString(trivia.Text, destination, ref offset);
                    break;

                case var node:
                    for (var i = node.SlotCount - 1; i >= 0; i--)
                        if (node.GetSlot(i) is { } slot)
                            stack.Push(slot);
                    break;
            }
        }
    }

    private static void CopyString(string text, Span<char> destination, ref int offset)
    {
        if (text.Length == 0) return;
        text.AsSpan().CopyTo(destination.Slice(offset, text.Length));
        offset += text.Length;
    }

    internal GreenNode? GetFirstTerminal()
    {
        GreenNode? node = this;
        while (node is not null && !node.IsToken)
        {
            GreenNode? next = null;
            for (var i = 0; i < node.SlotCount; i++)
                if (node.GetSlot(i) is { FullWidth: > 0 } child) { next = child; break; }
            node = next;
        }
        return node;
    }

    internal GreenNode? GetLastTerminal()
    {
        GreenNode? node = this;
        while (node is not null && !node.IsToken)
        {
            GreenNode? next = null;
            for (var i = node.SlotCount - 1; i >= 0; i--)
                if (node.GetSlot(i) is { FullWidth: > 0 } child) { next = child; break; }
            node = next;
        }
        return node;
    }

    internal int GetLeadingTriviaWidth() => (GetFirstTerminal() as GreenToken)?.LeadingTriviaWidth ?? 0;
    internal int GetTrailingTriviaWidth() => (GetLastTerminal() as GreenToken)?.TrailingTriviaWidth ?? 0;

    private protected static GreenFlags FlagsFor(IReadOnlyList<DaxDiagnostic>? diagnostics)
        => diagnostics is { Count: > 0 } ? GreenFlags.Diagnostics | GreenFlags.OwnDiagnostics : GreenFlags.None;

    private protected static GreenFlags ChildFlags(GreenNode child)
        => child.Flags & ~GreenFlags.OwnDiagnostics;

    private protected static IReadOnlyList<DaxDiagnostic>? Concat(IReadOnlyList<DaxDiagnostic>? existing, IReadOnlyList<DaxDiagnostic>? additional)
    {
        if (additional is not { Count: > 0 }) return existing;
        if (existing is not { Count: > 0 }) return additional;
        var combined = new DaxDiagnostic[existing.Count + additional.Count];
        for (var i = 0; i < existing.Count; i++) combined[i] = existing[i];
        for (var i = 0; i < additional.Count; i++) combined[existing.Count + i] = additional[i];
        return combined;
    }
}
