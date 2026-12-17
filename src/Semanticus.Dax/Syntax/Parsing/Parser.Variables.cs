using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

internal sealed partial class Parser
{
    private GreenSyntaxNode ParseVariableExpression()
    {
        if (!TryOpenProduction()) return MissingExpression();

        var savedResync = _resync;
        _resync = Resync.VarBlock;
        var scratch = Scratch;
        var mark = scratch.Count;
        try
        {
            while (CurrentKind == SyntaxKind.VarKeyword)
            {
                scratch.Add(ParseVariableDeclaration());

                if (CurrentKind is not (SyntaxKind.VarKeyword or SyntaxKind.ReturnKeyword) && !AtResyncPoint())
                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
            }

            var declList = FinishScratchList(mark);

            GreenSyntaxNode returnClause;
            if (CurrentKind == SyntaxKind.ReturnKeyword)
            {
                var keyword = Eat();
                returnClause = GreenFactory.Node(SyntaxKind.ReturnClause, keyword, ParseExpression());
            }
            else
            {
                var keyword = InsertMissingToken(SyntaxKind.ReturnKeyword, DaxParserDiagnosticCodes.ReturnExpected);
                returnClause = GreenFactory.Node(SyntaxKind.ReturnClause, keyword, GreenFactory.EmptyMissingExpression);
            }

            return GreenFactory.Node(SyntaxKind.VariableExpression, declList, returnClause);
        }
        catch
        {
            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
            throw;
        }
        finally
        {
            _resync = savedResync;
            CloseProduction();
        }
    }

    private GreenSyntaxNode ParseVariableDeclaration()
    {
        var varKeyword = Eat();
        var identifier = ParseVariableName();
        var equals = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.VariableEqualsExpected);
        var initializer = ParseExpression();
        return GreenFactory.Node(SyntaxKind.VariableDeclaration, varKeyword, identifier, equals, initializer);
    }

    private GreenToken ParseVariableName()
    {
        var kind = CurrentKind;

        if (kind == SyntaxKind.IdentifierToken && PeekKind(1) != SyntaxKind.DotToken) return Eat();

        if (DaxSyntaxFacts.IsKeyword(kind))
        {
            var span = CurrentSpan;
            return (GreenToken)Eat().WithAdditionalDiagnostics(
                Diagnostic(DaxParserDiagnosticCodes.KeywordNotPermittedAsVariableName, span));
        }

        if (kind is SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or SyntaxKind.DotToken ||
            (kind == SyntaxKind.IdentifierToken && PeekKind(1) == SyntaxKind.DotToken))
        {
            var runStart = _index;
            while (CurrentKind is SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or
                   SyntaxKind.DotToken or SyntaxKind.IdentifierToken)
                SkipCurrent();

            return GreenFactory.MissingToken(
                SyntaxKind.IdentifierToken,
                [Diagnostic(
                    DaxParserDiagnosticCodes.VariableNameCannotBeDelimited,
                    TextSpan.FromBounds(_spans[runStart].Start, _spans[_index - 1].End))]);
        }

        return InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.VariableNameExpected);
    }
}
