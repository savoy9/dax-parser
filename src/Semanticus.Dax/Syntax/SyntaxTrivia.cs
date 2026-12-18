using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// One trivia item owned by a token. Only <see cref="SyntaxKind.SkippedTokensTrivia"/> has
/// structure: its structured node holds the original skipped tokens in source order, with their own
/// trivia. Structured-trivia tokens are not emitted by the normal surface-token walk; pass
/// <c>descendIntoStructuredTrivia: true</c> to include them.
/// </summary>
public readonly struct SyntaxTrivia : IEquatable<SyntaxTrivia>
{
    internal readonly GreenTrivia? Green;
    private readonly DaxSyntaxTree? _tree;

    internal SyntaxTrivia(GreenTrivia? green, SyntaxToken token, int position, DaxSyntaxTree? tree)
    {
        Green = green;
        Token = token;
        Position = position;
        _tree = tree;
    }

    public SyntaxKind Kind => Green?.Kind ?? SyntaxKind.None;

    /// <summary>The token that owns this trivia.</summary>
    public SyntaxToken Token { get; }

    public int Position { get; }

    public TextSpan Span => new(Position, Green?.FullWidth ?? 0);

    /// <summary>Trivia owns no trivia of its own, so <see cref="FullSpan"/> equals <see cref="Span"/>.</summary>
    public TextSpan FullSpan => Span;

    public string Text => Green?.Text ?? string.Empty;

    public bool HasStructure => Green?.HasStructure ?? false;

    public SyntaxNode? GetStructure()
        => Green?.Structure is GreenSyntaxNode structure && _tree is not null
            ? structure.CreateRed(null, Position, _tree)
            : null;

    public IReadOnlyList<DaxDiagnostic> GetDiagnostics()
    {
        if (Green is not { ContainsDiagnostics: true }) return Array.Empty<DaxDiagnostic>();
        var collected = new List<DaxDiagnostic>();
        DiagnosticCollector.Collect(Green, collected);
        return DiagnosticCollector.Sorted(collected);
    }

    public string ToFullString() => Text;

    public override string ToString() => Text;

    /// <summary>Creates a detached whitespace trivia item (reusing shared singletons for common spaces and tabs).</summary>
    public static SyntaxTrivia Whitespace(string text)
    {
        if (string.IsNullOrEmpty(text)) throw new ArgumentException("Whitespace trivia text cannot be null or empty.", nameof(text));
        for (var i = 0; i < text.Length; i++)
        {
            if (!Lexing.CharInfo.IsHorizontalWhitespace(text[i]))
                throw new ArgumentException($"Character U+{(int)text[i]:X4} at index {i} is not horizontal whitespace.", nameof(text));
        }

        var canonical = text switch
        {
            " " => " ",
            "  " => "  ",
            "    " => "    ",
            "        " => "        ",
            "            " => "            ",
            "                " => "                ",
            "\t" => "\t",
            _ => text
        };
        return new SyntaxTrivia(GreenFactory.Trivia(DaxTriviaKind.WhitespaceTrivia, canonical), default, 0, null);
    }

    /// <summary>Creates a detached end-of-line trivia item (<c>\n</c>, <c>\r\n</c>, <c>\r</c>, <c>\u0085</c>, <c>\u2028</c>, or <c>\u2029</c>).</summary>
    public static SyntaxTrivia EndOfLine(string text)
    {
        if (text is not ("\n" or "\r\n" or "\r" or "\u0085" or "\u2028" or "\u2029"))
            throw new ArgumentException("End-of-line trivia must be a single valid line ending.", nameof(text));

        var canonical = text switch
        {
            "\n" => "\n",
            "\r\n" => "\r\n",
            "\r" => "\r",
            _ => text
        };
        return new SyntaxTrivia(GreenFactory.Trivia(DaxTriviaKind.EndOfLineTrivia, canonical), default, 0, null);
    }

    /// <summary>
    /// Creates a detached comment trivia item from raw comment text (<c>///</c>, <c>//</c>, <c>--</c>, or <c>/* ... */</c>).
    /// </summary>
    public static SyntaxTrivia Comment(string text)
    {
        if (string.IsNullOrEmpty(text)) throw new ArgumentException("Comment trivia text cannot be null or empty.", nameof(text));

        SyntaxKind kind;
        if (text.StartsWith("///", StringComparison.Ordinal))
            kind = SyntaxKind.DocumentationCommentTrivia;
        else if (text.StartsWith("//", StringComparison.Ordinal))
            kind = SyntaxKind.SlashSlashCommentTrivia;
        else if (text.StartsWith("--", StringComparison.Ordinal))
            kind = SyntaxKind.DashDashCommentTrivia;
        else if (text.StartsWith("/*", StringComparison.Ordinal) && text.Length >= 4 && text.EndsWith("*/", StringComparison.Ordinal))
            kind = SyntaxKind.DelimitedCommentTrivia;
        else
            throw new ArgumentException("Comment trivia must start with ///, //, --, or be a delimited /* ... */ comment.", nameof(text));

        if (kind != SyntaxKind.DelimitedCommentTrivia)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (Lexing.CharInfo.IsLineEndingStart(text[i]))
                    throw new ArgumentException("Single-line comment trivia cannot contain line endings.", nameof(text));
            }
        }

        return new SyntaxTrivia(new GreenTrivia(kind, text), default, 0, null);
    }

    /// <summary>Creates a detached non-structured trivia item with the specified <paramref name="kind"/> and <paramref name="text"/>.</summary>
    public static SyntaxTrivia Create(SyntaxKind kind, string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (!DaxSyntaxFacts.IsTrivia(kind) || kind == SyntaxKind.SkippedTokensTrivia)
            throw new ArgumentException($"SyntaxKind.{kind} is not a non-structured trivia kind.", nameof(kind));
        return new SyntaxTrivia(new GreenTrivia(kind, text), default, 0, null);
    }

    public bool Equals(SyntaxTrivia other)
        => ReferenceEquals(Green, other.Green) && Token == other.Token && Position == other.Position;

    public override bool Equals(object? obj) => obj is SyntaxTrivia other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Green, Token, Position);

    public static bool operator ==(SyntaxTrivia left, SyntaxTrivia right) => left.Equals(right);

    public static bool operator !=(SyntaxTrivia left, SyntaxTrivia right) => !left.Equals(right);
}
