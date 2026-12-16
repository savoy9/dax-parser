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
