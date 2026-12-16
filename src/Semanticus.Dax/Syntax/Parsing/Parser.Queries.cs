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

            var statements = new List<GreenNode?>();
            var hasEvaluate = false;

            while (!AtRealEof)
            {
                if (CurrentKind == SyntaxKind.EvaluateKeyword)
                {
                    hasEvaluate = true;
                    statements.Add(ParseEvaluateStatement());
                }
                else
                {
                    statements.Add(ParseUnknownStatement());
                }
            }

            var endOfFile = Eat();
            IReadOnlyList<DaxDiagnostic>? rootDiags = !hasEvaluate && statements.Count == 0
                ? [Diagnostic(DaxParserDiagnosticCodes.EvaluateStatementExpected, InsertionSpan)]
                : null;

            return GreenFactory.Node(SyntaxKind.QueryCompilationUnit, rootDiags, defineSection, visualShape, PollingList(statements), endOfFile);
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
            var definitions = new List<GreenNode?>();

            while (!AtRealEof)
            {
                switch (CurrentKind)
                {
                    case SyntaxKind.MeasureKeyword:
                        definitions.Add(ParseNamedDefinition(SyntaxKind.MeasureDefinition, allowQualified: true));
                        break;
                    case SyntaxKind.ColumnKeyword:
                        definitions.Add(ParseNamedDefinition(SyntaxKind.ColumnDefinition, allowQualified: true));
                        break;
                    case SyntaxKind.TableKeyword:
                        definitions.Add(ParseNamedDefinition(SyntaxKind.TableDefinition, allowQualified: false));
                        break;
                    case SyntaxKind.VarKeyword:
                        definitions.Add(ParseQueryVariableDefinition());
                        break;
                    case SyntaxKind.FunctionKeyword:
                        definitions.Add(ParseFunctionDefinition());
                        break;
                    case SyntaxKind.IdentifierToken when IsContextualKeyword("MPARAMETER"):
                        definitions.Add(ParseNamedDefinition(SyntaxKind.MParameterDefinition, allowQualified: false));
                        break;
                    case SyntaxKind.IdentifierToken when IsContextualKeyword("ENTITY"):
                        definitions.Add(ParseNamedDefinition(SyntaxKind.EntityDefinition, allowQualified: false));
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
                            SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.UnexpectedTokensSkipped, CurrentRaw.Span);
                        break;
                }
            }

        done:
            return GreenFactory.Node(SyntaxKind.DefineSection, defineKeyword, PollingList(definitions));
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
        var name = ParseDefinitionTargetName(allowQualified, allowDotted: false);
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
        var name = ParseDefinitionTargetName(allowQualified: false, allowDotted: true);
        var equals = Expect(SyntaxKind.EqualsToken, DaxParserDiagnosticCodes.DefinitionEqualsExpected);
        var lambda = ParseLambda();
        var annotations = ParseDefinitionAnnotations();
        return GreenFactory.Node(SyntaxKind.FunctionDefinition, keyword, name, equals, lambda, annotations);
    }

    private GreenSyntaxList ParseDefinitionAnnotations()
    {
        if (!IsDefinitionAnnotationStart()) return GreenSyntaxList.Empty;

        var annotations = new List<GreenNode?>();
        while (IsDefinitionAnnotationStart())
        {
            var nameToken = Eat();
            var equalsToken = Eat();
            var valueExpr = ParseExpression();
            annotations.Add(GreenFactory.Node(SyntaxKind.DefinitionAnnotation, nameToken, equalsToken, valueExpr));
        }
        return PollingList(annotations);
    }

    private GreenSyntaxNode ParseDefinitionTargetName(bool allowQualified, bool allowDotted)
    {
        var kind = CurrentKind;

        if (kind == SyntaxKind.QuotedIdentifierToken)
        {
            var quoted = GreenFactory.Node(SyntaxKind.QuotedName, Eat());
            return allowQualified && CurrentKind == SyntaxKind.BracketedIdentifierToken
                ? GreenFactory.Node(SyntaxKind.QualifiedName, quoted, GreenFactory.Node(SyntaxKind.BracketedName, Eat()))
                : quoted;
        }

        if (kind == SyntaxKind.BracketedIdentifierToken)
            return GreenFactory.Node(SyntaxKind.BracketedName, Eat());

        if (kind == SyntaxKind.IdentifierToken)
        {
            if (allowDotted && PeekKind(1) == SyntaxKind.DotToken)
                return ParseName(out _, out _);

            var ident = GreenFactory.Node(SyntaxKind.IdentifierName, Eat());
            return allowQualified && CurrentKind == SyntaxKind.BracketedIdentifierToken
                ? GreenFactory.Node(SyntaxKind.QualifiedName, ident, GreenFactory.Node(SyntaxKind.BracketedName, Eat()))
                : ident;
        }

        return GreenFactory.Node(SyntaxKind.IdentifierName, InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.DefinitionNameExpected));
    }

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
            var items = new List<GreenNode>();
            var separators = new List<GreenToken>();

            while (true)
            {
                var expr = ParseExpression();
                GreenToken? direction = null;
                if (CurrentKind == SyntaxKind.IdentifierToken &&
                    (CurrentRaw.Text.Equals("ASC", StringComparison.OrdinalIgnoreCase) ||
                     CurrentRaw.Text.Equals("DESC", StringComparison.OrdinalIgnoreCase)))
                {
                    direction = Eat();
                }

                items.Add(GreenFactory.Node(SyntaxKind.OrderByItem, expr, direction));

                if (CurrentKind != SyntaxKind.CommaToken) break;
                separators.Add(Eat());
            }

            return GreenFactory.Node(SyntaxKind.OrderByClause, orderKeyword, byKeyword, PollingSeparatedList(items, separators));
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
            var values = new List<GreenNode>();
            var separators = new List<GreenToken>();

            while (true)
            {
                values.Add(ParseExpression());
                if (CurrentKind != SyntaxKind.CommaToken) break;
                separators.Add(Eat());
            }

            return GreenFactory.Node(SyntaxKind.StartAtClause, startKeyword, atKeyword, PollingSeparatedList(values, separators));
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
        var savedInVisualShape = _inVisualShape;
        _resync = Resync.VisualShape;
        _inVisualShape = true;
        try
        {
            var withKeyword = Eat();
            var visualKeyword = Expect(SyntaxKind.VisualKeyword, DaxParserDiagnosticCodes.VisualShapeKeywordExpected);
            var shapeKeyword = Expect(SyntaxKind.ShapeKeyword, DaxParserDiagnosticCodes.VisualShapeKeywordExpected);

            var axes = new List<GreenNode?>();
            GreenSyntaxNode? densify = null;

            while (!AtRealEof)
            {
                var kind = CurrentKind;
                if (kind == SyntaxKind.AxisKeyword)
                {
                    axes.Add(ParseVisualAxisClause());
                    continue;
                }

                if (kind == SyntaxKind.DensifyKeyword)
                {
                    densify = ParseVisualDensifyClause();
                    break;
                }

                if (kind is SyntaxKind.EvaluateKeyword or SyntaxKind.DefineKeyword) break;
                if (insideEvaluate && kind is SyntaxKind.StartKeyword or SyntaxKind.OrderKeyword) break;
                if (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword) break;

                var before = _index;
                SkipUnexpectedTokens(DaxParserDiagnosticCodes.UnexpectedTokensSkipped);
                if (_index == before)
                    SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.UnexpectedTokensSkipped, CurrentRaw.Span);
            }

            return GreenFactory.Node(SyntaxKind.VisualShapeClause, withKeyword, visualKeyword, shapeKeyword, PollingList(axes), densify);
        }
        finally
        {
            _inVisualShape = savedInVisualShape;
            _resync = savedResync;
        }
    }

    private GreenSyntaxNode ParseVisualAxisClause()
    {
        var axisKeyword = Eat();
        var axisId = ParseVisualAxisId();
        var clauses = new List<GreenNode?>();

        while (!AtRealEof)
        {
            if (CurrentKind == SyntaxKind.GroupKeyword)
                clauses.Add(ParseVisualItemListClause(SyntaxKind.VisualGroupClause));
            else if (CurrentKind == SyntaxKind.TotalKeyword)
                clauses.Add(ParseVisualItemListClause(SyntaxKind.VisualTotalClause));
            else
                break;
        }

        GreenSyntaxNode? orderBy = CurrentKind == SyntaxKind.OrderKeyword ? ParseOrderByClause() : null;

        GreenToken? blanksToken = null;
        GreenToken? blanksPosToken = null;
        if (IsBlanksClauseStart())
        {
            blanksToken = Eat();
            if (CurrentKind == SyntaxKind.IdentifierToken &&
                (CurrentRaw.Text.Equals("FIRST", StringComparison.OrdinalIgnoreCase) ||
                 CurrentRaw.Text.Equals("LAST", StringComparison.OrdinalIgnoreCase)))
            {
                blanksPosToken = Eat();
            }
        }

        return GreenFactory.Node(SyntaxKind.VisualAxisClause, axisKeyword, axisId, PollingList(clauses), orderBy, blanksToken, blanksPosToken);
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
            var items = new List<GreenNode>();
            var separators = new List<GreenToken>();

            while (true)
            {
                items.Add(ParseExpression());
                if (CurrentKind != SyntaxKind.CommaToken) break;
                separators.Add(Eat());
            }

            return GreenFactory.Node(clauseKind, keyword, PollingSeparatedList(items, separators));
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
        var startPos = CurrentRaw.Span.Start;
        var tokens = new List<GreenToken>();

        // Always consume at least one token to guarantee progress.
        tokens.Add(Eat());
        var endPos = _lastAccepted!.Span.End;

        while (!AtRealEof)
        {
            var kind = CurrentKind;
            if (kind == SyntaxKind.EvaluateKeyword || (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword))
                break;

            tokens.Add(Eat());
            endPos = _lastAccepted!.Span.End;
        }

        var diag = Diagnostic(DaxParserDiagnosticCodes.UnknownQueryStatement, TextSpan.FromBounds(startPos, endPos));
        return GreenFactory.Node(SyntaxKind.UnknownStatement, [diag], PollingList(tokens));
    }
}
