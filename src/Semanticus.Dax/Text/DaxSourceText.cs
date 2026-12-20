using Semanticus.Dax.Lexing;

namespace Semanticus.Dax.Text;

/// <summary>Zero-based UTF-16 line and character position in a <see cref="DaxSourceText"/>.</summary>
public readonly struct LinePosition : IEquatable<LinePosition>
{
    public LinePosition(int line, int character)
    {
        if (line < 0) throw new ArgumentOutOfRangeException(nameof(line));
        if (character < 0) throw new ArgumentOutOfRangeException(nameof(character));
        Line = line;
        Character = character;
    }

    public int Line { get; }
    public int Character { get; }

    public bool Equals(LinePosition other) => Line == other.Line && Character == other.Character;
    public override bool Equals(object? obj) => obj is LinePosition other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Line, Character);
    public static bool operator ==(LinePosition a, LinePosition b) => a.Equals(b);
    public static bool operator !=(LinePosition a, LinePosition b) => !a.Equals(b);
    public override string ToString() => $"{Line}:{Character}";
}

/// <summary>A half-open range of <see cref="LinePosition"/> endpoints.</summary>
public readonly struct LinePositionSpan : IEquatable<LinePositionSpan>
{
    public LinePositionSpan(LinePosition start, LinePosition end)
    {
        Start = start;
        End = end;
    }

    public LinePosition Start { get; }
    public LinePosition End { get; }

    public bool Equals(LinePositionSpan other) => Start == other.Start && End == other.End;
    public override bool Equals(object? obj) => obj is LinePositionSpan other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Start, End);
    public static bool operator ==(LinePositionSpan a, LinePositionSpan b) => a.Equals(b);
    public static bool operator !=(LinePositionSpan a, LinePositionSpan b) => !a.Equals(b);
    public override string ToString() => $"{Start}-{End}";
}

/// <summary>An immutable span replacement describing a single edit to a <see cref="DaxSourceText"/>.</summary>
public readonly struct TextChange : IEquatable<TextChange>
{
    public TextChange(TextSpan span, string newText)
    {
        Span = span;
        NewText = newText ?? throw new ArgumentNullException(nameof(newText));
    }

    public TextSpan Span { get; }
    public string NewText { get; }

    public bool Equals(TextChange other) => Span == other.Span && string.Equals(NewText, other.NewText, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is TextChange other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Span, StringComparer.Ordinal.GetHashCode(NewText));
    public static bool operator ==(TextChange a, TextChange b) => a.Equals(b);
    public static bool operator !=(TextChange a, TextChange b) => !a.Equals(b);
    public override string ToString() => $"{Span} -> \"{NewText}\"";
}

/// <summary>
/// Immutable UTF-16 source buffer consumed by the lexer and parser.
/// </summary>
public sealed class DaxSourceText
{
    private readonly string _text;
    private int[]? _lineStarts;

    private DaxSourceText(string text, string? path)
    {
        _text = text;
        Path = path;
    }

    public static DaxSourceText From(string text, string? path = null)
        => new(text ?? throw new ArgumentNullException(nameof(text)), path);

    public int Length => _text.Length;
    public string? Path { get; }

    public char this[int position] => _text[position];

    /// <summary>The whole source buffer.</summary>
    public string Text => _text;

    /// <summary>Number of logical lines (1-based count; always at least 1).</summary>
    public int LineCount => GetLineStarts().Length;

    /// <summary>Zero-based line and column for a UTF-16 offset in <c>[0, Length]</c>.</summary>
    public LinePosition GetLinePosition(int position)
    {
        if ((uint)position > (uint)_text.Length) throw new ArgumentOutOfRangeException(nameof(position));
        var starts = GetLineStarts();
        var index = Array.BinarySearch(starts, position);
        if (index < 0) index = ~index - 1;
        return new LinePosition(index, position - starts[index]);
    }

    /// <summary>Maps a UTF-16 <see cref="TextSpan"/> to its start and end <see cref="LinePosition"/>.</summary>
    public LinePositionSpan GetLineSpan(TextSpan span)
    {
        if (span.End > _text.Length) throw new ArgumentOutOfRangeException(nameof(span));
        return new LinePositionSpan(GetLinePosition(span.Start), GetLinePosition(span.End));
    }

    /// <summary>Exact source slice for a span.</summary>
    public string ToString(TextSpan span) => _text.Substring(span.Start, span.Length);

    /// <summary>
    /// Returns a new <see cref="DaxSourceText"/> with one or more non-overlapping <see cref="TextChange"/> edits applied,
    /// preserving <see cref="Path"/>. Edits may be supplied in any order.
    /// </summary>
    public DaxSourceText WithChanges(params TextChange[] changes)
    {
        if (changes is null) throw new ArgumentNullException(nameof(changes));
        return WithChanges((IEnumerable<TextChange>)changes);
    }

