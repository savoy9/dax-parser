using System.Diagnostics;
using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax.Parsing;

// Precedence-climbing expression parser preserving the exact 10-level DAX operator ladder:
// 10: || (left) | 9: && (left) | 8: prefix NOT | 7: = == <> < <= > >= IN (left)
//  6: & (left)  | 5: + - (left) | 4: * / (left) | 3: prefix + - | 2: ^ (right, rhs=level 3) | 1: primary
internal sealed partial class Parser
{
    private GreenSyntaxNode ParseExpression()
        => CurrentKind == SyntaxKind.VarKeyword ? ParseVariableExpression() : ParseBinary(10);

    private GreenSyntaxNode ParseBinary(int maxPrecedence)
    {
        var left = maxPrecedence >= 8 && CurrentKind == SyntaxKind.NotKeyword
            ? ParseNot()
            : ParseUnary();

        while (true)
        {
            var kind = CurrentKind;
            var prec = DaxSyntaxFacts.GetBinaryOperatorPrecedence(kind);
            if (prec < 4 || prec > maxPrecedence) return left;

            var op = Eat();
            var right = ParseBinary(prec - 1);
            left = kind == SyntaxKind.InKeyword
                ? GreenFactory.Node(SyntaxKind.MembershipExpression, left, op, right)
                : GreenFactory.Node(SyntaxKind.BinaryExpression, left, op, right);
        }
    }

    private GreenSyntaxNode ParseNot()
    {
        if (CurrentKind != SyntaxKind.NotKeyword) return ParseBinary(7);

        if (!TryOpenProduction()) return MissingExpression();
        try
        {
            var op = Eat();
            return GreenFactory.Node(SyntaxKind.PrefixUnaryExpression, op, ParseBinary(8));
        }
        finally { CloseProduction(); }
    }

    private GreenSyntaxNode ParseUnary()
    {
        while (TryRejectKeywordName()) { }

        if (CurrentKind is not (SyntaxKind.PlusToken or SyntaxKind.MinusToken)) return ParsePower();

        if (!TryOpenProduction()) return MissingExpression();
        try
        {
            var op = Eat();
            return GreenFactory.Node(SyntaxKind.PrefixUnaryExpression, op, ParseUnary());
        }
        finally { CloseProduction(); }
    }

    private GreenSyntaxNode ParsePower()
    {
        var left = ParsePrimary();
        while (CurrentKind == SyntaxKind.CaretToken)
        {
            var op = Eat();
            if (!TryOpenProduction()) return GreenFactory.Node(SyntaxKind.BinaryExpression, left, op, MissingExpression());
            try { left = GreenFactory.Node(SyntaxKind.BinaryExpression, left, op, ParseUnary()); }
            finally { CloseProduction(); }
        }
        return left;
    }

    private static bool CanStartPrimary(SyntaxKind kind) => kind is
        SyntaxKind.IntegerLiteralToken or SyntaxKind.DecimalLiteralToken or SyntaxKind.ScientificLiteralToken or
        SyntaxKind.DateLiteralToken or SyntaxKind.StringLiteralToken or
        SyntaxKind.IdentifierToken or SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or
        SyntaxKind.DotToken or SyntaxKind.OpenParenToken or SyntaxKind.OpenBraceToken or
        SyntaxKind.NotKeyword;

    private bool IsRequiredPrimaryStopper(SyntaxKind kind) => kind is
        SyntaxKind.CloseParenToken or SyntaxKind.CloseBraceToken or SyntaxKind.CommaToken or
        SyntaxKind.ReturnKeyword or SyntaxKind.EndOfFileToken or SyntaxKind.VarKeyword ||
        IsQueryTopLevelBoundary(kind);

