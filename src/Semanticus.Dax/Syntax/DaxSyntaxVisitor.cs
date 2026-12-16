namespace Semanticus.Dax.Syntax;

/// <summary>Void syntax visitor. Every method is virtual and defaults to descending.</summary>
public abstract class DaxSyntaxVisitor
{
    public virtual void Visit(SyntaxNode? node) => node?.Accept(this);

    protected virtual void DefaultVisit(SyntaxNode node)
    {
        foreach (var child in node.ChildNodes()) Visit(child);
    }

    // Roots
    public virtual void VisitExpressionCompilationUnit(ExpressionCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual void VisitUdfBodyCompilationUnit(UdfBodyCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual void VisitQueryCompilationUnit(QueryCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual void VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node) => DefaultVisit(node);

    // Queries & definitions
    public virtual void VisitDefineSection(DefineSectionSyntax node) => DefaultVisit(node);
    public virtual void VisitMeasureDefinition(MeasureDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitColumnDefinition(ColumnDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitTableDefinition(TableDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitFunctionDefinition(FunctionDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitMParameterDefinition(MParameterDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitEntityDefinition(EntityDefinitionSyntax node) => DefaultVisit(node);
    public virtual void VisitDefinitionAnnotation(DefinitionAnnotationSyntax node) => DefaultVisit(node);
    public virtual void VisitEvaluateStatement(EvaluateStatementSyntax node) => DefaultVisit(node);
    public virtual void VisitOrderByClause(OrderByClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitOrderByItem(OrderByItemSyntax node) => DefaultVisit(node);
    public virtual void VisitStartAtClause(StartAtClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualShapeClause(VisualShapeClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualAxisClause(VisualAxisClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualGroupClause(VisualGroupClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualTotalClause(VisualTotalClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitVisualDensifyClause(VisualDensifyClauseSyntax node) => DefaultVisit(node);

    // Expressions
    public virtual void VisitParenthesizedExpression(ParenthesizedExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitBinaryExpression(BinaryExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitMembershipExpression(MembershipExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitCallExpression(CallExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitLiteralExpression(LiteralExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitVariableExpression(VariableExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitTableConstructorExpression(TableConstructorExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitRowConstructorExpression(RowConstructorExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitLambdaExpression(LambdaExpressionSyntax node) => DefaultVisit(node);
    public virtual void VisitMissingExpression(MissingExpressionSyntax node) => DefaultVisit(node);

    // Names
    public virtual void VisitIdentifierName(IdentifierNameSyntax node) => DefaultVisit(node);
    public virtual void VisitQuotedName(QuotedNameSyntax node) => DefaultVisit(node);
    public virtual void VisitBracketedName(BracketedNameSyntax node) => DefaultVisit(node);
    public virtual void VisitQualifiedName(QualifiedNameSyntax node) => DefaultVisit(node);
    public virtual void VisitDottedName(DottedNameSyntax node) => DefaultVisit(node);

    // Arguments
    public virtual void VisitArgumentList(ArgumentListSyntax node) => DefaultVisit(node);
    public virtual void VisitArgument(ArgumentSyntax node) => DefaultVisit(node);
    public virtual void VisitOmittedArgument(OmittedArgumentSyntax node) => DefaultVisit(node);

    // Variables
    public virtual void VisitVariableDeclaration(VariableDeclarationSyntax node) => DefaultVisit(node);
    public virtual void VisitReturnClause(ReturnClauseSyntax node) => DefaultVisit(node);

    // UDF
    public virtual void VisitParameterList(ParameterListSyntax node) => DefaultVisit(node);
    public virtual void VisitParameter(ParameterSyntax node) => DefaultVisit(node);
    public virtual void VisitParameterTypeClause(ParameterTypeClauseSyntax node) => DefaultVisit(node);
    public virtual void VisitTypeHint(TypeHintSyntax node) => DefaultVisit(node);
    public virtual void VisitSubtypeHint(SubtypeHintSyntax node) => DefaultVisit(node);
    public virtual void VisitPassingModeHint(PassingModeHintSyntax node) => DefaultVisit(node);
    public virtual void VisitDefaultValueClause(DefaultValueClauseSyntax node) => DefaultVisit(node);

    // Recovery
    public virtual void VisitSkippedTokens(SkippedTokensSyntax node) => DefaultVisit(node);
    public virtual void VisitUnknownStatement(UnknownStatementSyntax node) => DefaultVisit(node);
}

/// <summary>Value-returning syntax visitor. Defaults to <c>default</c> and never throws.</summary>
public abstract class DaxSyntaxVisitor<TResult>
{
    public virtual TResult? Visit(SyntaxNode? node) => node is null ? default : node.Accept(this);

    protected virtual TResult? DefaultVisit(SyntaxNode node) => default;

    // Roots
    public virtual TResult? VisitExpressionCompilationUnit(ExpressionCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitUdfBodyCompilationUnit(UdfBodyCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitQueryCompilationUnit(QueryCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node) => DefaultVisit(node);

    // Queries & definitions
    public virtual TResult? VisitDefineSection(DefineSectionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitMeasureDefinition(MeasureDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitColumnDefinition(ColumnDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitTableDefinition(TableDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitFunctionDefinition(FunctionDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitMParameterDefinition(MParameterDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitEntityDefinition(EntityDefinitionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitDefinitionAnnotation(DefinitionAnnotationSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitEvaluateStatement(EvaluateStatementSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitOrderByClause(OrderByClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitOrderByItem(OrderByItemSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitStartAtClause(StartAtClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualShapeClause(VisualShapeClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualAxisClause(VisualAxisClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualGroupClause(VisualGroupClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualTotalClause(VisualTotalClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVisualDensifyClause(VisualDensifyClauseSyntax node) => DefaultVisit(node);

    // Expressions
    public virtual TResult? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitBinaryExpression(BinaryExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitMembershipExpression(MembershipExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitCallExpression(CallExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitLiteralExpression(LiteralExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitVariableExpression(VariableExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitTableConstructorExpression(TableConstructorExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitRowConstructorExpression(RowConstructorExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitLambdaExpression(LambdaExpressionSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitMissingExpression(MissingExpressionSyntax node) => DefaultVisit(node);

    // Names
    public virtual TResult? VisitIdentifierName(IdentifierNameSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitQuotedName(QuotedNameSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitBracketedName(BracketedNameSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitQualifiedName(QualifiedNameSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitDottedName(DottedNameSyntax node) => DefaultVisit(node);

    // Arguments
    public virtual TResult? VisitArgumentList(ArgumentListSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitArgument(ArgumentSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitOmittedArgument(OmittedArgumentSyntax node) => DefaultVisit(node);

    // Variables
    public virtual TResult? VisitVariableDeclaration(VariableDeclarationSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitReturnClause(ReturnClauseSyntax node) => DefaultVisit(node);

    // UDF
    public virtual TResult? VisitParameterList(ParameterListSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitParameter(ParameterSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitParameterTypeClause(ParameterTypeClauseSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitTypeHint(TypeHintSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitSubtypeHint(SubtypeHintSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitPassingModeHint(PassingModeHintSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitDefaultValueClause(DefaultValueClauseSyntax node) => DefaultVisit(node);

    // Recovery
    public virtual TResult? VisitSkippedTokens(SkippedTokensSyntax node) => DefaultVisit(node);
    public virtual TResult? VisitUnknownStatement(UnknownStatementSyntax node) => DefaultVisit(node);
}

public enum SyntaxWalkerDepth
{
    Nodes,
    Tokens,
    Trivia,
    StructuredTrivia
}

public abstract class DaxSyntaxWalker : DaxSyntaxVisitor
{
    private readonly SyntaxWalkerDepth _depth;

    protected DaxSyntaxWalker(SyntaxWalkerDepth depth = SyntaxWalkerDepth.Nodes) => _depth = depth;

    protected SyntaxWalkerDepth Depth => _depth;

    protected override void DefaultVisit(SyntaxNode node)
    {
        foreach (var child in node.ChildNodesAndTokens())
        {
            if (child.AsNode() is { } childNode) Visit(childNode);
            else if (_depth >= SyntaxWalkerDepth.Tokens) VisitToken(child.AsToken());
        }
    }

    public virtual void VisitToken(SyntaxToken token)
    {
        if (_depth < SyntaxWalkerDepth.Trivia) return;
        foreach (var trivia in token.LeadingTrivia) VisitTrivia(trivia);
        foreach (var trivia in token.TrailingTrivia) VisitTrivia(trivia);
    }

    public virtual void VisitTrivia(SyntaxTrivia trivia)
    {
        if (_depth < SyntaxWalkerDepth.StructuredTrivia) return;
        if (trivia.GetStructure() is { } structure) Visit(structure);
    }
}
