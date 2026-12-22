namespace Semanticus.Dax.Syntax;

/// <summary>
/// Syntax rewriter returning the original node when no child changed, preserving identity, trivia, and diagnostics.
/// Flattens deep left-associative binary expression chains (deeper than 32) iteratively without reflection unless
/// a subclass opts out by overriding <see cref="FlattenBinarySpine"/> to return <see langword="false"/>.
/// </summary>
public abstract class DaxSyntaxRewriter : DaxSyntaxVisitor<SyntaxNode?>
{
    private const int BinarySpineFlattenThreshold = 32;

    private readonly bool _visitIntoStructuredTrivia;
    private int _binaryDepth;
    private Stack<BinaryExpressionSyntax>? _binarySpine;

    /// <summary>Initializes a new syntax rewriter.</summary>
    protected DaxSyntaxRewriter(bool visitIntoStructuredTrivia = false)
    {
        _visitIntoStructuredTrivia = visitIntoStructuredTrivia;
    }

    /// <summary>Whether the rewriter descends into structured trivia nodes attached to tokens.</summary>
    protected bool VisitIntoStructuredTrivia => _visitIntoStructuredTrivia;

    /// <summary>
    /// Whether deep left-associative <see cref="BinaryExpressionSyntax"/> chains (deeper than 32)
    /// are flattened iteratively without recursing through <c>Visit</c> or <c>VisitBinaryExpression</c>
    /// for inner spine nodes. Override to return <see langword="false"/> if a subclass overrides
    /// <see cref="DaxSyntaxVisitor{TResult}.Visit"/> or <see cref="VisitBinaryExpression"/> and requires
    /// every inner binary node to dispatch through that override.
    /// </summary>
    protected virtual bool FlattenBinarySpine => true;

    public virtual SyntaxToken VisitToken(SyntaxToken token)
    {
        if (!_visitIntoStructuredTrivia || token.Green is null) return token;
        var leading = VisitTriviaList(token.LeadingTrivia);
        var trailing = VisitTriviaList(token.TrailingTrivia);
        if (leading is null && trailing is null) return token;
        if (leading is not null) token = token.WithLeadingTrivia(leading);
        if (trailing is not null) token = token.WithTrailingTrivia(trailing);
        return token;
    }

    public virtual SyntaxTrivia VisitTrivia(SyntaxTrivia trivia)
    {
        if (!_visitIntoStructuredTrivia || !trivia.HasStructure) return trivia;
        var structure = trivia.GetStructure();
        if (structure is null) return trivia;
        var visited = Visit(structure);
        if (visited is null || ReferenceEquals(visited.Green, structure.Green)) return trivia;
        return new SyntaxTrivia(new Green.GreenTrivia(trivia.Kind, visited.Green, null), default, 0, null);
    }

    private List<SyntaxTrivia>? VisitTriviaList(SyntaxTriviaList list)
    {
        var count = list.Count;
        if (count == 0) return null;

        List<SyntaxTrivia>? rewritten = null;
        var index = 0;
        foreach (var item in list)
        {
            var visited = VisitTrivia(item);
            if (rewritten is null && !ReferenceEquals(visited.Green, item.Green))
            {
                rewritten = new List<SyntaxTrivia>(count);
                var backfill = 0;
                foreach (var prior in list)
                {
                    if (backfill++ >= index) break;
                    rewritten.Add(prior);
                }
            }
            rewritten?.Add(visited);
            index++;
        }
        return rewritten;
    }

    public virtual SyntaxList<TNode> VisitList<TNode>(SyntaxList<TNode> list) where TNode : SyntaxNode
    {
        var count = list.Count;
        if (count == 0) return list;

        var green = list.Green;
        var position = list.Position;
        List<TNode>? rewritten = null;

        for (var i = 0; i < count; i++)
        {
            var item = list.GetNodeAt(i, position);
            position += green.GetSlot(i)!.FullWidth;

            var visited = Visit(item) as TNode;
            if (rewritten is null && (visited is null || !ReferenceEquals(visited.Green, item.Green)))
            {
                rewritten = new List<TNode>(count);
                var backfillPos = list.Position;
                for (var j = 0; j < i; j++)
                {
                    rewritten.Add(list.GetNodeAt(j, backfillPos));
                    backfillPos += green.GetSlot(j)!.FullWidth;
                }
            }
            if (rewritten is not null && visited is not null) rewritten.Add(visited);
        }
        return rewritten is null ? list : SyntaxList<TNode>.Create(rewritten);
    }

