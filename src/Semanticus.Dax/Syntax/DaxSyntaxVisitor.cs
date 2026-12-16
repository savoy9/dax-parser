using System.Runtime.CompilerServices;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Void syntax visitor. Every <c>Visit*</c> method is virtual and defaults to descending iteratively
/// via a heap work stack so deep flat chains never overflow the CLR call stack.
/// </summary>
public abstract class DaxSyntaxVisitor
{
    private Stack<SyntaxNode>? _pending;

    /// <summary>Dispatches <paramref name="node"/> to its typed <c>Visit*</c> method.</summary>
    public virtual void Visit(SyntaxNode? node)
    {
        if (node is null) return;
        if (_pending is not null)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            node.Accept(this);
            return;
        }

        var pending = new Stack<SyntaxNode>();
        _pending = pending;
        try
        {
            node.Accept(this);
            while (pending.Count > 0)
                Visit(pending.Pop());
        }
        finally
        {
            _pending = null;
        }
    }

    /// <summary>Visits all child nodes of <paramref name="node"/> in source order.</summary>
    protected virtual void DefaultVisit(SyntaxNode node)
    {
        if (_pending is { } pending)
        {
            var children = new List<SyntaxNode>();
            foreach (var child in node.ChildNodes()) children.Add(child);
            for (var i = children.Count - 1; i >= 0; i--) pending.Push(children[i]);
            return;
        }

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

/// <summary>Value-returning syntax visitor. Defaults to <c>default</c> and guards execution stack depth.</summary>
public abstract class DaxSyntaxVisitor<TResult>
{
    /// <summary>Dispatches <paramref name="node"/> to its typed <c>Visit*</c> method.</summary>
    public virtual TResult? Visit(SyntaxNode? node)
    {
        if (node is null) return default;
        RuntimeHelpers.EnsureSufficientExecutionStack();
        return node.Accept(this);
    }

    /// <summary>Default handler invoked by <c>Visit*</c> methods that are not overridden.</summary>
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

/// <summary>Controls how deeply <see cref="DaxSyntaxWalker"/> descends into nodes, tokens, and trivia.</summary>
public enum SyntaxWalkerDepth
{
    /// <summary>Visit syntax nodes only.</summary>
    Nodes,
    /// <summary>Visit syntax nodes and tokens.</summary>
    Tokens,
    /// <summary>Visit syntax nodes, tokens, and trivia.</summary>
    Trivia,
    /// <summary>Visit syntax nodes, tokens, trivia, and structured trivia trees.</summary>
    StructuredTrivia
}

/// <summary>
/// Depth-configurable syntax tree walker that traverses nodes, tokens, trivia, and structured trivia
/// iteratively using an explicit heap stack so deep flat chains never overflow the CLR call stack.
/// </summary>
public abstract class DaxSyntaxWalker : DaxSyntaxVisitor
{
    private readonly SyntaxWalkerDepth _depth;
    private Stack<WalkStep>? _walkPending;

    /// <summary>Initializes a new walker with the specified traversal <paramref name="depth"/>.</summary>
    protected DaxSyntaxWalker(SyntaxWalkerDepth depth = SyntaxWalkerDepth.Nodes) => _depth = depth;

    /// <summary>The configured traversal depth for this walker.</summary>
    protected SyntaxWalkerDepth Depth => _depth;

    /// <inheritdoc />
    public override void Visit(SyntaxNode? node)
    {
        if (node is null) return;
        if (_walkPending is not null)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            node.Accept(this);
            return;
        }

        var pending = new Stack<WalkStep>();
        _walkPending = pending;
        try
        {
            node.Accept(this);
            while (pending.Count > 0)
            {
                var step = pending.Pop();
                switch (step.Kind)
                {
                    case WalkStepKind.Node:
                        Visit(step.Node);
                        break;
                    case WalkStepKind.Token:
                        VisitToken(step.Token);
                        break;
                    case WalkStepKind.Trivia:
                        VisitTrivia(step.Trivia);
                        break;
                }
            }
        }
        finally
        {
            _walkPending = null;
        }
    }

    /// <inheritdoc />
    protected override void DefaultVisit(SyntaxNode node)
    {
        if (_walkPending is { } pending)
        {
            var items = new List<SyntaxNodeOrToken>();
            foreach (var child in node.ChildNodesAndTokens()) items.Add(child);
            for (var i = items.Count - 1; i >= 0; i--)
            {
                var child = items[i];
                if (child.AsNode() is { } childNode)
                    pending.Push(WalkStep.ForNode(childNode));
                else if (_depth >= SyntaxWalkerDepth.Tokens)
                    pending.Push(WalkStep.ForToken(child.AsToken()));
            }
            return;
        }

        foreach (var child in node.ChildNodesAndTokens())
        {
            if (child.AsNode() is { } childNode) Visit(childNode);
            else if (_depth >= SyntaxWalkerDepth.Tokens) VisitToken(child.AsToken());
        }
    }

    /// <summary>Visits a syntax token and, when configured, its leading and trailing trivia.</summary>
    public virtual void VisitToken(SyntaxToken token)
    {
        if (_depth < SyntaxWalkerDepth.Trivia) return;

        if (_depth >= SyntaxWalkerDepth.StructuredTrivia && _walkPending is { } pending)
        {
            var trailing = token.TrailingTrivia;
            for (var i = trailing.Count - 1; i >= 0; i--)
                pending.Push(WalkStep.ForTrivia(trailing[i]));

            var leading = token.LeadingTrivia;
            for (var i = leading.Count - 1; i >= 0; i--)
                pending.Push(WalkStep.ForTrivia(leading[i]));
            return;
        }

        foreach (var trivia in token.LeadingTrivia) VisitTrivia(trivia);
        foreach (var trivia in token.TrailingTrivia) VisitTrivia(trivia);
    }

    /// <summary>Visits a syntax trivia item and, when configured, its structured trivia subtree.</summary>
    public virtual void VisitTrivia(SyntaxTrivia trivia)
    {
        if (_depth < SyntaxWalkerDepth.StructuredTrivia) return;
        if (trivia.GetStructure() is { } structure)
        {
            if (_walkPending is { } pending)
                pending.Push(WalkStep.ForNode(structure));
            else
                Visit(structure);
        }
    }

    private enum WalkStepKind : byte
    {
        Node,
        Token,
        Trivia
    }

    private readonly struct WalkStep
    {
        internal readonly WalkStepKind Kind;
        internal readonly SyntaxNode? Node;
        internal readonly SyntaxToken Token;
        internal readonly SyntaxTrivia Trivia;

        private WalkStep(WalkStepKind kind, SyntaxNode? node, SyntaxToken token, SyntaxTrivia trivia)
        {
            Kind = kind;
            Node = node;
            Token = token;
            Trivia = trivia;
        }

        internal static WalkStep ForNode(SyntaxNode node) => new(WalkStepKind.Node, node, default, default);
        internal static WalkStep ForToken(SyntaxToken token) => new(WalkStepKind.Token, null, token, default);
        internal static WalkStep ForTrivia(SyntaxTrivia trivia) => new(WalkStepKind.Trivia, null, default, trivia);
    }
}
