using System.Runtime.CompilerServices;
using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Void syntax visitor. Every <c>Visit*</c> method is virtual and defaults to descending iteratively
/// via a heap work stack so deep flat chains never overflow the CLR call stack.
/// </summary>
public abstract class DaxSyntaxVisitor
{
    private Stack<SyntaxNode>? _pending;
    private bool _isWalking;

    /// <summary>Dispatches <paramref name="node"/> to its typed <c>Visit*</c> method.</summary>
    public virtual void Visit(SyntaxNode? node)
    {
        if (node is null) return;
        if (_isWalking)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            node.Accept(this);
            return;
        }

        var pending = _pending ??= new Stack<SyntaxNode>(32);
        _isWalking = true;
        try
        {
            node.Accept(this);
            while (pending.Count > 0)
                Visit(pending.Pop());
        }
        finally
        {
            pending.Clear();
            _isWalking = false;
        }
    }

    /// <summary>Visits all child nodes of <paramref name="node"/> in source order.</summary>
    protected virtual void DefaultVisit(SyntaxNode node)
    {
        var green = node.Green;
        var slotCount = green.SlotCount;

        if (_isWalking && _pending is { } pending)
        {
            var position = node.Position + green.FullWidth;
            for (var i = slotCount - 1; i >= 0; i--)
            {
                var slot = green.GetSlot(i);
                if (slot is null) continue;
                position -= slot.FullWidth;

                if (slot.IsList)
                {
                    var list = (GreenSyntaxList)slot;
                    var elementPosition = position + list.FullWidth;
                    for (var j = list.SlotCount - 1; j >= 0; j--)
                    {
                        var element = list.GetSlot(j);
                        if (element is null) continue;
                        elementPosition -= element.FullWidth;
                        if (!element.IsToken)
                            pending.Push(node.GetListElement(i, list, j, elementPosition));
                    }
                }
                else if (!slot.IsToken)
                {
                    pending.Push(node.GetNodeAt(i, position));
                }
            }
            return;
        }

        var pos = node.Position;
        for (var i = 0; i < slotCount; i++)
        {
            var slot = green.GetSlot(i);
            if (slot is null) continue;

            if (slot.IsList)
            {
                var list = (GreenSyntaxList)slot;
                var elementPosition = pos;
                var listCount = list.SlotCount;
                for (var j = 0; j < listCount; j++)
                {
                    var element = list.GetSlot(j);
                    if (element is null) continue;
                    if (!element.IsToken)
                        Visit(node.GetListElement(i, list, j, elementPosition));
                    elementPosition += element.FullWidth;
                }
            }
            else if (!slot.IsToken)
            {
                Visit(node.GetNodeAt(i, pos));
            }

            pos += slot.FullWidth;
        }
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
    public virtual void VisitVariationExpression(VariationExpressionSyntax node) => DefaultVisit(node);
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
    public virtual TResult? VisitVariationExpression(VariationExpressionSyntax node) => DefaultVisit(node);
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
    private Stack<TokenWalkStep>? _tokenPending;
    private Stack<StructuredWalkStep>? _structuredPending;
    private bool _isWalking;

    /// <summary>Initializes a new walker with the specified traversal <paramref name="depth"/>.</summary>
    protected DaxSyntaxWalker(SyntaxWalkerDepth depth = SyntaxWalkerDepth.Nodes) => _depth = depth;

    /// <summary>The configured traversal depth for this walker.</summary>
    protected SyntaxWalkerDepth Depth => _depth;

    /// <inheritdoc />
    public override void Visit(SyntaxNode? node)
    {
        if (node is null) return;
        if (_depth == SyntaxWalkerDepth.Nodes)
        {
            base.Visit(node);
            return;
        }

        if (_isWalking)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            node.Accept(this);
            return;
        }

        _isWalking = true;
        if (_depth < SyntaxWalkerDepth.StructuredTrivia)
        {
            var pending = _tokenPending ??= new Stack<TokenWalkStep>(32);
            try
            {
                node.Accept(this);
                while (pending.Count > 0)
                {
                    var step = pending.Pop();
                    if (step.TokenGreen is { } tok)
                        VisitToken(new SyntaxToken(tok, step.NodeOrParent, step.Position, step.NodeOrParent.SyntaxTree));
                    else
                        Visit(step.NodeOrParent);
                }
            }
            finally
            {
                pending.Clear();
                _isWalking = false;
            }
            return;
        }

        var structured = _structuredPending ??= new Stack<StructuredWalkStep>(32);
        try
        {
            node.Accept(this);
            while (structured.Count > 0)
            {
                var step = structured.Pop();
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
            structured.Clear();
            _isWalking = false;
        }
    }

    /// <inheritdoc />
    protected override void DefaultVisit(SyntaxNode node)
    {
        if (_depth == SyntaxWalkerDepth.Nodes)
        {
            base.DefaultVisit(node);
            return;
        }

        var green = node.Green;
        var slotCount = green.SlotCount;

        if (_isWalking && _depth < SyntaxWalkerDepth.StructuredTrivia && _tokenPending is { } tokenPending)
        {
            var position = node.Position + green.FullWidth;
            for (var i = slotCount - 1; i >= 0; i--)
            {
                var slot = green.GetSlot(i);
                if (slot is null) continue;
                position -= slot.FullWidth;

                if (slot.IsList)
                {
                    var list = (GreenSyntaxList)slot;
                    var elementPosition = position + list.FullWidth;
                    for (var j = list.SlotCount - 1; j >= 0; j--)
                    {
                        var element = list.GetSlot(j);
                        if (element is null) continue;
                        elementPosition -= element.FullWidth;
                        if (element is GreenToken tok)
                            tokenPending.Push(new TokenWalkStep(tok, node, elementPosition));
                        else
                            tokenPending.Push(new TokenWalkStep(null, node.GetListElement(i, list, j, elementPosition), 0));
                    }
                }
                else if (slot is GreenToken tok)
                {
                    tokenPending.Push(new TokenWalkStep(tok, node, position));
                }
                else
                {
                    tokenPending.Push(new TokenWalkStep(null, node.GetNodeAt(i, position), 0));
                }
            }
            return;
        }

        var tree = node.SyntaxTree;
        if (_isWalking && _structuredPending is { } pending)
        {
            var position = node.Position + green.FullWidth;
            for (var i = slotCount - 1; i >= 0; i--)
            {
                var slot = green.GetSlot(i);
                if (slot is null) continue;
                position -= slot.FullWidth;

                if (slot.IsList)
                {
                    var list = (GreenSyntaxList)slot;
                    var elementPosition = position + list.FullWidth;
                    for (var j = list.SlotCount - 1; j >= 0; j--)
                    {
                        var element = list.GetSlot(j);
                        if (element is null) continue;
                        elementPosition -= element.FullWidth;
                        if (element is GreenToken tok)
                            pending.Push(StructuredWalkStep.ForToken(new SyntaxToken(tok, node, elementPosition, tree)));
                        else
                            pending.Push(StructuredWalkStep.ForNode(node.GetListElement(i, list, j, elementPosition)));
                    }
                }
                else if (slot is GreenToken tok)
                {
                    pending.Push(StructuredWalkStep.ForToken(new SyntaxToken(tok, node, position, tree)));
                }
                else
                {
                    pending.Push(StructuredWalkStep.ForNode(node.GetNodeAt(i, position)));
                }
            }
            return;
        }

        var pos = node.Position;
        for (var i = 0; i < slotCount; i++)
        {
            var slot = green.GetSlot(i);
            if (slot is null) continue;

            if (slot.IsList)
            {
                var list = (GreenSyntaxList)slot;
                var elementPosition = pos;
                var listCount = list.SlotCount;
                for (var j = 0; j < listCount; j++)
                {
                    var element = list.GetSlot(j);
                    if (element is null) continue;
                    if (element is GreenToken tok)
                        VisitToken(new SyntaxToken(tok, node, elementPosition, tree));
                    else
                        Visit(node.GetListElement(i, list, j, elementPosition));
                    elementPosition += element.FullWidth;
                }
            }
            else if (slot is GreenToken tok)
            {
                VisitToken(new SyntaxToken(tok, node, pos, tree));
            }
            else
            {
                Visit(node.GetNodeAt(i, pos));
            }

            pos += slot.FullWidth;
        }
    }

    /// <summary>Visits a syntax token and, when configured, its leading and trailing trivia.</summary>
    public virtual void VisitToken(SyntaxToken token)
    {
        if (_depth < SyntaxWalkerDepth.Trivia || token.Green is not { } green) return;

        if (_depth >= SyntaxWalkerDepth.StructuredTrivia && _isWalking && _structuredPending is { } pending)
        {
            var tree = token.Parent?.SyntaxTree;
            var trailing = green.TrailingTrivia;
            if (trailing.Count > 0)
            {
                var pos = token.Position + green.FullWidth;
                for (var i = trailing.Count - 1; i >= 0; i--)
                {
                    var trivia = trailing[i];
                    pos -= trivia.FullWidth;
                    pending.Push(StructuredWalkStep.ForTrivia(new SyntaxTrivia(trivia, token, pos, tree)));
                }
            }

            var leading = green.LeadingTrivia;
            if (leading.Count > 0)
            {
                var pos = token.Position + green.LeadingTriviaWidth;
                for (var i = leading.Count - 1; i >= 0; i--)
                {
                    var trivia = leading[i];
                    pos -= trivia.FullWidth;
                    pending.Push(StructuredWalkStep.ForTrivia(new SyntaxTrivia(trivia, token, pos, tree)));
                }
            }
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
            if (_isWalking && _structuredPending is { } pending)
                pending.Push(StructuredWalkStep.ForNode(structure));
            else
                Visit(structure);
        }
    }

    private readonly struct TokenWalkStep(GreenToken? tokenGreen, SyntaxNode nodeOrParent, int position)
    {
        internal readonly GreenToken? TokenGreen = tokenGreen;
        internal readonly SyntaxNode NodeOrParent = nodeOrParent;
        internal readonly int Position = position;
    }

    private enum WalkStepKind : byte
    {
        Node,
        Token,
        Trivia
    }

    private readonly struct StructuredWalkStep
    {
        internal readonly WalkStepKind Kind;
        internal readonly SyntaxNode? Node;
        internal readonly SyntaxToken Token;
        internal readonly SyntaxTrivia Trivia;

        private StructuredWalkStep(WalkStepKind kind, SyntaxNode? node, SyntaxToken token, SyntaxTrivia trivia)
        {
            Kind = kind;
            Node = node;
            Token = token;
            Trivia = trivia;
        }

        internal static StructuredWalkStep ForNode(SyntaxNode node) => new(WalkStepKind.Node, node, default, default);
        internal static StructuredWalkStep ForToken(SyntaxToken token) => new(WalkStepKind.Token, null, token, default);
        internal static StructuredWalkStep ForTrivia(SyntaxTrivia trivia) => new(WalkStepKind.Trivia, null, default, trivia);
    }
}
