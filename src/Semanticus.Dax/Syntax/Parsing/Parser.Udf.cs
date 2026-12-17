using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

internal sealed partial class Parser
{
    private const int MaximumHints = 3;

    private static readonly HashSet<string> TypeWords = new(StringComparer.OrdinalIgnoreCase)
        { "ANYVAL", "SCALAR", "TABLE", "ANYREF", "CALENDARREF", "COLUMNREF", "MEASUREREF", "TABLEREF" };

    private static readonly HashSet<string> SubtypeWords = new(StringComparer.OrdinalIgnoreCase)
        { "BOOLEAN", "DATETIME", "DECIMAL", "DOUBLE", "INT64", "NUMERIC", "STRING", "VARIANT" };

    private static readonly HashSet<string> PassingModeWords = new(StringComparer.OrdinalIgnoreCase)
        { "VAL", "EXPR" };

    private GreenSyntaxNode ParseLambda()
    {
        var opened = TryOpenProduction();
        try
        {
            var parameterList = ParseParameterList();
            var arrow = Expect(SyntaxKind.LambdaArrowToken, DaxParserDiagnosticCodes.LambdaArrowExpected);
            var body = ParseExpression();
            return GreenFactory.Node(SyntaxKind.LambdaExpression, parameterList, arrow, body);
        }
        finally
        {
            if (opened) CloseProduction();
        }
    }

    private GreenSyntaxNode ParseParameterList()
    {
        var open = CurrentKind == SyntaxKind.OpenParenToken
            ? Eat()
            : InsertMissingToken(SyntaxKind.OpenParenToken, DaxParserDiagnosticCodes.ParameterListOpenParenExpected);

        var savedResync = _resync;
        _resync = Resync.UdfParameters;
        _parenDepth++;
        _listDepth++;
        try
        {
            GreenSyntaxList paramList;
            if (CurrentKind == SyntaxKind.CloseParenToken)
            {
                paramList = GreenSyntaxList.Empty;
            }
            else
            {
                var scratch = Scratch;
                var mark = scratch.Count;
                try
                {
                    while (true)
                    {
                        scratch.Add(ParseParameter());

                        if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseParenToken))
                            SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);

                        if (CurrentKind != SyntaxKind.CommaToken) break;
                        scratch.Add(Eat());
                    }
                    paramList = FinishScratchList(mark);
                }
                catch
                {
                    if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                    throw;
                }
            }

            var close = Expect(SyntaxKind.CloseParenToken, DaxParserDiagnosticCodes.CloseParenExpected);
            return GreenFactory.Node(SyntaxKind.ParameterList, open, paramList, close);
        }
        finally
        {
            _listDepth--;
            _parenDepth--;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseParameter()
    {
        var identifier = ParseParameterName();
        var typeClause = CurrentKind == SyntaxKind.ColonToken ? ParseParameterTypeClause() : null;
        GreenSyntaxNode? defaultValue = null;

        if (CurrentKind == SyntaxKind.EqualsToken)
        {
            var equals = Eat();
            defaultValue = GreenFactory.Node(SyntaxKind.DefaultValueClause, equals, ParseExpression());
        }

        return GreenFactory.Node(SyntaxKind.Parameter, identifier, typeClause, defaultValue);
    }

    private GreenToken ParseParameterName()
    {
        var kind = CurrentKind;

        if (kind == SyntaxKind.IdentifierToken && PeekKind(1) != SyntaxKind.DotToken) return Eat();

        if (DaxSyntaxFacts.IsKeyword(kind))
        {
            var span = CurrentSpan;
            return (GreenToken)Eat().WithAdditionalDiagnostics(
                Diagnostic(DaxParserDiagnosticCodes.KeywordNotPermittedAsParameterName, span));
        }

        if (kind is SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or SyntaxKind.DotToken ||
            (kind == SyntaxKind.IdentifierToken && PeekKind(1) == SyntaxKind.DotToken))
        {
            var missing = InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.ParameterNameExpected);
            while (CurrentKind is SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or
                   SyntaxKind.DotToken or SyntaxKind.IdentifierToken)
                SkipCurrent();
            return missing;
        }

        return InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.ParameterNameExpected);
    }

    private GreenSyntaxNode ParseParameterTypeClause()
    {
        var colonEnd = CurrentSpan.End;
        var colon = Eat();

        var words = new List<GreenToken>();
        var spans = new List<TextSpan>();
        while (CurrentKind is SyntaxKind.IdentifierToken or SyntaxKind.TableKeyword)
        {
            spans.Add(CurrentSpan);
            words.Add(Eat());
        }

        if (words.Count == 0)
        {
            return GreenFactory.Node(
                SyntaxKind.ParameterTypeClause,
                [Diagnostic(DaxParserDiagnosticCodes.ParameterHintExpected, new TextSpan(colonEnd, 0))],
                colon,
                GreenSyntaxList.Empty);
        }

        var scratch = Scratch;
        var mark = scratch.Count;
        Span<bool> occupied = stackalloc bool[3];
        var highestSeen = -1;
        var outOfOrderReported = false;

        try
        {
            var emitted = Math.Min(words.Count, MaximumHints);
            for (var i = 0; i < emitted; i++)
            {
                List<DaxDiagnostic>? diagnostics = null;
                var category = Classify(words[i]);

                if (category < 0)
                {
                    category = FirstFreeCategory(occupied);
                    (diagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(DaxParserDiagnosticCodes.UnrecognizedParameterHint, spans[i]));
                }
                else
                {
                    if (occupied[category])
                        (diagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(DaxParserDiagnosticCodes.DuplicateParameterHint, spans[i]));

                    if (category < highestSeen && !outOfOrderReported)
                    {
                        (diagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(DaxParserDiagnosticCodes.ParameterHintsOutOfOrder, spans[i]));
                        outOfOrderReported = true;
                    }
                }

                occupied[category] = true;
                if (category > highestSeen) highestSeen = category;

                var hintKind = category switch { 0 => SyntaxKind.TypeHint, 1 => SyntaxKind.SubtypeHint, _ => SyntaxKind.PassingModeHint };
                scratch.Add(GreenFactory.Node(hintKind, diagnostics, words[i]));
            }

            if (words.Count > MaximumHints)
            {
                var skipped = _pendingSkipped ??= new List<GreenToken>();
                for (var i = MaximumHints; i < words.Count; i++) skipped.Add(words[i]);
                (_pendingSkippedDiagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(
                    DaxParserDiagnosticCodes.TooManyParameterHints,
                    TextSpan.FromBounds(spans[MaximumHints].Start, spans[^1].End)));
            }

            return GreenFactory.Node(SyntaxKind.ParameterTypeClause, colon, FinishScratchList(mark));
        }
        catch
        {
            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
            throw;
        }
    }

    private static int Classify(GreenToken word)
    {
        if (word.Kind == SyntaxKind.TableKeyword || TypeWords.Contains(word.Text)) return 0;
        if (SubtypeWords.Contains(word.Text)) return 1;
        if (PassingModeWords.Contains(word.Text)) return 2;
        return -1;
    }

    private static int FirstFreeCategory(ReadOnlySpan<bool> occupied)
    {
        for (var i = 0; i < occupied.Length; i++)
            if (!occupied[i]) return i;
        return 0;
    }
}
