using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

// PR-2 query grammar: [ DEFINE ... ] [ WITH VISUAL SHAPE ... ] EVALUATE+ [ ORDER BY ] [ START AT ] + UnknownStatement recovery.
internal sealed partial class Parser
{
    private GreenSyntaxNode ParseQueryCompilationUnit()
    {
        var savedInQuery = _inQuery;
        var savedResync = _resync;
        _inQuery = true;
        _resync = Resync.QueryStatement;
        try
        {
            GreenSyntaxNode? defineSection = CurrentKind == SyntaxKind.DefineKeyword ? ParseDefineSection() : null;
            GreenSyntaxNode? visualShape = CurrentKind == SyntaxKind.WithKeyword ? ParseVisualShapeClause(insideEvaluate: false) : null;

            var scratch = Scratch;
            var mark = scratch.Count;
            var hasEvaluate = false;
            try
            {
                while (!AtRealEof)
                {
                    if (CurrentKind == SyntaxKind.EvaluateKeyword)
                    {
                        hasEvaluate = true;
                        scratch.Add(ParseEvaluateStatement());
                    }
                    else
                    {
                        scratch.Add(ParseUnknownStatement());
                    }
                }

                var statementCount = scratch.Count - mark;
                var stmtList = FinishScratchList(mark);
                var endOfFile = Eat();
                IReadOnlyList<DaxDiagnostic>? rootDiags = !hasEvaluate && statementCount == 0
                    ? [Diagnostic(DaxParserDiagnosticCodes.EvaluateStatementExpected, InsertionSpan)]
                    : null;

                return GreenFactory.Node(SyntaxKind.QueryCompilationUnit, rootDiags, defineSection, visualShape, stmtList, endOfFile);
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _inQuery = savedInQuery;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseDefineSection()
    {
        var savedResync = _resync;
        var savedInDefine = _inDefineSection;
        _resync = Resync.QueryDefinition;
        _inDefineSection = true;
        try
        {
            var defineKeyword = Eat();
            var scratch = Scratch;
            var mark = scratch.Count;
            try
            {
                while (!AtRealEof)
                {
                    switch (CurrentKind)
                    {
                        case SyntaxKind.MeasureKeyword:
                            scratch.Add(ParseNamedDefinition(SyntaxKind.MeasureDefinition, allowQualified: true));
                            break;
                        case SyntaxKind.ColumnKeyword:
                            scratch.Add(ParseNamedDefinition(SyntaxKind.ColumnDefinition, allowQualified: true));
                            break;
                        case SyntaxKind.TableKeyword:
                            scratch.Add(ParseNamedDefinition(SyntaxKind.TableDefinition, allowQualified: false));
                            break;
                        case SyntaxKind.VarKeyword:
                            scratch.Add(ParseQueryVariableDefinition());
                            break;
                        case SyntaxKind.FunctionKeyword:
                            scratch.Add(ParseFunctionDefinition());
                            break;
                        case SyntaxKind.IdentifierToken when IsContextualKeyword("MPARAMETER"):
                            scratch.Add(ParseNamedDefinition(SyntaxKind.MParameterDefinition, allowQualified: false));
                            break;
                        case SyntaxKind.IdentifierToken when IsContextualKeyword("ENTITY"):
                            scratch.Add(ParseNamedDefinition(SyntaxKind.EntityDefinition, allowQualified: false));
                            break;
                        case SyntaxKind.EvaluateKeyword:
                        case SyntaxKind.DefineKeyword:
                            goto done;
                        case SyntaxKind.WithKeyword when PeekKind(1) == SyntaxKind.VisualKeyword:
                            goto done;
                        default:
                            var before = _index;
                            SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                            if (_index == before)
                                SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.UnexpectedTokensSkipped, CurrentSpan);
                            break;
                    }
                }

            done:
                return GreenFactory.Node(SyntaxKind.DefineSection, defineKeyword, FinishScratchList(mark));
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _inDefineSection = savedInDefine;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseNamedDefinition(SyntaxKind kind, bool allowQualified)
    {
        var keyword = Eat();
        var name = ParseDefinitionTargetName(allowQualified, kind);
        var equals = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.DefinitionEqualsExpected);
        var expr = ParseExpression();
        var annotations = ParseDefinitionAnnotations();
        return GreenFactory.Node(kind, keyword, name, equals, expr, annotations);
    }

    private GreenSyntaxNode ParseQueryVariableDefinition()
    {
        var varKeyword = Eat();
        var identifier = ParseVariableName();
        var equals = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.VariableEqualsExpected);
        var initializer = ParseExpression();
        return GreenFactory.Node(SyntaxKind.QueryVariableDefinition, varKeyword, identifier, equals, initializer);
    }

    private GreenSyntaxNode ParseFunctionDefinition()
    {
        var keyword = Eat();
        var name = ParseDefinitionTargetName(allowQualified: false, definitionKind: SyntaxKind.FunctionDefinition);
        var equals = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.DefinitionEqualsExpected);
        var lambda = ParseLambda();
        var annotations = ParseDefinitionAnnotations();
        return GreenFactory.Node(SyntaxKind.FunctionDefinition, keyword, name, equals, lambda, annotations);
    }

    private GreenSyntaxList ParseDefinitionAnnotations()
    {
        if (!IsDefinitionAnnotationStart()) return GreenSyntaxList.Empty;

        var scratch = Scratch;
        var mark = scratch.Count;
        try
        {
            while (IsDefinitionAnnotationStart())
            {
                var nameToken = Eat();
                var equalsToken = Eat();
                var valueExpr = ParseExpression();
                scratch.Add(GreenFactory.Node(SyntaxKind.DefinitionAnnotation, nameToken, equalsToken, valueExpr));
            }
            return FinishScratchList(mark);
        }
        catch
        {
            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
            throw;
        }
    }

    private GreenSyntaxNode ParseDefinitionTargetName(bool allowQualified, SyntaxKind definitionKind)
    {
        var kind = CurrentKind;
        var span = CurrentSpan;
        GreenSyntaxNode name;

        if (kind == SyntaxKind.QuotedIdentifierToken)
            name = CachedNode(SyntaxKind.QuotedName, Eat());
        else if (kind == SyntaxKind.BracketedIdentifierToken)
            name = CachedNode(SyntaxKind.BracketedName, Eat());
        else if (kind == SyntaxKind.IdentifierToken || (kind == SyntaxKind.TotalKeyword && AllowsTotalTarget(definitionKind)))
        {
            if (definitionKind == SyntaxKind.FunctionDefinition)
                return ParseName(out _, out _);

            name = CachedNode(SyntaxKind.IdentifierName, Eat());
        }
        else
        {
            return GreenFactory.Node(SyntaxKind.IdentifierName, InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.DefinitionNameExpected));
        }

        if (allowQualified && kind != SyntaxKind.BracketedIdentifierToken && CurrentKind == SyntaxKind.BracketedIdentifierToken)
            return CachedNode(SyntaxKind.QualifiedName, name, CachedNode(SyntaxKind.BracketedName, Eat()));

        // Standalone formula headers also use this parser but allow unqualified names.
        if (!_inDefineSection) return name;

        return definitionKind switch
        {
            SyntaxKind.MeasureDefinition or SyntaxKind.ColumnDefinition =>
                WithDiagnostic(name, DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected, span),
            SyntaxKind.TableDefinition when kind == SyntaxKind.BracketedIdentifierToken =>
                WithDiagnostic(name, DaxParserDiagnosticCodes.TableNameExpected, span),
            SyntaxKind.FunctionDefinition =>
                WithDiagnostic(name, DaxParserDiagnosticCodes.FunctionNameExpected, span),
            _ => name
        };
    }

    private bool AllowsTotalTarget(SyntaxKind definitionKind) => definitionKind switch
    {
        SyntaxKind.FunctionDefinition or SyntaxKind.TableDefinition or SyntaxKind.MParameterDefinition or
            SyntaxKind.FormulaDefinitionCompilationUnit => true,
        SyntaxKind.MeasureDefinition or SyntaxKind.ColumnDefinition => PeekKind(1) == SyntaxKind.BracketedIdentifierToken,
        _ => false
    };

    private GreenSyntaxNode ParseEvaluateStatement()
    {
        var savedResync = _resync;
        _resync = Resync.QueryStatement;
        try
        {
            var evaluateKeyword = Eat();
            var expression = ParseExpression();
            var visualShape = CurrentKind == SyntaxKind.WithKeyword ? ParseVisualShapeClause(insideEvaluate: true) : null;
            var orderBy = CurrentKind == SyntaxKind.OrderKeyword ? ParseOrderByClause() : null;
            var startAt = CurrentKind == SyntaxKind.StartKeyword ? ParseStartAtClause() : null;
            return GreenFactory.Node(SyntaxKind.EvaluateStatement, evaluateKeyword, expression, visualShape, orderBy, startAt);
        }
        finally
        {
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseOrderByClause()
    {
        var savedResync = _resync;
        _resync = Resync.QueryClauseList;
        _listDepth++;
        try
        {
            var orderKeyword = Eat();
            var byKeyword = Expect(SyntaxKind.ByKeyword, DaxParserDiagnosticCodes.ByExpected);
            var scratch = Scratch;
            var mark = scratch.Count;
            try
            {
                while (true)
                {
                    var expr = ParseExpression();
                    GreenToken? direction = null;
                    if (CurrentKind == SyntaxKind.IdentifierToken &&
                        (CurrentText.Equals("ASC", StringComparison.OrdinalIgnoreCase) ||
                         CurrentText.Equals("DESC", StringComparison.OrdinalIgnoreCase)))
                    {
                        direction = Eat();
                    }

                    scratch.Add(CachedNode(SyntaxKind.OrderByItem, expr, direction));

                    if (CurrentKind != SyntaxKind.CommaToken) break;
                    scratch.Add(Eat());
                }

                return CachedNode(SyntaxKind.OrderByClause, orderKeyword, byKeyword, FinishScratchList(mark));
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _listDepth--;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseStartAtClause()
    {
        var savedResync = _resync;
        _resync = Resync.QueryClauseList;
        _listDepth++;
        try
        {
            var startKeyword = Eat();
            var atKeyword = Expect(SyntaxKind.AtKeyword, DaxParserDiagnosticCodes.AtExpected);
            var scratch = Scratch;
            var mark = scratch.Count;
            try
            {
                while (true)
                {
                    scratch.Add(ParseExpression());
                    if (CurrentKind != SyntaxKind.CommaToken) break;
                    scratch.Add(Eat());
                }

                return GreenFactory.Node(SyntaxKind.StartAtClause, startKeyword, atKeyword, FinishScratchList(mark));
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _listDepth--;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseVisualShapeClause(bool insideEvaluate)
    {
        var savedResync = _resync;
        var savedVisualContext = _visualContext;
        _resync = Resync.VisualShape;
        try
        {
            var withKeyword = Eat();
            var visualKeyword = Expect(SyntaxKind.VisualKeyword, DaxParserDiagnosticCodes.VisualShapeKeywordExpected);
            var shapeKeyword = Expect(SyntaxKind.ShapeKeyword, DaxParserDiagnosticCodes.VisualShapeKeywordExpected);

            var scratch = Scratch;
            var mark = scratch.Count;
            GreenSyntaxNode? densify = null;
            try
            {
                while (!AtRealEof)
                {
                    var kind = CurrentKind;
                    if (kind == SyntaxKind.AxisKeyword)
                    {
                        scratch.Add(ParseVisualAxisClause());
                        continue;
                    }

                    if (kind == SyntaxKind.DensifyKeyword)
                    {
                        _visualContext = VisualContext.None;
                        _resync = Resync.QueryStatement;
                        densify = ParseVisualDensifyClause();
                        break;
                    }

                    if (kind is SyntaxKind.EvaluateKeyword or SyntaxKind.DefineKeyword) break;
                    if (insideEvaluate && kind is SyntaxKind.StartKeyword or SyntaxKind.OrderKeyword) break;
                    if (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword) break;

                    var before = _index;
                    SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                    if (_index == before)
                        SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.UnexpectedTokensSkipped, CurrentSpan);
                }

                return GreenFactory.Node(SyntaxKind.VisualShapeClause, withKeyword, visualKeyword, shapeKeyword, FinishScratchList(mark), densify);
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _visualContext = savedVisualContext;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseVisualAxisClause()
    {
        _visualContext = VisualContext.Items;
        var axisKeyword = Eat();
        var axisId = ParseVisualAxisId();
        var scratch = Scratch;
        var mark = scratch.Count;
        GreenSyntaxList clauseList;
        try
        {
            while (!AtRealEof)
            {
                if (CurrentKind == SyntaxKind.GroupKeyword)
                    scratch.Add(ParseVisualItemListClause(SyntaxKind.VisualGroupClause));
                else if (CurrentKind == SyntaxKind.TotalKeyword)
                    scratch.Add(ParseVisualItemListClause(SyntaxKind.VisualTotalClause));
                else
                    break;
            }
            clauseList = FinishScratchList(mark);
        }
        catch
        {
            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
            throw;
        }

        _visualContext = VisualContext.OrderBy;
        GreenSyntaxNode? orderBy = CurrentKind == SyntaxKind.OrderKeyword ? ParseOrderByClause() : null;

        GreenToken? blanksToken = null;
        GreenToken? blanksPosToken = null;
        if (IsBlanksClauseStart())
        {
            blanksToken = Eat();
            if (CurrentKind == SyntaxKind.IdentifierToken &&
                (CurrentText.Equals("FIRST", StringComparison.OrdinalIgnoreCase) ||
                 CurrentText.Equals("LAST", StringComparison.OrdinalIgnoreCase)))
            {
                blanksPosToken = Eat();
            }
        }

        return GreenFactory.Node(SyntaxKind.VisualAxisClause, axisKeyword, axisId, clauseList, orderBy, blanksToken, blanksPosToken);
    }

    private GreenSyntaxNode ParseVisualAxisId() => CurrentKind switch
    {
        SyntaxKind.IntegerLiteralToken or SyntaxKind.StringLiteralToken => GreenFactory.Node(SyntaxKind.LiteralExpression, Eat()),
        SyntaxKind.IdentifierToken => GreenFactory.Node(SyntaxKind.IdentifierName, Eat()),
        SyntaxKind.QuotedIdentifierToken => GreenFactory.Node(SyntaxKind.QuotedName, Eat()),
        _ => MissingExpression()
    };

    private GreenSyntaxNode ParseVisualItemListClause(SyntaxKind clauseKind)
    {
        var savedResync = _resync;
        _resync = Resync.QueryClauseList;
        _listDepth++;
        try
        {
            var keyword = Eat();
            var scratch = Scratch;
            var mark = scratch.Count;
            try
            {
                while (true)
                {
                    scratch.Add(ParseExpression());
                    if (CurrentKind != SyntaxKind.CommaToken) break;
                    scratch.Add(Eat());
                }

                return GreenFactory.Node(clauseKind, keyword, FinishScratchList(mark));
            }
            catch
            {
                if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
                throw;
            }
        }
        finally
        {
            _listDepth--;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseVisualDensifyClause()
    {
        var densifyKeyword = Eat();
        var columnName = ParseExpression();
        return GreenFactory.Node(SyntaxKind.VisualDensifyClause, densifyKeyword, columnName);
    }

    private GreenSyntaxNode ParseUnknownStatement()
    {
        var startPos = CurrentSpan.Start;
        var tokens = new List<GreenToken>();

        // Always consume at least one token to guarantee progress.
        tokens.Add(Eat());
        var endPos = _lastAcceptedEnd;

        while (!AtRealEof)
        {
            var kind = CurrentKind;
            if (kind == SyntaxKind.EvaluateKeyword || (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword))
                break;

            tokens.Add(Eat());
            endPos = _lastAcceptedEnd;
        }

        var diag = Diagnostic(DaxParserDiagnosticCodes.UnknownQueryStatement, TextSpan.FromBounds(startPos, endPos));
        return GreenFactory.Node(SyntaxKind.UnknownStatement, [diag], PollingList(tokens));
    }
}