    private GreenSyntaxNode ParsePrimary()
    {
        while (true)
        {
            Poll();
            var kind = CurrentKind;

            switch (kind)
            {
                case SyntaxKind.IntegerLiteralToken:
                case SyntaxKind.DecimalLiteralToken:
                case SyntaxKind.ScientificLiteralToken:
                case SyntaxKind.DateLiteralToken:
                case SyntaxKind.StringLiteralToken:
                    return GreenFactory.Node(SyntaxKind.LiteralExpression, Eat());

                case SyntaxKind.IdentifierToken:
                case SyntaxKind.TotalKeyword when !IsQueryTopLevelBoundary(kind):
                case SyntaxKind.QuotedIdentifierToken:
                case SyntaxKind.BracketedIdentifierToken:
                case SyntaxKind.DotToken:
                    return ParseNameOrCall();

                case SyntaxKind.OpenParenToken:
                    return ParseParenthesizedOrRow();

                case SyntaxKind.OpenBraceToken:
                    return ParseTableConstructor();

                case SyntaxKind.NotKeyword:
                    return ParseNot();

                case SyntaxKind.AtToken when PeekKind(1) == SyntaxKind.IdentifierToken ||
                    (PeekKind(1) is SyntaxKind.GroupKeyword or SyntaxKind.TotalKeyword && CurrentSpan.End == _spans[_index + 1].Start):
                    return GreenFactory.Node(SyntaxKind.PrefixUnaryExpression, Eat(), GreenFactory.Node(SyntaxKind.IdentifierName, Eat()));
            }

            if (IsRequiredPrimaryStopper(kind)) return MissingExpression();
            if (TryRejectKeywordName()) continue;

            var before = _index;
            SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped, stopAtPrimaryStart: true);
            if (_index == before) return MissingExpression();
        }
    }

    private GreenSyntaxNode ParseParenthesizedOrRow()
    {
        if (!TryOpenProduction()) return MissingExpression();

        var savedResync = _resync;
        _resync = Resync.Parenthesized;
        _parenDepth++;
        try
        {
            var open = Eat();
            var first = ParseExpression();

            if (CurrentKind != SyntaxKind.CommaToken)
            {
                SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                if (CurrentKind != SyntaxKind.CommaToken)
                {
                    var closeParen = Expect(SyntaxKind.CloseParenToken, DaxParserDiagnosticCodes.CloseParenExpected);
                    return GreenFactory.Node(SyntaxKind.ParenthesizedExpression, open, first, closeParen);
                }
            }

            _listDepth++;
            var scratch = Scratch;
            var mark = scratch.Count;
            try
            {
                scratch.Add(first);
                while (CurrentKind == SyntaxKind.CommaToken)
                {
                    scratch.Add(Eat());
                    scratch.Add(ParseExpression());
                    if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseParenToken))
                        SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                }

                var list = FinishScratchList(mark);
                var close = Expect(SyntaxKind.CloseParenToken, DaxParserDiagnosticCodes.CloseParenExpected);
                return GreenFactory.Node(SyntaxKind.RowConstructorExpression, open, list, close);
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
            finally { _listDepth--; }
        }
        finally
        {
            _parenDepth--;
            _resync = savedResync;
            CloseProduction();
        }
    }

    private GreenSyntaxNode ParseTableConstructor()
    {
        if (!TryOpenProduction()) return MissingExpression();

        var savedResync = _resync;
        _resync = Resync.ArgumentOrConstructorList;
        _braceDepth++;
        _listDepth++;
        try
        {
            var open = Eat();
            GreenSyntaxList list;

            if (CurrentKind == SyntaxKind.CloseBraceToken)
            {
                list = GreenSyntaxList.Empty;
            }
            else
            {
                var first = ParseExpression();
                if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseBraceToken))
                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);

                if (CurrentKind != SyntaxKind.CommaToken)
                {
                    list = GreenFactory.SingleList(first, _onMaterialized);
                }
                else
                {
                    var sep1 = Eat();
                    var second = ParseExpression();
                    if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseBraceToken))
                        SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);

                    if (CurrentKind != SyntaxKind.CommaToken)
                    {
                        list = GreenFactory.SeparatedPair(first, sep1, second, _onMaterialized);
                    }
                    else
                    {
                        var scratch = Scratch;
                        var mark = scratch.Count;
                        try
                        {
                            scratch.Add(first);
                            scratch.Add(sep1);
                            scratch.Add(second);
                            while (CurrentKind == SyntaxKind.CommaToken)
                            {
                                scratch.Add(Eat());
                                scratch.Add(ParseExpression());
                                if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseBraceToken))
                                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                            }
                            list = FinishScratchList(mark);
                        }
                        catch
                        {
                            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                            throw;
                        }
                    }
                }
            }

            var close = Expect(SyntaxKind.CloseBraceToken, DaxParserDiagnosticCodes.CloseBraceExpected);
            return GreenFactory.Node(SyntaxKind.TableConstructorExpression, open, list, close);
        }
        finally
        {
            _listDepth--;
            _braceDepth--;
            _resync = savedResync;
            CloseProduction();
        }
    }

    private GreenSyntaxNode ParseArgumentList()
    {
        if (!TryOpenProduction(out var depthDiagnostic))
        {
            _suppressExpressionExpected = false;
            Debug.Assert(depthDiagnostic is not null, "TryOpenProduction returned false without a DAXP1007 to hand over.");
            return GreenFactory.Node(
                SyntaxKind.ArgumentList,
                GreenFactory.MissingToken(SyntaxKind.OpenParenToken, [depthDiagnostic!]),
                GreenSyntaxList.Empty,
                GreenFactory.MissingToken(SyntaxKind.CloseParenToken));
        }

        var savedResync = _resync;
        _resync = Resync.ArgumentOrConstructorList;
        _parenDepth++;
        _listDepth++;
        try
        {
            var open = Eat();
            GreenSyntaxList list;

            if (CurrentKind == SyntaxKind.CloseParenToken)
            {
                list = GreenSyntaxList.Empty;
            }
            else
            {
                var first = CurrentKind is SyntaxKind.CommaToken or SyntaxKind.CloseParenToken
                    ? GreenFactory.EmptyOmittedArgument
                    : GreenFactory.Node(SyntaxKind.Argument, ParseExpression());

                if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseParenToken))
                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);

                if (CurrentKind != SyntaxKind.CommaToken)
                {
                    list = GreenFactory.SingleList(first, _onMaterialized);
                }
                else
                {
                    var sep1 = Eat();
                    var second = CurrentKind is SyntaxKind.CommaToken or SyntaxKind.CloseParenToken
                        ? GreenFactory.EmptyOmittedArgument
                        : GreenFactory.Node(SyntaxKind.Argument, ParseExpression());
                    if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseParenToken))
                        SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);

                    if (CurrentKind != SyntaxKind.CommaToken)
                    {
                        list = GreenFactory.SeparatedPair(first, sep1, second, _onMaterialized);
                    }
                    else
                    {
                        var scratch = Scratch;
                        var mark = scratch.Count;
                        try
                        {
                            scratch.Add(first);
                            scratch.Add(sep1);
                            scratch.Add(second);
                            while (CurrentKind == SyntaxKind.CommaToken)
                            {
                                scratch.Add(Eat());
                                scratch.Add(CurrentKind is SyntaxKind.CommaToken or SyntaxKind.CloseParenToken
                                    ? GreenFactory.EmptyOmittedArgument
                                    : GreenFactory.Node(SyntaxKind.Argument, ParseExpression()));
                                if (CurrentKind is not (SyntaxKind.CommaToken or SyntaxKind.CloseParenToken))
                                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                            }
                            list = FinishScratchList(mark);
                        }
                        catch
                        {
                            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                            throw;
                        }
                    }
                }
            }

            var close = Expect(SyntaxKind.CloseParenToken, DaxParserDiagnosticCodes.CloseParenExpected);
            return GreenFactory.Node(SyntaxKind.ArgumentList, open, list, close);
        }
        finally
        {
            _listDepth--;
            _parenDepth--;
            _resync = savedResync;
            CloseProduction();
        }
    }
}
