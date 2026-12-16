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

    public string Text => _text ??= InternText(_source.Text, Kind, Span.Start, Span.Length);

    internal static string InternText(string sourceText, DaxTriviaKind kind, int start, int length)
    {
        if (kind == DaxTriviaKind.WhitespaceTrivia)
        {
            switch (length)
            {
                case 1:
                    var c = sourceText[start];
                    if (c == ' ') return " ";
                    if (c == '\t') return "\t";
                    break;
                case 2 when sourceText[start] == ' ' && sourceText[start + 1] == ' ':
                    return "  ";
                case 4 when sourceText.AsSpan(start, 4).SequenceEqual("    "):
                    return "    ";
                case 8 when sourceText.AsSpan(start, 8).SequenceEqual("        "):
                    return "        ";
                case 12 when sourceText.AsSpan(start, 12).SequenceEqual("            "):
                    return "            ";
                case 16 when sourceText.AsSpan(start, 16).SequenceEqual("                "):
                    return "                ";
            }
        }
        else if (kind == DaxTriviaKind.EndOfLineTrivia)
        {
            if (length == 1)
            {
                var c = sourceText[start];
                if (c == '\n') return "\n";
                if (c == '\r') return "\r";
            }
            else if (length == 2 && sourceText[start] == '\r' && sourceText[start + 1] == '\n')
            {
                return "\r\n";
            }
        }
        return sourceText.Substring(start, length);
    }

    public override string ToString() => $"{Kind} {Span}";
}
