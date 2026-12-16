using Semanticus.Dax.Text;

namespace Semanticus.Dax;

/// <summary>One trivia item (whitespace, line ending, BOM, or comment).</summary>
public sealed class DaxTrivia
{
    private readonly DaxSourceText _source;
    private string? _text;

    internal DaxTrivia(DaxSourceText source, DaxTriviaKind kind, TextSpan span, bool isTerminated)
    {
        _source = source;
        Kind = kind;
        Span = span;
        IsTerminated = isTerminated;
    }

    public DaxTriviaKind Kind { get; }
    public TextSpan Span { get; }
    public bool IsTerminated { get; }

    public string Text => _text ??= GetText();

    private string GetText()
    {
        if (Kind == DaxTriviaKind.WhitespaceTrivia)
        {
            if (Span.Length == 1)
            {
                var c = _source[Span.Start];
                if (c == ' ') return " ";
                if (c == '\t') return "\t";
            }
            else if (Span.Length == 4 && _source.Text.AsSpan(Span.Start, 4).SequenceEqual("    "))
            {
                return "    ";
            }
        }
        else if (Kind == DaxTriviaKind.EndOfLineTrivia)
        {
            if (Span.Length == 1)
            {
                var c = _source[Span.Start];
                if (c == '\n') return "\n";
                if (c == '\r') return "\r";
            }
            else if (Span.Length == 2 && _source[Span.Start] == '\r' && _source[Span.Start + 1] == '\n')
            {
                return "\r\n";
            }
        }
        return _source.ToString(Span);
    }

    public override string ToString() => $"{Kind} {Span}";
}