    public virtual SeparatedSyntaxList<TNode> VisitList<TNode>(SeparatedSyntaxList<TNode> list) where TNode : SyntaxNode
    {
        var count = list.Count;
        if (count == 0) return list;

        var sepCount = list.SeparatorCount;
        var green = list.Green;
        var position = list.Position;
        List<TNode>? items = null;
        List<SyntaxToken>? separators = null;

        for (var i = 0; i < count; i++)
        {
            var nodeSlot = i * 2;
            var item = list.GetNodeAtSlot(nodeSlot, position);
            position += green.GetSlot(nodeSlot)!.FullWidth;

            var visited = Visit(item) as TNode;
            if (items is null)
            {
                if (visited is null || !ReferenceEquals(visited.Green, item.Green))
                {
                    items = new List<TNode>(count);
                    separators = new List<SyntaxToken>(sepCount);
                    var backfillPos = list.Position;
                    for (var j = 0; j < i; j++)
                    {
                        var js = j * 2;
                        items.Add(list.GetNodeAtSlot(js, backfillPos));
                        backfillPos += green.GetSlot(js)!.FullWidth;
                        if (j < sepCount)
                        {
                            separators.Add(list.GetSeparatorAtSlot(js + 1, backfillPos));
                            backfillPos += green.GetSlot(js + 1)!.FullWidth;
                        }
                    }
                    if (visited is not null) items.Add(visited);
                }
            }
            else if (visited is not null)
            {
                items.Add(visited);
            }

            if (i >= sepCount) continue;
            var sepSlot = nodeSlot + 1;
            var sepPos = position;
            position += green.GetSlot(sepSlot)!.FullWidth;

            if (visited is null) continue;

            var separator = list.GetSeparatorAtSlot(sepSlot, sepPos);
            var visitedSeparator = VisitToken(separator);
            if (items is null)
            {
                if (visitedSeparator != separator)
                {
                    items = new List<TNode>(count);
                    separators = new List<SyntaxToken>(sepCount);
                    var backfillPos = list.Position;
                    for (var j = 0; j < i; j++)
                    {
                        var js = j * 2;
                        items.Add(list.GetNodeAtSlot(js, backfillPos));
                        backfillPos += green.GetSlot(js)!.FullWidth;
                        separators.Add(list.GetSeparatorAtSlot(js + 1, backfillPos));
                        backfillPos += green.GetSlot(js + 1)!.FullWidth;
                    }
                    items.Add(item);
                    separators.Add(visitedSeparator);
                }
            }
            else
            {
                separators!.Add(visitedSeparator);
            }
        }

        if (items is null) return list;

        while (separators!.Count > 0 && separators.Count >= items.Count && items.Count < count)
            separators.RemoveAt(separators.Count - 1);

        return SeparatedSyntaxList<TNode>.Create(items, separators);
    }

    public virtual SyntaxTokenList VisitList(SyntaxTokenList list)
    {
        var count = list.Count;
        if (count == 0) return list;

        List<SyntaxToken>? tokens = null;
        var index = 0;
        foreach (var token in list)
        {
            var visited = VisitToken(token);
            if (tokens is null && visited != token)
            {
                tokens = new List<SyntaxToken>(count);
                var backfill = 0;
                foreach (var prior in list)
                {
                    if (backfill++ >= index) break;
                    tokens.Add(prior);
                }
            }
            tokens?.Add(visited);
            index++;
        }
        return tokens is null ? list : SyntaxTokenList.Create(tokens);
    }

    // Roots
    public override SyntaxNode? VisitExpressionCompilationUnit(ExpressionCompilationUnitSyntax node)
    {
        var eq = node.LeadingEqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var eof = node.EndOfFileToken;
        var visitedEof = VisitToken(eof);
        return visitedEq == eq && ReferenceEquals(visitedExpr, expr) && visitedEof == eof
            ? node
            : node.Update(visitedEq, visitedExpr, visitedEof);
    }

