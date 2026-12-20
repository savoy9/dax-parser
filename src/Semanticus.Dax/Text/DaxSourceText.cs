using System.Buffers;
using System.Runtime.InteropServices;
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
    /// Applies a set of non-overlapping lossless <see cref="DaxTextEdit"/> replacements to this
    /// source text and returns the resulting string without cloning syntax trees.
    /// Edits already in ascending <see cref="TextSpan.Start"/> order avoid sorting allocations.
    /// </summary>
    public string ApplyEdits(ReadOnlySpan<DaxTextEdit> edits)
    {
        if (edits.IsEmpty) return _text;

        var isSorted = true;
        for (var i = 1; i < edits.Length; i++)
        {
            if (edits[i].Span.Start < edits[i - 1].Span.Start)
            {
                isSorted = false;
                break;
            }
        }

        if (isSorted)
            return ApplySortedEdits(edits);

        var sorted = ArrayPool<DaxTextEdit>.Shared.Rent(edits.Length);
        try
        {
            var span = sorted.AsSpan(0, edits.Length);
            edits.CopyTo(span);
            span.Sort(static (a, b) => a.Span.Start.CompareTo(b.Span.Start));
            return ApplySortedEdits(span);
        }
        finally
        {
            ArrayPool<DaxTextEdit>.Shared.Return(sorted, clearArray: true);
        }
    }

    /// <summary>
    /// Applies a list of non-overlapping lossless <see cref="DaxTextEdit"/> replacements and
    /// returns the resulting string.
    /// </summary>
    public string ApplyEdits(IReadOnlyList<DaxTextEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);
        if (edits.Count == 0) return _text;
        if (edits is List<DaxTextEdit> list)
            return ApplyEdits(CollectionsMarshal.AsSpan(list));
        if (edits is DaxTextEdit[] array)
            return ApplyEdits(array.AsSpan());

        var rented = ArrayPool<DaxTextEdit>.Shared.Rent(edits.Count);
        try
        {
            for (var i = 0; i < edits.Count; i++) rented[i] = edits[i];
            return ApplyEdits(rented.AsSpan(0, edits.Count));
        }
        finally
        {
            ArrayPool<DaxTextEdit>.Shared.Return(rented, clearArray: true);
        }
    }

    /// <summary>
    /// Applies a set of non-overlapping lossless <see cref="DaxTextEdit"/> replacements and
    /// returns a new <see cref="DaxSourceText"/> (or this instance when <paramref name="edits"/> is empty).
    /// </summary>
    public DaxSourceText WithEdits(ReadOnlySpan<DaxTextEdit> edits)
        => edits.IsEmpty ? this : new DaxSourceText(ApplyEdits(edits), Path);

    /// <summary>
    /// Applies a list of non-overlapping lossless <see cref="DaxTextEdit"/> replacements and
    /// returns a new <see cref="DaxSourceText"/> (or this instance when <paramref name="edits"/> is empty).
    /// </summary>
    public DaxSourceText WithEdits(IReadOnlyList<DaxTextEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);
        return edits.Count == 0 ? this : new DaxSourceText(ApplyEdits(edits), Path);
    }

    private string ApplySortedEdits(ReadOnlySpan<DaxTextEdit> edits)
    {
        var source = _text.AsSpan();
        var totalLength = source.Length;
        var lastEnd = 0;

        for (var i = 0; i < edits.Length; i++)
        {
            var span = edits[i].Span;
            if (span.Start < lastEnd)
                throw new ArgumentException($"Overlapping edits at offset {span.Start} (previous edit ended at {lastEnd}).", nameof(edits));
            if (span.End > source.Length)
                throw new ArgumentOutOfRangeException(nameof(edits), $"Edit span {span} exceeds source length {source.Length}.");

            totalLength += (edits[i].NewText?.Length ?? 0) - span.Length;
            lastEnd = span.End;
        }

        if (totalLength == 0) return string.Empty;

        const int StackLimit = 512;
        if (totalLength <= StackLimit)
        {
            Span<char> stackBuf = stackalloc char[totalLength];
            WriteEditedText(source, edits, stackBuf);
            return new string(stackBuf);
        }

        var rented = ArrayPool<char>.Shared.Rent(totalLength);
        try
        {
            var dest = rented.AsSpan(0, totalLength);
            WriteEditedText(source, edits, dest);
            return new string(dest);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(rented);
        }
    }

    private static void WriteEditedText(ReadOnlySpan<char> source, ReadOnlySpan<DaxTextEdit> edits, Span<char> destination)
    {
        var srcPos = 0;
        var dstPos = 0;
        for (var i = 0; i < edits.Length; i++)
        {
            var edit = edits[i];
            var unchangedLen = edit.Span.Start - srcPos;
            if (unchangedLen > 0)
            {
                source.Slice(srcPos, unchangedLen).CopyTo(destination.Slice(dstPos));
                dstPos += unchangedLen;
            }

            if (!string.IsNullOrEmpty(edit.NewText))
            {
                edit.NewText.AsSpan().CopyTo(destination.Slice(dstPos));
                dstPos += edit.NewText.Length;
            }

            srcPos = edit.Span.End;
        }

        var tailLen = source.Length - srcPos;
        if (tailLen > 0)
            source.Slice(srcPos, tailLen).CopyTo(destination.Slice(dstPos));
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
