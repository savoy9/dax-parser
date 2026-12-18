using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax.Parsing;

internal sealed partial class Parser
{
    internal GreenSyntaxNode ParseRoot()
    {
        Checkpoint();

        return DaxSyntaxTree.GetRootFamily(_options.SourceKind) switch
        {
            DaxRootFamily.Expression => ParseExpressionCompilationUnit(),
            DaxRootFamily.UdfBody => ParseUdfBodyCompilationUnit(),
            DaxRootFamily.Query => ParseQueryCompilationUnit(),
            DaxRootFamily.VisualCalculation => ParseVisualCalculationCompilationUnit(),
            DaxRootFamily.FormulaDefinition => ParseFormulaDefinitionCompilationUnit(),
            _ => throw new ArgumentOutOfRangeException(nameof(_options.SourceKind), _options.SourceKind, "Unmapped root family.")
        };
    }

    private GreenSyntaxNode ParseExpressionCompilationUnit()
    {
        GreenToken? leadingEquals = null;
        if (CurrentKind == SyntaxKind.EqualsToken)
        {
            var span = CurrentSpan;
            leadingEquals = Eat();
            if (!_options.AllowLeadingEquals)
                leadingEquals = (GreenToken)leadingEquals.WithAdditionalDiagnostics(
                    Diagnostic(DaxParserDiagnosticCodes.LeadingEqualsNotPermitted, span));
        }

        var expression = ParseExpression();
        var endOfFile = ParseEndOfFile(DaxParserDiagnosticCodes.UnexpectedContentAfterExpression);
        return GreenFactory.Node(SyntaxKind.ExpressionCompilationUnit, leadingEquals, expression, endOfFile);
    }

    private GreenSyntaxNode ParseUdfBodyCompilationUnit()
    {
        var lambda = ParseLambda();
        var endOfFile = ParseEndOfFile(DaxParserDiagnosticCodes.UnexpectedContentAfterExpression);
        return GreenFactory.Node(SyntaxKind.UdfBodyCompilationUnit, lambda, endOfFile);
    }

    private GreenSyntaxNode ParseVisualCalculationCompilationUnit()
    {
        GreenToken? leadingEquals = CurrentKind == SyntaxKind.EqualsToken ? Eat() : null;
        var expression = ParseExpression();
        var endOfFile = ParseEndOfFile(DaxParserDiagnosticCodes.UnexpectedContentAfterExpression);
        return GreenFactory.Node(SyntaxKind.VisualCalculationCompilationUnit, leadingEquals, expression, endOfFile);
    }

    private GreenSyntaxNode ParseFormulaDefinitionCompilationUnit()
    {
        GreenToken? defKeyword = null;
        GreenSyntaxNode? targetName = null;
        GreenToken? equalsToken = null;

        var definitionKind = CurrentKind switch
        {
            SyntaxKind.MeasureKeyword => SyntaxKind.MeasureDefinition,
            SyntaxKind.ColumnKeyword => SyntaxKind.ColumnDefinition,
            SyntaxKind.TableKeyword => SyntaxKind.TableDefinition,
            _ => SyntaxKind.None
        };
        if (definitionKind != SyntaxKind.None)
        {
            defKeyword = Eat();
            targetName = ParseDefinitionTargetName(definitionKind != SyntaxKind.TableDefinition, definitionKind);
            equalsToken = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.DefinitionEqualsExpected);
        }
        else if (IsImplicitDefinitionHeader())
        {
            targetName = ParseDefinitionTargetName(allowQualified: true, definitionKind: SyntaxKind.FormulaDefinitionCompilationUnit);
            equalsToken = Eat();
        }
        else if (CurrentKind == SyntaxKind.EqualsToken)
        {
            equalsToken = Eat();
        }

        var expression = ParseExpression();
        var endOfFile = ParseEndOfFile(DaxParserDiagnosticCodes.UnexpectedContentAfterExpression);
        return GreenFactory.Node(SyntaxKind.FormulaDefinitionCompilationUnit, defKeyword, targetName, equalsToken, expression, endOfFile);
    }

    private bool IsImplicitDefinitionHeader()
    {
        var k0 = CurrentKind;
        if (IsBareIdentifier(k0) || k0 == SyntaxKind.QuotedIdentifierToken)
        {
            if (PeekKind(1) == SyntaxKind.BracketedIdentifierToken && PeekKind(2) == SyntaxKind.EqualsToken) return true;
            if (PeekKind(1) == SyntaxKind.EqualsToken) return true;
        }
        return k0 == SyntaxKind.BracketedIdentifierToken && PeekKind(1) == SyntaxKind.EqualsToken;
    }

    private GreenToken ParseEndOfFile(string trailingCode)
    {
        _resync = Resync.Root;

        var runStart = -1;
        while (!AtRealEof)
        {
            if (runStart < 0) runStart = _index;
            SkipCurrent();
        }
        if (runStart >= 0 && runStart != _index) AddRunDiagnostic(trailingCode, runStart, _index);

        return Eat();
    }
}
