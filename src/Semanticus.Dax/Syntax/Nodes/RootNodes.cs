using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>Root for all nine expression source kinds: <c>[ '=' ] expr EOF</c>.</summary>
public sealed class ExpressionCompilationUnitSyntax : CompilationUnitSyntax
{
    private SyntaxNode? _expression;

    internal ExpressionCompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken LeadingEqualsToken => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);
    public override SyntaxToken EndOfFileToken => GetToken(2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitExpressionCompilationUnit(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitExpressionCompilationUnit(this);

    public ExpressionCompilationUnitSyntax Update(SyntaxToken leadingEqualsToken, ExpressionSyntax expression, SyntaxToken endOfFileToken)
        => leadingEqualsToken == LeadingEqualsToken && expression == Expression && endOfFileToken == EndOfFileToken
            ? this
            : Detached<ExpressionCompilationUnitSyntax>(leadingEqualsToken.Green, RequiredGreen(expression, nameof(expression)), RequiredGreen(endOfFileToken, nameof(endOfFileToken)));

    public ExpressionCompilationUnitSyntax WithLeadingEqualsToken(SyntaxToken leadingEqualsToken) => Update(leadingEqualsToken, Expression, EndOfFileToken);
    public ExpressionCompilationUnitSyntax WithExpression(ExpressionSyntax expression) => Update(LeadingEqualsToken, expression, EndOfFileToken);
    public ExpressionCompilationUnitSyntax WithEndOfFileToken(SyntaxToken endOfFileToken) => Update(LeadingEqualsToken, Expression, endOfFileToken);
}

/// <summary>Root for model-UDF lambda bodies: <c>lambda EOF</c>.</summary>
public sealed class UdfBodyCompilationUnitSyntax : CompilationUnitSyntax
{
    private SyntaxNode? _lambda;

    internal UdfBodyCompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public LambdaExpressionSyntax Lambda => (LambdaExpressionSyntax)GetInlineSlot0(ref _lambda);
    public override SyntaxToken EndOfFileToken => GetToken(1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _lambda, 0, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitUdfBodyCompilationUnit(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitUdfBodyCompilationUnit(this);

    public UdfBodyCompilationUnitSyntax Update(LambdaExpressionSyntax lambda, SyntaxToken endOfFileToken)
        => lambda == Lambda && endOfFileToken == EndOfFileToken
            ? this
            : Detached<UdfBodyCompilationUnitSyntax>(RequiredGreen(lambda, nameof(lambda)), RequiredGreen(endOfFileToken, nameof(endOfFileToken)));

    public UdfBodyCompilationUnitSyntax WithLambda(LambdaExpressionSyntax lambda) => Update(lambda, EndOfFileToken);
    public UdfBodyCompilationUnitSyntax WithEndOfFileToken(SyntaxToken endOfFileToken) => Update(Lambda, endOfFileToken);
}

/// <summary>Root for DAX queries: <c>[ DEFINE ... ] [ WITH VISUAL SHAPE ... ] statement* EOF</c>.</summary>
public sealed class QueryCompilationUnitSyntax : CompilationUnitSyntax
{
    private SyntaxNode? _defineSection;
    private SyntaxNode? _visualShape;
    private object? _statements;

    internal QueryCompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public DefineSectionSyntax? DefineSection => (DefineSectionSyntax?)GetInlineOptionalSlot(ref _defineSection, 0);
    public VisualShapeClauseSyntax? VisualShape => (VisualShapeClauseSyntax?)GetInlineOptionalSlot(ref _visualShape, 1);
    public SyntaxList<QueryStatementSyntax> Statements => GetList<QueryStatementSyntax>(2);
    public override SyntaxToken EndOfFileToken => GetToken(3);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0
            ? GetInlineSlotAt(ref _defineSection, 0, position)
            : GetInlineSlotAt(ref _visualShape, 1, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _statements, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitQueryCompilationUnit(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitQueryCompilationUnit(this);

    public QueryCompilationUnitSyntax Update(
        DefineSectionSyntax? defineSection,
        VisualShapeClauseSyntax? visualShape,
        SyntaxList<QueryStatementSyntax> statements,
        SyntaxToken endOfFileToken)
        => defineSection == DefineSection && visualShape == VisualShape && ReferenceEquals(statements.Green, Statements.Green) && endOfFileToken == EndOfFileToken
            ? this
            : Detached<QueryCompilationUnitSyntax>(defineSection?.Green, visualShape?.Green, statements.Green, RequiredGreen(endOfFileToken, nameof(endOfFileToken)));

    public QueryCompilationUnitSyntax WithDefineSection(DefineSectionSyntax? defineSection) => Update(defineSection, VisualShape, Statements, EndOfFileToken);
    public QueryCompilationUnitSyntax WithVisualShape(VisualShapeClauseSyntax? visualShape) => Update(DefineSection, visualShape, Statements, EndOfFileToken);
    public QueryCompilationUnitSyntax WithStatements(SyntaxList<QueryStatementSyntax> statements) => Update(DefineSection, VisualShape, statements, EndOfFileToken);
    public QueryCompilationUnitSyntax WithEndOfFileToken(SyntaxToken endOfFileToken) => Update(DefineSection, VisualShape, Statements, endOfFileToken);
}

/// <summary>Root for visual calculations: <c>[ '=' ] expr EOF</c>.</summary>
public sealed class VisualCalculationCompilationUnitSyntax : CompilationUnitSyntax
{
    private SyntaxNode? _expression;

    internal VisualCalculationCompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken LeadingEqualsToken => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);
    public override SyntaxToken EndOfFileToken => GetToken(2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualCalculationCompilationUnit(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualCalculationCompilationUnit(this);

    public VisualCalculationCompilationUnitSyntax Update(SyntaxToken leadingEqualsToken, ExpressionSyntax expression, SyntaxToken endOfFileToken)
        => leadingEqualsToken == LeadingEqualsToken && expression == Expression && endOfFileToken == EndOfFileToken
            ? this
            : Detached<VisualCalculationCompilationUnitSyntax>(leadingEqualsToken.Green, RequiredGreen(expression, nameof(expression)), RequiredGreen(endOfFileToken, nameof(endOfFileToken)));

    public VisualCalculationCompilationUnitSyntax WithLeadingEqualsToken(SyntaxToken leadingEqualsToken) => Update(leadingEqualsToken, Expression, EndOfFileToken);
    public VisualCalculationCompilationUnitSyntax WithExpression(ExpressionSyntax expression) => Update(LeadingEqualsToken, expression, EndOfFileToken);
    public VisualCalculationCompilationUnitSyntax WithEndOfFileToken(SyntaxToken endOfFileToken) => Update(LeadingEqualsToken, Expression, endOfFileToken);
}

/// <summary>Root for formula definitions: <c>[ MEASURE | COLUMN | TABLE ] [ target '=' ] expr EOF</c>.</summary>
public sealed class FormulaDefinitionCompilationUnitSyntax : CompilationUnitSyntax
{
    private SyntaxNode? _targetName;
    private SyntaxNode? _expression;

    internal FormulaDefinitionCompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken DefinitionKeyword => GetToken(0);
    public NameSyntax? TargetName => (NameSyntax?)GetInlineOptionalSlot(ref _targetName, 1);
    public SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public override SyntaxToken EndOfFileToken => GetToken(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1 ? GetInlineSlotAt(ref _targetName, 1, position) : GetInlineSlotAt(ref _expression, 3, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitFormulaDefinitionCompilationUnit(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitFormulaDefinitionCompilationUnit(this);

    public FormulaDefinitionCompilationUnitSyntax Update(
        SyntaxToken definitionKeyword,
        NameSyntax? targetName,
        SyntaxToken equalsToken,
        ExpressionSyntax expression,
        SyntaxToken endOfFileToken)
        => definitionKeyword == DefinitionKeyword && targetName == TargetName && equalsToken == EqualsToken
           && expression == Expression && endOfFileToken == EndOfFileToken
            ? this
            : Detached<FormulaDefinitionCompilationUnitSyntax>(
                definitionKeyword.Green,
                targetName?.Green,
                equalsToken.Green,
                RequiredGreen(expression, nameof(expression)),
                RequiredGreen(endOfFileToken, nameof(endOfFileToken)));

    public FormulaDefinitionCompilationUnitSyntax WithDefinitionKeyword(SyntaxToken definitionKeyword) => Update(definitionKeyword, TargetName, EqualsToken, Expression, EndOfFileToken);
    public FormulaDefinitionCompilationUnitSyntax WithTargetName(NameSyntax? targetName) => Update(DefinitionKeyword, targetName, EqualsToken, Expression, EndOfFileToken);
    public FormulaDefinitionCompilationUnitSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(DefinitionKeyword, TargetName, equalsToken, Expression, EndOfFileToken);
    public FormulaDefinitionCompilationUnitSyntax WithExpression(ExpressionSyntax expression) => Update(DefinitionKeyword, TargetName, EqualsToken, expression, EndOfFileToken);
    public FormulaDefinitionCompilationUnitSyntax WithEndOfFileToken(SyntaxToken endOfFileToken) => Update(DefinitionKeyword, TargetName, EqualsToken, Expression, endOfFileToken);
}