    public override SyntaxNode? VisitUdfBodyCompilationUnit(UdfBodyCompilationUnitSyntax node)
    {
        var lambda = node.Lambda;
        var visitedLambda = (LambdaExpressionSyntax)Visit(lambda)!;
        var eof = node.EndOfFileToken;
        var visitedEof = VisitToken(eof);
        return ReferenceEquals(visitedLambda, lambda) && visitedEof == eof
            ? node
            : node.Update(visitedLambda, visitedEof);
    }

    public override SyntaxNode? VisitQueryCompilationUnit(QueryCompilationUnitSyntax node)
    {
        var define = node.DefineSection;
        var visitedDefine = (DefineSectionSyntax?)Visit(define);
        var visualShape = node.VisualShape;
        var visitedShape = (VisualShapeClauseSyntax?)Visit(visualShape);
        var statements = node.Statements;
        var visitedStatements = VisitList(statements);
        var eof = node.EndOfFileToken;
        var visitedEof = VisitToken(eof);
        return ReferenceEquals(visitedDefine, define) && ReferenceEquals(visitedShape, visualShape) &&
               ReferenceEquals(visitedStatements.Green, statements.Green) && visitedEof == eof
            ? node
            : node.Update(visitedDefine, visitedShape, visitedStatements, visitedEof);
    }

