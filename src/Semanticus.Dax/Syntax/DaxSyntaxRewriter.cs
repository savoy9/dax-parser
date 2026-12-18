using System.Diagnostics.CodeAnalysis;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Syntax rewriter returning the original node when no child changed, preserving identity, trivia, and diagnostics.
/// Flattens deep left-associative binary expression chains unless a subclass overrides
/// <see cref="VisitBinaryExpression"/> or <see cref="DaxSyntaxVisitor{TResult}.Visit"/> and needs every callback.
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)]
public abstract class DaxSyntaxRewriter : DaxSyntaxVisitor<SyntaxNode?>
{
    private readonly bool _visitIntoStructuredTrivia;
    private readonly bool _canFlattenBinarySpine;

    /// <summary>Initializes a new syntax rewriter.</summary>
    protected DaxSyntaxRewriter(bool visitIntoStructuredTrivia = false)
    {
        _visitIntoStructuredTrivia = visitIntoStructuredTrivia;
        // PublicMethods keeps these override checks valid on the runtime type after trimming.
        var type = GetType();
        _canFlattenBinarySpine =
            type.GetMethod(nameof(VisitBinaryExpression))?.DeclaringType == typeof(DaxSyntaxRewriter) &&
            type.GetMethod(nameof(Visit))?.DeclaringType == typeof(DaxSyntaxVisitor<SyntaxNode?>);
    }

    /// <summary>Whether the rewriter descends into structured trivia nodes attached to tokens.</summary>
    protected bool VisitIntoStructuredTrivia => _visitIntoStructuredTrivia;

    public virtual SyntaxToken VisitToken(SyntaxToken token)
    {
        if (!_visitIntoStructuredTrivia || token.Green is null) return token;
        var leading = VisitTriviaList(token.LeadingTrivia, out var leadingChanged);
        var trailing = VisitTriviaList(token.TrailingTrivia, out var trailingChanged);
        if (!leadingChanged && !trailingChanged) return token;
        if (leadingChanged) token = token.WithLeadingTrivia(leading);
        if (trailingChanged) token = token.WithTrailingTrivia(trailing);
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

    private List<SyntaxTrivia> VisitTriviaList(SyntaxTriviaList list, out bool changed)
    {
        changed = false;
        if (list.Count == 0) return new List<SyntaxTrivia>();
        var result = new List<SyntaxTrivia>(list.Count);
        foreach (var item in list)
        {
            var visited = VisitTrivia(item);
            if (!ReferenceEquals(visited.Green, item.Green)) changed = true;
            result.Add(visited);
        }
        return result;
    }

    public virtual SyntaxList<TNode> VisitList<TNode>(SyntaxList<TNode> list) where TNode : SyntaxNode
    {
        List<TNode>? rewritten = null;
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            var visited = Visit(item) as TNode;
            if (rewritten is null && (visited is null || !ReferenceEquals(visited.Green, item.Green)))
            {
                rewritten = new List<TNode>(list.Count);
                for (var j = 0; j < i; j++) rewritten.Add(list[j]);
            }
            if (rewritten is not null && visited is not null) rewritten.Add(visited);
        }
        return rewritten is null ? list : SyntaxList<TNode>.Create(rewritten);
    }

    public virtual SeparatedSyntaxList<TNode> VisitList<TNode>(SeparatedSyntaxList<TNode> list) where TNode : SyntaxNode
    {
        var changed = false;
        var items = new List<TNode>(list.Count);
        var separators = new List<SyntaxToken>(list.SeparatorCount);

        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            var visited = Visit(item) as TNode;
            if (visited is null) { changed = true; continue; }
            if (!ReferenceEquals(visited.Green, item.Green)) changed = true;
            items.Add(visited);

            if (i >= list.SeparatorCount) continue;
            var separator = list.GetSeparator(i);
            var visitedSeparator = VisitToken(separator);
            if (visitedSeparator != separator) changed = true;
            separators.Add(visitedSeparator);
        }