    /// <summary>
    /// Returns a new <see cref="DaxSourceText"/> with non-overlapping <see cref="TextChange"/> edits applied,
    /// preserving <see cref="Path"/>. Edits may be supplied in any order.
    /// </summary>
    public DaxSourceText WithChanges(IEnumerable<TextChange> changes)
    {
        if (changes is null) throw new ArgumentNullException(nameof(changes));

        var list = changes is ICollection<TextChange> coll
            ? new List<(TextChange Change, int Order)>(coll.Count)
            : new List<(TextChange Change, int Order)>();
        var order = 0;
        var sorted = true;
        var prevStart = -1;
        var prevEndSeen = -1;
        foreach (var change in changes)
        {
            if (change.NewText is null)
                throw new ArgumentException("A default TextChange with null NewText cannot be applied.", nameof(changes));
            if (change.Span.End > _text.Length)
                throw new ArgumentOutOfRangeException(nameof(changes), change.Span, $"Change span {change.Span} lies outside [0, {_text.Length}).");
            if (sorted && (change.Span.Start < prevStart || (change.Span.Start == prevStart && change.Span.End < prevEndSeen)))
                sorted = false;
            prevStart = change.Span.Start;
            prevEndSeen = change.Span.End;
            list.Add((change, order++));
        }

        if (list.Count == 0) return this;

        if (!sorted && list.Count > 1)
        {
            list.Sort(static (a, b) =>
            {
                var cmp = a.Change.Span.Start.CompareTo(b.Change.Span.Start);
                if (cmp != 0) return cmp;
                cmp = a.Change.Span.End.CompareTo(b.Change.Span.End);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });
        }

        long delta = 0;
        var prevEnd = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var c = list[i].Change;
            if (c.Span.Start < prevEnd)
                throw new ArgumentException($"Overlapping text changes at {c.Span} (previous change ended at {prevEnd}).", nameof(changes));
            delta += (long)c.NewText.Length - c.Span.Length;
            prevEnd = c.Span.End;
        }

        var newLengthLong = _text.Length + delta;
        if (newLengthLong > int.MaxValue)
            throw new OutOfMemoryException("Resulting source text exceeds maximum string length.");

        var updated = string.Create((int)newLengthLong, (Source: _text, Edits: list), static (dest, state) =>
        {
            var src = state.Source.AsSpan();
            var edits = state.Edits;
            var srcPos = 0;
            var dstPos = 0;

            for (var i = 0; i < edits.Count; i++)
            {
                var edit = edits[i].Change;
                var unchanged = edit.Span.Start - srcPos;
                if (unchanged > 0)
                {
                    src.Slice(srcPos, unchanged).CopyTo(dest.Slice(dstPos, unchanged));
                    dstPos += unchanged;
                }

                if (edit.NewText.Length > 0)
                {
                    edit.NewText.AsSpan().CopyTo(dest.Slice(dstPos, edit.NewText.Length));
                    dstPos += edit.NewText.Length;
                }

                srcPos = edit.Span.End;
            }

            var tail = src.Length - srcPos;
            if (tail > 0)
                src.Slice(srcPos, tail).CopyTo(dest.Slice(dstPos, tail));
        });

        return new DaxSourceText(updated, Path);
    }

    /// <summary>
    /// Computes the minimal single <see cref="TextChange"/> that transforms this text into <paramref name="newText"/>
    /// by trimming their common prefix and suffix.
    /// </summary>
    public TextChange GetTextChange(DaxSourceText newText)
    {
        if (newText is null) throw new ArgumentNullException(nameof(newText));
        var oldSpan = _text.AsSpan();
        var newSpan = newText._text.AsSpan();

        var minLen = Math.Min(oldSpan.Length, newSpan.Length);
        var prefix = 0;
        while (prefix < minLen && oldSpan[prefix] == newSpan[prefix])
            prefix++;

        var maxSuffix = minLen - prefix;
        var suffix = 0;
        while (suffix < maxSuffix && oldSpan[oldSpan.Length - 1 - suffix] == newSpan[newSpan.Length - 1 - suffix])
            suffix++;

        var oldChangedLength = oldSpan.Length - prefix - suffix;
        var newChangedLength = newSpan.Length - prefix - suffix;
        var replacement = newChangedLength == 0 ? string.Empty : newText._text.Substring(prefix, newChangedLength);
        return new TextChange(new TextSpan(prefix, oldChangedLength), replacement);
    }

    public override string ToString() => _text;

    private int[] GetLineStarts() => _lineStarts ??= ComputeLineStarts(_text);

    private static int[] ComputeLineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (!CharInfo.IsLineEndingStart(c)) continue;
            if (c == CharInfo.Cr && i + 1 < text.Length && text[i + 1] == CharInfo.Lf) i++;
            starts.Add(i + 1);
        }
        return starts.ToArray();
    }
}