    public override SyntaxNode? VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node)
    {
        var eq = node.LeadingEqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var eof = node.EndOfFileToken;
        var visitedEof = VisitToken(eof);
        return visitedEq == eq && ReferenceEquals(visitedExpr, expr) && visitedEof == eof
            ? node
            : node.Update(visitedEq, visitedExpr, visitedEof);
    }

    public override SyntaxNode? VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node)
    {
        var kw = node.DefinitionKeyword;
        var visitedKw = VisitToken(kw);
        var target = node.TargetName;
        var visitedTarget = (NameSyntax?)Visit(target);
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var eof = node.EndOfFileToken;
        var visitedEof = VisitToken(eof);
        return visitedKw == kw && ReferenceEquals(visitedTarget, target) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && visitedEof == eof
            ? node
            : node.Update(visitedKw, visitedTarget, visitedEq, visitedExpr, visitedEof);
    }

    // Queries & definitions
    public override SyntaxNode? VisitDefineSection(DefineSectionSyntax node)
    {
        var kw = node.DefineKeyword;
        var visitedKw = VisitToken(kw);
        var defs = node.Definitions;
        var visitedDefs = VisitList(defs);
        return visitedKw == kw && ReferenceEquals(visitedDefs.Green, defs.Green)
            ? node
            : node.Update(visitedKw, visitedDefs);
    }

    public override SyntaxNode? VisitDefinitionAnnotation(DefinitionAnnotationSyntax node)
    {
        var name = node.NameToken;
        var visitedName = VisitToken(name);
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var val = node.Value;
        var visitedVal = (ExpressionSyntax)Visit(val)!;
        return visitedName == name && visitedEq == eq && ReferenceEquals(visitedVal, val)
            ? node
            : node.Update(visitedName, visitedEq, visitedVal);
    }

    public override SyntaxNode? VisitMeasureDefinition(MeasureDefinitionSyntax node)
    {
        var kw = node.MeasureKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedExpr, visitedAnnotations);
    }

    public override SyntaxNode? VisitColumnDefinition(ColumnDefinitionSyntax node)
    {
        var kw = node.ColumnKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedExpr, visitedAnnotations);
    }

    public override SyntaxNode? VisitTableDefinition(TableDefinitionSyntax node)
    {
        var kw = node.TableKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedExpr, visitedAnnotations);
    }

    public override SyntaxNode? VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node)
    {
        var kw = node.VarKeyword;
        var visitedKw = VisitToken(kw);
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var init = node.Initializer;
        var visitedInit = (ExpressionSyntax)Visit(init)!;
        return visitedKw == kw && visitedId == id && visitedEq == eq && ReferenceEquals(visitedInit, init)
            ? node
            : node.Update(visitedKw, visitedId, visitedEq, visitedInit);
    }

    public override SyntaxNode? VisitFunctionDefinition(FunctionDefinitionSyntax node)
    {
        var kw = node.FunctionKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var lambda = node.Lambda;
        var visitedLambda = (LambdaExpressionSyntax)Visit(lambda)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedLambda, lambda) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedLambda, visitedAnnotations);
    }

    public override SyntaxNode? VisitMParameterDefinition(MParameterDefinitionSyntax node)
    {
        var kw = node.MParameterKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedExpr, visitedAnnotations);
    }

    public override SyntaxNode? VisitEntityDefinition(EntityDefinitionSyntax node)
    {
        var kw = node.EntityKeyword;
        var visitedKw = VisitToken(kw);
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var annotations = node.Annotations;
        var visitedAnnotations = VisitList(annotations);
        return visitedKw == kw && ReferenceEquals(visitedName, name) && visitedEq == eq &&
               ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedAnnotations.Green, annotations.Green)
            ? node
            : node.Update(visitedKw, visitedName, visitedEq, visitedExpr, visitedAnnotations);
    }

    public override SyntaxNode? VisitEvaluateStatement(EvaluateStatementSyntax node)
    {
        var kw = node.EvaluateKeyword;
        var visitedKw = VisitToken(kw);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var shape = node.VisualShape;
        var visitedShape = (VisualShapeClauseSyntax?)Visit(shape);
        var orderBy = node.OrderBy;
        var visitedOrderBy = (OrderByClauseSyntax?)Visit(orderBy);
        var startAt = node.StartAt;
        var visitedStartAt = (StartAtClauseSyntax?)Visit(startAt);
        return visitedKw == kw && ReferenceEquals(visitedExpr, expr) && ReferenceEquals(visitedShape, shape) &&
               ReferenceEquals(visitedOrderBy, orderBy) && ReferenceEquals(visitedStartAt, startAt)
            ? node
            : node.Update(visitedKw, visitedExpr, visitedShape, visitedOrderBy, visitedStartAt);
    }

    public override SyntaxNode? VisitOrderByClause(OrderByClauseSyntax node)
    {
        var order = node.OrderKeyword;
        var visitedOrder = VisitToken(order);
        var by = node.ByKeyword;
        var visitedBy = VisitToken(by);
        var items = node.Items;
        var visitedItems = VisitList(items);
        return visitedOrder == order && visitedBy == by && ReferenceEquals(visitedItems.Green, items.Green)
            ? node
            : node.Update(visitedOrder, visitedBy, visitedItems);
    }

    public override SyntaxNode? VisitOrderByItem(OrderByItemSyntax node)
    {
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var dir = node.DirectionToken;
        var visitedDir = VisitToken(dir);
        return ReferenceEquals(visitedExpr, expr) && visitedDir == dir
            ? node
            : node.Update(visitedExpr, visitedDir);
    }

    public override SyntaxNode? VisitStartAtClause(StartAtClauseSyntax node)
    {
        var start = node.StartKeyword;
        var visitedStart = VisitToken(start);
        var at = node.AtKeyword;
        var visitedAt = VisitToken(at);
        var values = node.Values;
        var visitedValues = VisitList(values);
        return visitedStart == start && visitedAt == at && ReferenceEquals(visitedValues.Green, values.Green)
            ? node
            : node.Update(visitedStart, visitedAt, visitedValues);
    }

    public override SyntaxNode? VisitVisualShapeClause(VisualShapeClauseSyntax node)
    {
        var with = node.WithKeyword;
        var visitedWith = VisitToken(with);
        var visual = node.VisualKeyword;
        var visitedVisual = VisitToken(visual);
        var shape = node.ShapeKeyword;
        var visitedShape = VisitToken(shape);
        var axes = node.Axes;
        var visitedAxes = VisitList(axes);
        var densify = node.Densify;
        var visitedDensify = (VisualDensifyClauseSyntax?)Visit(densify);
        return visitedWith == with && visitedVisual == visual && visitedShape == shape &&
               ReferenceEquals(visitedAxes.Green, axes.Green) && ReferenceEquals(visitedDensify, densify)
            ? node
            : node.Update(visitedWith, visitedVisual, visitedShape, visitedAxes, visitedDensify);
    }

    public override SyntaxNode? VisitVisualAxisClause(VisualAxisClauseSyntax node)
    {
        var axis = node.AxisKeyword;
        var visitedAxis = VisitToken(axis);
        var axisId = node.AxisId;
        var visitedAxisId = (ExpressionSyntax)Visit(axisId)!;
        var clauses = node.Clauses;
        var visitedClauses = VisitList(clauses);
        var orderBy = node.OrderBy;
        var visitedOrderBy = (OrderByClauseSyntax?)Visit(orderBy);
        var blanks = node.BlanksToken;
        var visitedBlanks = VisitToken(blanks);
        var blanksPos = node.BlanksPositionToken;
        var visitedBlanksPos = VisitToken(blanksPos);
        return visitedAxis == axis && ReferenceEquals(visitedAxisId, axisId) &&
               ReferenceEquals(visitedClauses.Green, clauses.Green) && ReferenceEquals(visitedOrderBy, orderBy) &&
               visitedBlanks == blanks && visitedBlanksPos == blanksPos
            ? node
            : node.Update(visitedAxis, visitedAxisId, visitedClauses, visitedOrderBy, visitedBlanks, visitedBlanksPos);
    }

    public override SyntaxNode? VisitVisualGroupClause(VisualGroupClauseSyntax node)
    {
        var kw = node.GroupKeyword;
        var visitedKw = VisitToken(kw);
        var items = node.Items;
        var visitedItems = VisitList(items);
        return visitedKw == kw && ReferenceEquals(visitedItems.Green, items.Green)
            ? node
            : node.Update(visitedKw, visitedItems);
    }

    public override SyntaxNode? VisitVisualTotalClause(VisualTotalClauseSyntax node)
    {
        var kw = node.TotalKeyword;
        var visitedKw = VisitToken(kw);
        var items = node.Items;
        var visitedItems = VisitList(items);
        return visitedKw == kw && ReferenceEquals(visitedItems.Green, items.Green)
            ? node
            : node.Update(visitedKw, visitedItems);
    }

    public override SyntaxNode? VisitVisualDensifyClause(VisualDensifyClauseSyntax node)
    {
        var kw = node.DensifyKeyword;
        var visitedKw = VisitToken(kw);
        var col = node.ColumnName;
        var visitedCol = (ExpressionSyntax)Visit(col)!;
        return visitedKw == kw && ReferenceEquals(visitedCol, col)
            ? node
            : node.Update(visitedKw, visitedCol);
    }

    // Expressions
    public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
    {
        var open = node.OpenParenToken;
        var visitedOpen = VisitToken(open);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        var close = node.CloseParenToken;
        var visitedClose = VisitToken(close);
        return visitedOpen == open && ReferenceEquals(visitedExpr, expr) && visitedClose == close
            ? node
            : node.Update(visitedOpen, visitedExpr, visitedClose);
    }

    public override SyntaxNode? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
    {
        var op = node.OperatorToken;
        var visitedOp = VisitToken(op);
        var operand = node.Operand;
        var visitedOperand = (ExpressionSyntax)Visit(operand)!;
        return visitedOp == op && ReferenceEquals(visitedOperand, operand)
            ? node
            : node.Update(visitedOp, visitedOperand);
    }

    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        var left = node.Left;
        if (left is BinaryExpressionSyntax)
            return VisitChainedBinaryExpression(node, left);

        var visitedLeft = (ExpressionSyntax)Visit(left)!;
        var op = node.OperatorToken;
        var visitedOp = VisitToken(op);
        var right = node.Right;
        var visitedRight = (ExpressionSyntax)Visit(right)!;
        return ReferenceEquals(visitedLeft, left) && visitedOp == op && ReferenceEquals(visitedRight, right)
            ? node
            : node.Update(visitedLeft, visitedOp, visitedRight);
    }

    private SyntaxNode VisitChainedBinaryExpression(BinaryExpressionSyntax node, ExpressionSyntax left)
    {
        if (_binaryDepth >= BinarySpineFlattenThreshold && FlattenBinarySpine)
            return RewriteBinarySpine(node);

        _binaryDepth++;
        try
        {
            var visitedLeft = (ExpressionSyntax)Visit(left)!;
            var op = node.OperatorToken;
            var visitedOp = VisitToken(op);
            var right = node.Right;
            var visitedRight = (ExpressionSyntax)Visit(right)!;
            return ReferenceEquals(visitedLeft, left) && visitedOp == op && ReferenceEquals(visitedRight, right)
                ? node
                : node.Update(visitedLeft, visitedOp, visitedRight);
        }
        finally
        {
            _binaryDepth--;
        }
    }

    private ExpressionSyntax RewriteBinarySpine(BinaryExpressionSyntax node)
    {
        var spine = _binarySpine ??= new Stack<BinaryExpressionSyntax>(64);
        var baseCount = spine.Count;
        try
        {
            var current = node;
            while (current.Left is BinaryExpressionSyntax leftBinary)
            {
                spine.Push(current);
                current = leftBinary;
            }

            var cLeft = current.Left;
            var visitedCLeft = (ExpressionSyntax)Visit(cLeft)!;
            var cOp = current.OperatorToken;
            var visitedCOp = VisitToken(cOp);
            var cRight = current.Right;
            var visitedCRight = (ExpressionSyntax)Visit(cRight)!;
            ExpressionSyntax acc = ReferenceEquals(visitedCLeft, cLeft) && visitedCOp == cOp && ReferenceEquals(visitedCRight, cRight)
                ? current
                : current.Update(visitedCLeft, visitedCOp, visitedCRight);

            while (spine.Count > baseCount)
            {
                var parent = spine.Pop();
                var pOp = parent.OperatorToken;
                var visitedPOp = VisitToken(pOp);
                var pRight = parent.Right;
                var visitedPRight = (ExpressionSyntax)Visit(pRight)!;
                acc = ReferenceEquals(acc, parent.Left) && visitedPOp == pOp && ReferenceEquals(visitedPRight, pRight)
                    ? parent
                    : parent.Update(acc, visitedPOp, visitedPRight);
            }

            return acc;
        }
        finally
        {
            while (spine.Count > baseCount) spine.Pop();
        }
    }

    public override SyntaxNode? VisitMembershipExpression(MembershipExpressionSyntax node)
    {
        var left = node.Left;
        var visitedLeft = (ExpressionSyntax)Visit(left)!;
        var inKw = node.InKeyword;
        var visitedIn = VisitToken(inKw);
        var right = node.Right;
        var visitedRight = (ExpressionSyntax)Visit(right)!;
        return ReferenceEquals(visitedLeft, left) && visitedIn == inKw && ReferenceEquals(visitedRight, right)
            ? node
            : node.Update(visitedLeft, visitedIn, visitedRight);
    }

    public override SyntaxNode? VisitVariationExpression(VariationExpressionSyntax node)
        => node.Update((QualifiedNameSyntax)Visit(node.Column)!, VisitToken(node.DotToken), (BracketedNameSyntax)Visit(node.Variation)!);

    public override SyntaxNode? VisitCallExpression(CallExpressionSyntax node)
    {
        var name = node.Name;
        var visitedName = (NameSyntax)Visit(name)!;
        var args = node.ArgumentList;
        var visitedArgs = (ArgumentListSyntax)Visit(args)!;
        return ReferenceEquals(visitedName, name) && ReferenceEquals(visitedArgs, args)
            ? node
            : node.Update(visitedName, visitedArgs);
    }

    public override SyntaxNode? VisitLiteralExpression(LiteralExpressionSyntax node)
    {
        var tok = node.Token;
        var visitedTok = VisitToken(tok);
        return visitedTok == tok ? node : node.Update(visitedTok);
    }

    public override SyntaxNode? VisitVariableExpression(VariableExpressionSyntax node)
    {
        var decls = node.Declarations;
        var visitedDecls = VisitList(decls);
        var ret = node.Return;
        var visitedRet = (ReturnClauseSyntax)Visit(ret)!;
        return ReferenceEquals(visitedDecls.Green, decls.Green) && ReferenceEquals(visitedRet, ret)
            ? node
            : node.Update(visitedDecls, visitedRet);
    }

    public override SyntaxNode? VisitTableConstructorExpression(TableConstructorExpressionSyntax node)
    {
        var open = node.OpenBraceToken;
        var visitedOpen = VisitToken(open);
        var elems = node.Elements;
        var visitedElems = VisitList(elems);
        var close = node.CloseBraceToken;
        var visitedClose = VisitToken(close);
        return visitedOpen == open && ReferenceEquals(visitedElems.Green, elems.Green) && visitedClose == close
            ? node
            : node.Update(visitedOpen, visitedElems, visitedClose);
    }

    public override SyntaxNode? VisitRowConstructorExpression(RowConstructorExpressionSyntax node)
    {
        var open = node.OpenParenToken;
        var visitedOpen = VisitToken(open);
        var fields = node.Fields;
        var visitedFields = VisitList(fields);
        var close = node.CloseParenToken;
        var visitedClose = VisitToken(close);
        return visitedOpen == open && ReferenceEquals(visitedFields.Green, fields.Green) && visitedClose == close
            ? node
            : node.Update(visitedOpen, visitedFields, visitedClose);
    }

    public override SyntaxNode? VisitLambdaExpression(LambdaExpressionSyntax node)
    {
        var parms = node.ParameterList;
        var visitedParms = (ParameterListSyntax)Visit(parms)!;
        var arrow = node.ArrowToken;
        var visitedArrow = VisitToken(arrow);
        var body = node.Body;
        var visitedBody = (ExpressionSyntax)Visit(body)!;
        return ReferenceEquals(visitedParms, parms) && visitedArrow == arrow && ReferenceEquals(visitedBody, body)
            ? node
            : node.Update(visitedParms, visitedArrow, visitedBody);
    }

    public override SyntaxNode? VisitMissingExpression(MissingExpressionSyntax node) => node;

    // Names
    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
    {
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        return visitedId == id ? node : node.Update(visitedId);
    }

    public override SyntaxNode? VisitQuotedName(QuotedNameSyntax node)
    {
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        return visitedId == id ? node : node.Update(visitedId);
    }

    public override SyntaxNode? VisitBracketedName(BracketedNameSyntax node)
    {
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        return visitedId == id ? node : node.Update(visitedId);
    }

    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
    {
        var qual = node.Qualifier;
        var visitedQual = (NameSyntax)Visit(qual)!;
        var name = node.Name;
        var visitedName = (BracketedNameSyntax)Visit(name)!;
        return ReferenceEquals(visitedQual, qual) && ReferenceEquals(visitedName, name)
            ? node
            : node.Update(visitedQual, visitedName);
    }

    public override SyntaxNode? VisitDottedName(DottedNameSyntax node)
    {
        var segs = node.Segments;
        var visitedSegs = VisitList(segs);
        return ReferenceEquals(visitedSegs.Green, segs.Green) ? node : node.Update(visitedSegs);
    }

    // Arguments
    public override SyntaxNode? VisitArgumentList(ArgumentListSyntax node)
    {
        var open = node.OpenParenToken;
        var visitedOpen = VisitToken(open);
        var args = node.Arguments;
        var visitedArgs = VisitList(args);
        var close = node.CloseParenToken;
        var visitedClose = VisitToken(close);
        return visitedOpen == open && ReferenceEquals(visitedArgs.Green, args.Green) && visitedClose == close
            ? node
            : node.Update(visitedOpen, visitedArgs, visitedClose);
    }

    public override SyntaxNode? VisitArgument(ArgumentSyntax node)
    {
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        return ReferenceEquals(visitedExpr, expr) ? node : node.Update(visitedExpr);
    }

    public override SyntaxNode? VisitOmittedArgument(OmittedArgumentSyntax node) => node;

    // Variables
    public override SyntaxNode? VisitVariableDeclaration(VariableDeclarationSyntax node)
    {
        var kw = node.VarKeyword;
        var visitedKw = VisitToken(kw);
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var init = node.Initializer;
        var visitedInit = (ExpressionSyntax)Visit(init)!;
        return visitedKw == kw && visitedId == id && visitedEq == eq && ReferenceEquals(visitedInit, init)
            ? node
            : node.Update(visitedKw, visitedId, visitedEq, visitedInit);
    }

    public override SyntaxNode? VisitReturnClause(ReturnClauseSyntax node)
    {
        var kw = node.ReturnKeyword;
        var visitedKw = VisitToken(kw);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        return visitedKw == kw && ReferenceEquals(visitedExpr, expr)
            ? node
            : node.Update(visitedKw, visitedExpr);
    }

    // UDF
    public override SyntaxNode? VisitParameterList(ParameterListSyntax node)
    {
        var open = node.OpenParenToken;
        var visitedOpen = VisitToken(open);
        var parms = node.Parameters;
        var visitedParms = VisitList(parms);
        var close = node.CloseParenToken;
        var visitedClose = VisitToken(close);
        return visitedOpen == open && ReferenceEquals(visitedParms.Green, parms.Green) && visitedClose == close
            ? node
            : node.Update(visitedOpen, visitedParms, visitedClose);
    }

    public override SyntaxNode? VisitParameter(ParameterSyntax node)
    {
        var id = node.Identifier;
        var visitedId = VisitToken(id);
        var typeClause = node.TypeClause;
        var visitedType = (ParameterTypeClauseSyntax?)Visit(typeClause);
        var def = node.Default;
        var visitedDef = (DefaultValueClauseSyntax?)Visit(def);
        return visitedId == id && ReferenceEquals(visitedType, typeClause) && ReferenceEquals(visitedDef, def)
            ? node
            : node.Update(visitedId, visitedType, visitedDef);
    }

    public override SyntaxNode? VisitParameterTypeClause(ParameterTypeClauseSyntax node)
    {
        var colon = node.ColonToken;
        var visitedColon = VisitToken(colon);
        var hints = node.Hints;
        var visitedHints = VisitList(hints);
        return visitedColon == colon && ReferenceEquals(visitedHints.Green, hints.Green)
            ? node
            : node.Update(visitedColon, visitedHints);
    }

    public override SyntaxNode? VisitTypeHint(TypeHintSyntax node)
    {
        var tok = node.Token;
        var visitedTok = VisitToken(tok);
        return visitedTok == tok ? node : node.Update(visitedTok);
    }

    public override SyntaxNode? VisitSubtypeHint(SubtypeHintSyntax node)
    {
        var tok = node.Token;
        var visitedTok = VisitToken(tok);
        return visitedTok == tok ? node : node.Update(visitedTok);
    }

    public override SyntaxNode? VisitPassingModeHint(PassingModeHintSyntax node)
    {
        var tok = node.Token;
        var visitedTok = VisitToken(tok);
        return visitedTok == tok ? node : node.Update(visitedTok);
    }

    public override SyntaxNode? VisitDefaultValueClause(DefaultValueClauseSyntax node)
    {
        var eq = node.EqualsToken;
        var visitedEq = VisitToken(eq);
        var expr = node.Expression;
        var visitedExpr = (ExpressionSyntax)Visit(expr)!;
        return visitedEq == eq && ReferenceEquals(visitedExpr, expr)
            ? node
            : node.Update(visitedEq, visitedExpr);
    }

    // Recovery
    public override SyntaxNode? VisitSkippedTokens(SkippedTokensSyntax node)
    {
        if (!_visitIntoStructuredTrivia) return node;
        var tokens = node.Tokens;
        var visitedTokens = VisitList(tokens);
        return ReferenceEquals(visitedTokens.Green, tokens.Green) ? node : node.Update(visitedTokens);
    }

    public override SyntaxNode? VisitUnknownStatement(UnknownStatementSyntax node)
    {
        var tokens = node.Tokens;
        var visitedTokens = VisitList(tokens);
        return ReferenceEquals(visitedTokens.Green, tokens.Green) ? node : node.Update(visitedTokens);
    }
}
