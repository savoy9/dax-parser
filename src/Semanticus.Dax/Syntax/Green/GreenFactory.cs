using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Green;

/// <summary>Factory helpers for green nodes, tokens, trivia, and lists with zero-array fast paths.</summary>
internal static class GreenFactory
{
    internal static readonly GreenSyntaxNode EmptyMissingExpression = new(SyntaxKind.MissingExpression);
    internal static readonly GreenSyntaxNode EmptyOmittedArgument = new(SyntaxKind.OmittedArgument);

    private static readonly GreenTrivia SpaceTrivia = new(SyntaxKind.WhitespaceTrivia, " ");
    private static readonly GreenTrivia TwoSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "  ");
    private static readonly GreenTrivia FourSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "    ");
    private static readonly GreenTrivia EightSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "        ");
    private static readonly GreenTrivia TwelveSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "            ");
    private static readonly GreenTrivia SixteenSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "                ");
    private static readonly GreenTrivia TabTrivia = new(SyntaxKind.WhitespaceTrivia, "\t");
    private static readonly GreenTrivia LfTrivia = new(SyntaxKind.EndOfLineTrivia, "\n");
    private static readonly GreenTrivia CrLfTrivia = new(SyntaxKind.EndOfLineTrivia, "\r\n");
    private static readonly GreenTrivia CrTrivia = new(SyntaxKind.EndOfLineTrivia, "\r");

    private static readonly GreenTrivia[] SpaceTriviaArray = [SpaceTrivia];
    private static readonly GreenTrivia[] TwoSpaceTriviaArray = [TwoSpaceTrivia];
    private static readonly GreenTrivia[] FourSpaceTriviaArray = [FourSpaceTrivia];
    private static readonly GreenTrivia[] EightSpaceTriviaArray = [EightSpaceTrivia];
    private static readonly GreenTrivia[] TwelveSpaceTriviaArray = [TwelveSpaceTrivia];
    private static readonly GreenTrivia[] SixteenSpaceTriviaArray = [SixteenSpaceTrivia];
    private static readonly GreenTrivia[] TabTriviaArray = [TabTrivia];
    private static readonly GreenTrivia[] LfTriviaArray = [LfTrivia];
    private static readonly GreenTrivia[] CrLfTriviaArray = [CrLfTrivia];
    private static readonly GreenTrivia[] CrTriviaArray = [CrTrivia];

    private static readonly GreenToken BareEof = new(SyntaxKind.EndOfFileToken, string.Empty, string.Empty);
    private static readonly GreenToken BareOpenParen = new(SyntaxKind.OpenParenToken, "(", "(");
    private static readonly GreenToken BareCloseParen = new(SyntaxKind.CloseParenToken, ")", ")");
    private static readonly GreenToken BareComma = new(SyntaxKind.CommaToken, ",", ",");
    private static readonly GreenToken CommaSpace = new(SyntaxKind.CommaToken, ",", ",", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken BareOpenBrace = new(SyntaxKind.OpenBraceToken, "{", "{");
    private static readonly GreenToken BareCloseBrace = new(SyntaxKind.CloseBraceToken, "}", "}");
    private static readonly GreenToken BareDot = new(SyntaxKind.DotToken, ".", ".");
    private static readonly GreenToken BareEquals = new(SyntaxKind.EqualsToken, "=", "=");
    private static readonly GreenToken EqualsSpace = new(SyntaxKind.EqualsToken, "=", "=", trailingTrivia: SpaceTriviaArray);

    internal static IReadOnlyList<GreenTrivia> SingleTriviaArray(GreenTrivia trivia)
        => ReferenceEquals(trivia, SpaceTrivia) ? SpaceTriviaArray
         : ReferenceEquals(trivia, LfTrivia) ? LfTriviaArray
         : ReferenceEquals(trivia, CrLfTrivia) ? CrLfTriviaArray
         : ReferenceEquals(trivia, FourSpaceTrivia) ? FourSpaceTriviaArray
         : ReferenceEquals(trivia, EightSpaceTrivia) ? EightSpaceTriviaArray
         : ReferenceEquals(trivia, TwelveSpaceTrivia) ? TwelveSpaceTriviaArray
         : ReferenceEquals(trivia, SixteenSpaceTrivia) ? SixteenSpaceTriviaArray
         : ReferenceEquals(trivia, TwoSpaceTrivia) ? TwoSpaceTriviaArray
         : ReferenceEquals(trivia, TabTrivia) ? TabTriviaArray
         : ReferenceEquals(trivia, CrTrivia) ? CrTriviaArray
         : [trivia];

    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0) => new(kind, s0);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1) => new(kind, s0, s1);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2) => new(kind, s0, s1, s2);
    internal static GreenSyntaxNode Node(SyntaxKind kind, params GreenNode?[] slots) => new(kind, slots);

    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0) => new(kind, s0, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0, GreenNode? s1) => new(kind, s0, s1, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, params GreenNode?[] slots) => new(kind, slots, diagnostics);

    internal static GreenSyntaxNode MissingExpression(IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => diagnostics is { Count: > 0 } ? new(SyntaxKind.MissingExpression, diagnostics) : EmptyMissingExpression;

    internal static GreenTrivia Trivia(DaxTriviaKind kind, string text, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
    {
        if (diagnostics is null)
        {
            if (kind == DaxTriviaKind.WhitespaceTrivia)
            {
                if (ReferenceEquals(text, " ")) return SpaceTrivia;
                if (ReferenceEquals(text, "  ")) return TwoSpaceTrivia;
                if (ReferenceEquals(text, "    ")) return FourSpaceTrivia;
                if (ReferenceEquals(text, "        ")) return EightSpaceTrivia;
                if (ReferenceEquals(text, "            ")) return TwelveSpaceTrivia;
                if (ReferenceEquals(text, "                ")) return SixteenSpaceTrivia;
                if (ReferenceEquals(text, "\t")) return TabTrivia;
                return new(SyntaxKind.WhitespaceTrivia, text);
            }
            if (kind == DaxTriviaKind.EndOfLineTrivia)
            {
                if (ReferenceEquals(text, "\n")) return LfTrivia;
                if (ReferenceEquals(text, "\r\n")) return CrLfTrivia;
                if (ReferenceEquals(text, "\r")) return CrTrivia;
                return new(SyntaxKind.EndOfLineTrivia, text);
            }
        }
        return new(SyntaxKindFacts.FromTriviaKind(kind), text, diagnostics);
    }

    internal static GreenTrivia Trivia(DaxTrivia trivia, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => Trivia(trivia.Kind, trivia.Text, diagnostics);

    internal static GreenToken Token(
        SyntaxKind kind,
        string text,
        string valueText,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null)
    {
        if (diagnostics is null && onTriviaVisit is null && leadingTrivia is null)
        {
            if (trailingTrivia is null)
            {
                switch (kind)
                {
                    case SyntaxKind.EndOfFileToken: return BareEof;
                    case SyntaxKind.OpenParenToken: return BareOpenParen;
                    case SyntaxKind.CloseParenToken: return BareCloseParen;
                    case SyntaxKind.CommaToken: return BareComma;
                    case SyntaxKind.OpenBraceToken: return BareOpenBrace;
                    case SyntaxKind.CloseBraceToken: return BareCloseBrace;
                    case SyntaxKind.DotToken: return BareDot;
                    case SyntaxKind.EqualsToken: return BareEquals;
                }
            }
            else if (ReferenceEquals(trailingTrivia, SpaceTriviaArray))
            {
                if (kind == SyntaxKind.CommaToken) return CommaSpace;
                if (kind == SyntaxKind.EqualsToken) return EqualsSpace;
            }
        }
        return new(kind, text, valueText, false, leadingTrivia, trailingTrivia, diagnostics, onTriviaVisit);
    }

    internal static GreenToken Token(
        DaxToken token,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null)
        => Token(SyntaxKindFacts.FromTokenKind(token.Kind), token.Text, token.ValueText, leadingTrivia, trailingTrivia, diagnostics, onTriviaVisit);

    internal static GreenToken MissingToken(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new(kind, string.Empty, string.Empty, true, null, null, diagnostics);

    internal static GreenTrivia SkippedTokensTrivia(IReadOnlyList<GreenToken> tokens, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onVisit = null)
        => new(SyntaxKind.SkippedTokensTrivia, new GreenSyntaxNode(SyntaxKind.SkippedTokens, List(tokens, onVisit)), diagnostics);

    internal static GreenSyntaxList SingleList(GreenNode single, Action? onVisit = null)
    {
        onVisit?.Invoke();
        return new GreenSyntaxList(single, onVisit);
    }

    internal static GreenSyntaxList List(IReadOnlyList<GreenNode?> children, Action? onVisit = null)
        => CopyList(children, onVisit);

    internal static GreenSyntaxList List(IReadOnlyList<GreenToken> tokens, Action? onVisit = null)
        => CopyList(tokens, onVisit);

    internal static GreenSyntaxList SeparatedList(IReadOnlyList<GreenNode> items, IReadOnlyList<GreenToken> separators, Action? onVisit = null)
    {
        if (items.Count == 0 && separators.Count == 0) return GreenSyntaxList.Empty;
        if (items.Count == 1 && separators.Count == 0) return SingleList(items[0], onVisit);

        var slots = new GreenNode?[items.Count + separators.Count];
        int i = 0, s = 0, w = 0;
        while (i < items.Count || s < separators.Count)
        {
            if (i < items.Count) { slots[w++] = items[i++]; onVisit?.Invoke(); }
            if (s < separators.Count) { slots[w++] = separators[s++]; onVisit?.Invoke(); }
        }
        return new GreenSyntaxList(slots, diagnostics: null, onVisit);
    }

    private static GreenSyntaxList CopyList<T>(IReadOnlyList<T> children, Action? onVisit) where T : GreenNode?
    {
        if (children.Count == 0) return GreenSyntaxList.Empty;
        var slots = new GreenNode?[children.Count];
        for (var i = 0; i < children.Count; i++)
        {
            slots[i] = children[i];
            onVisit?.Invoke();
        }
        return new GreenSyntaxList(slots, diagnostics: null, onVisit);
    }
}

/// <summary>Maps each lexical diagnostic to the unique lexical element whose raw span contains its Start.</summary>
internal sealed class LexicalDiagnosticIndex
{
    private readonly IReadOnlyList<DaxDiagnostic> _diagnostics;
    private readonly bool[] _claimed;
    private int _cursor;
    private int _remaining;

    internal LexicalDiagnosticIndex(DaxLexResult lexResult) : this(lexResult.Diagnostics) { }

    internal LexicalDiagnosticIndex(IReadOnlyList<DaxDiagnostic> diagnostics)
    {
        _diagnostics = diagnostics;
        _claimed = _diagnostics.Count == 0 ? Array.Empty<bool>() : new bool[_diagnostics.Count];
        _remaining = _diagnostics.Count;
    }

    internal IReadOnlyList<DaxDiagnostic>? Take(TextSpan rawSpan)
    {
        if (_remaining == 0) return null;

        List<DaxDiagnostic>? owned = null;
        for (var i = _cursor; i < _diagnostics.Count; i++)
        {
            if (_claimed[i]) continue;

            var start = _diagnostics[i].Span.Start;
            if (start >= rawSpan.End && rawSpan.Length != 0) break;

            var contains = rawSpan.Length == 0 ? start == rawSpan.Start : rawSpan.Contains(start);
            if (!contains) continue;

            _claimed[i] = true;
            _remaining--;
            (owned ??= new List<DaxDiagnostic>()).Add(_diagnostics[i]);
        }

        while (_cursor < _claimed.Length && _claimed[_cursor]) _cursor++;
        return owned;
    }

    internal int UnclaimedCount => _remaining;
}