        while (separators.Count > 0 && separators.Count >= items.Count && items.Count < list.Count)
            separators.RemoveAt(separators.Count - 1);

        return changed ? SeparatedSyntaxList<TNode>.Create(items, separators) : list;
    }

    public virtual SyntaxTokenList VisitList(SyntaxTokenList list)
    {
        var changed = false;
        var tokens = new List<SyntaxToken>(list.Count);
        foreach (var token in list)
        {
            var visited = VisitToken(token);
            if (visited != token) changed = true;
            tokens.Add(visited);
        }
        return changed ? SyntaxTokenList.Create(tokens) : list;
    }

    // Roots
    public override SyntaxNode? VisitExpressionCompilationUnit(ExpressionCompilationUnitSyntax node)
        => node.Update(VisitToken(node.LeadingEqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitToken(node.EndOfFileToken));

    public override SyntaxNode? VisitUdfBodyCompilationUnit(UdfBodyCompilationUnitSyntax node)
        => node.Update((LambdaExpressionSyntax)Visit(node.Lambda)!, VisitToken(node.EndOfFileToken));

    public override SyntaxNode? VisitQueryCompilationUnit(QueryCompilationUnitSyntax node)
        => node.Update((DefineSectionSyntax?)Visit(node.DefineSection), (VisualShapeClauseSyntax?)Visit(node.VisualShape), VisitList(node.Statements), VisitToken(node.EndOfFileToken));

    public override SyntaxNode? VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node)
        => node.Update(VisitToken(node.LeadingEqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitToken(node.EndOfFileToken));

    public override SyntaxNode? VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node)
        => node.Update(VisitToken(node.DefinitionKeyword), (NameSyntax?)Visit(node.TargetName), VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitToken(node.EndOfFileToken));

    // Queries & definitions
    public override SyntaxNode? VisitDefineSection(DefineSectionSyntax node)
        => node.Update(VisitToken(node.DefineKeyword), VisitList(node.Definitions));

    public override SyntaxNode? VisitDefinitionAnnotation(DefinitionAnnotationSyntax node)
        => node.Update(VisitToken(node.NameToken), VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Value)!);

    public override SyntaxNode? VisitMeasureDefinition(MeasureDefinitionSyntax node)
        => node.Update(VisitToken(node.MeasureKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitColumnDefinition(ColumnDefinitionSyntax node)
        => node.Update(VisitToken(node.ColumnKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitTableDefinition(TableDefinitionSyntax node)
        => node.Update(VisitToken(node.TableKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node)
        => node.Update(VisitToken(node.VarKeyword), VisitToken(node.Identifier), VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Initializer)!);

    public override SyntaxNode? VisitFunctionDefinition(FunctionDefinitionSyntax node)
        => node.Update(VisitToken(node.FunctionKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (LambdaExpressionSyntax)Visit(node.Lambda)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitMParameterDefinition(MParameterDefinitionSyntax node)
        => node.Update(VisitToken(node.MParameterKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitEntityDefinition(EntityDefinitionSyntax node)
        => node.Update(VisitToken(node.EntityKeyword), (NameSyntax)Visit(node.Name)!, VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!, VisitList(node.Annotations));

    public override SyntaxNode? VisitEvaluateStatement(EvaluateStatementSyntax node)
        => node.Update(VisitToken(node.EvaluateKeyword), (ExpressionSyntax)Visit(node.Expression)!, (VisualShapeClauseSyntax?)Visit(node.VisualShape), (OrderByClauseSyntax?)Visit(node.OrderBy), (StartAtClauseSyntax?)Visit(node.StartAt));

    public override SyntaxNode? VisitOrderByClause(OrderByClauseSyntax node)
        => node.Update(VisitToken(node.OrderKeyword), VisitToken(node.ByKeyword), VisitList(node.Items));

    public override SyntaxNode? VisitOrderByItem(OrderByItemSyntax node)
        => node.Update((ExpressionSyntax)Visit(node.Expression)!, VisitToken(node.DirectionToken));

    public override SyntaxNode? VisitStartAtClause(StartAtClauseSyntax node)
        => node.Update(VisitToken(node.StartKeyword), VisitToken(node.AtKeyword), VisitList(node.Values));

    public override SyntaxNode? VisitVisualShapeClause(VisualShapeClauseSyntax node)
        => node.Update(VisitToken(node.WithKeyword), VisitToken(node.VisualKeyword), VisitToken(node.ShapeKeyword), VisitList(node.Axes), (VisualDensifyClauseSyntax?)Visit(node.Densify));

    public override SyntaxNode? VisitVisualAxisClause(VisualAxisClauseSyntax node)
        => node.Update(VisitToken(node.AxisKeyword), (ExpressionSyntax)Visit(node.AxisId)!, VisitList(node.Clauses), (OrderByClauseSyntax?)Visit(node.OrderBy), VisitToken(node.BlanksToken), VisitToken(node.BlanksPositionToken));

    public override SyntaxNode? VisitVisualGroupClause(VisualGroupClauseSyntax node)
        => node.Update(VisitToken(node.GroupKeyword), VisitList(node.Items));

    public override SyntaxNode? VisitVisualTotalClause(VisualTotalClauseSyntax node)
        => node.Update(VisitToken(node.TotalKeyword), VisitList(node.Items));

    public override SyntaxNode? VisitVisualDensifyClause(VisualDensifyClauseSyntax node)
        => node.Update(VisitToken(node.DensifyKeyword), (ExpressionSyntax)Visit(node.ColumnName)!);

    // Expressions
    public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
        => node.Update(VisitToken(node.OpenParenToken), (ExpressionSyntax)Visit(node.Expression)!, VisitToken(node.CloseParenToken));

    public override SyntaxNode? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
        => node.Update(VisitToken(node.OperatorToken), (ExpressionSyntax)Visit(node.Operand)!);

    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        if (!_canFlattenBinarySpine || node.Left is not BinaryExpressionSyntax)
            return node.Update((ExpressionSyntax)Visit(node.Left)!, VisitToken(node.OperatorToken), (ExpressionSyntax)Visit(node.Right)!);

        var spine = new Stack<BinaryExpressionSyntax>();
        var current = node;
        while (current.Left is BinaryExpressionSyntax leftBinary)
        {
            spine.Push(current);
            current = leftBinary;
        }

        var acc = (ExpressionSyntax)current.Update(
            (ExpressionSyntax)Visit(current.Left)!,
            VisitToken(current.OperatorToken),
            (ExpressionSyntax)Visit(current.Right)!);

        while (spine.Count > 0)
        {
            var parent = spine.Pop();
            acc = parent.Update(acc, VisitToken(parent.OperatorToken), (ExpressionSyntax)Visit(parent.Right)!);
        }

        return acc;
    }

    public override SyntaxNode? VisitMembershipExpression(MembershipExpressionSyntax node)
        => node.Update((ExpressionSyntax)Visit(node.Left)!, VisitToken(node.InKeyword), (ExpressionSyntax)Visit(node.Right)!);

    public override SyntaxNode? VisitCallExpression(CallExpressionSyntax node)
        => node.Update((NameSyntax)Visit(node.Name)!, (ArgumentListSyntax)Visit(node.ArgumentList)!);

    public override SyntaxNode? VisitLiteralExpression(LiteralExpressionSyntax node)
        => node.Update(VisitToken(node.Token));

    public override SyntaxNode? VisitVariableExpression(VariableExpressionSyntax node)
        => node.Update(VisitList(node.Declarations), (ReturnClauseSyntax)Visit(node.Return)!);

    public override SyntaxNode? VisitTableConstructorExpression(TableConstructorExpressionSyntax node)
        => node.Update(VisitToken(node.OpenBraceToken), VisitList(node.Elements), VisitToken(node.CloseBraceToken));

    public override SyntaxNode? VisitRowConstructorExpression(RowConstructorExpressionSyntax node)
        => node.Update(VisitToken(node.OpenParenToken), VisitList(node.Fields), VisitToken(node.CloseParenToken));

    public override SyntaxNode? VisitLambdaExpression(LambdaExpressionSyntax node)
        => node.Update((ParameterListSyntax)Visit(node.ParameterList)!, VisitToken(node.ArrowToken), (ExpressionSyntax)Visit(node.Body)!);

    public override SyntaxNode? VisitMissingExpression(MissingExpressionSyntax node) => node;

    // Names
    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) => node.Update(VisitToken(node.Identifier));
    public override SyntaxNode? VisitQuotedName(QuotedNameSyntax node) => node.Update(VisitToken(node.Identifier));
    public override SyntaxNode? VisitBracketedName(BracketedNameSyntax node) => node.Update(VisitToken(node.Identifier));

    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
        => node.Update((NameSyntax)Visit(node.Qualifier)!, (BracketedNameSyntax)Visit(node.Name)!);

    public override SyntaxNode? VisitDottedName(DottedNameSyntax node) => node.Update(VisitList(node.Segments));

    // Arguments
    public override SyntaxNode? VisitArgumentList(ArgumentListSyntax node)
        => node.Update(VisitToken(node.OpenParenToken), VisitList(node.Arguments), VisitToken(node.CloseParenToken));

    public override SyntaxNode? VisitArgument(ArgumentSyntax node) => node.Update((ExpressionSyntax)Visit(node.Expression)!);
    public override SyntaxNode? VisitOmittedArgument(OmittedArgumentSyntax node) => node;

    // Variables
    public override SyntaxNode? VisitVariableDeclaration(VariableDeclarationSyntax node)
        => node.Update(VisitToken(node.VarKeyword), VisitToken(node.Identifier), VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Initializer)!);

    public override SyntaxNode? VisitReturnClause(ReturnClauseSyntax node)
        => node.Update(VisitToken(node.ReturnKeyword), (ExpressionSyntax)Visit(node.Expression)!);

    // UDF
    public override SyntaxNode? VisitParameterList(ParameterListSyntax node)
        => node.Update(VisitToken(node.OpenParenToken), VisitList(node.Parameters), VisitToken(node.CloseParenToken));

    public override SyntaxNode? VisitParameter(ParameterSyntax node)
        => node.Update(VisitToken(node.Identifier), (ParameterTypeClauseSyntax?)Visit(node.TypeClause), (DefaultValueClauseSyntax?)Visit(node.Default));

    public override SyntaxNode? VisitParameterTypeClause(ParameterTypeClauseSyntax node)
        => node.Update(VisitToken(node.ColonToken), VisitList(node.Hints));

    public override SyntaxNode? VisitTypeHint(TypeHintSyntax node) => node.Update(VisitToken(node.Token));
    public override SyntaxNode? VisitSubtypeHint(SubtypeHintSyntax node) => node.Update(VisitToken(node.Token));
    public override SyntaxNode? VisitPassingModeHint(PassingModeHintSyntax node) => node.Update(VisitToken(node.Token));

    public override SyntaxNode? VisitDefaultValueClause(DefaultValueClauseSyntax node)
        => node.Update(VisitToken(node.EqualsToken), (ExpressionSyntax)Visit(node.Expression)!);

    // Recovery
    public override SyntaxNode? VisitSkippedTokens(SkippedTokensSyntax node)
        => _visitIntoStructuredTrivia ? node.Update(VisitList(node.Tokens)) : node;

    public override SyntaxNode? VisitUnknownStatement(UnknownStatementSyntax node)
        => node.Update(VisitList(node.Tokens));
}
