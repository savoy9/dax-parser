using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>An expression wrapped in parentheses, such as <c>(a + b)</c>.</summary>
public sealed class ParenthesizedExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _expression;

    internal ParenthesizedExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken OpenParenToken => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);
    public SyntaxToken CloseParenToken => GetToken(2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitParenthesizedExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitParenthesizedExpression(this);

    public ParenthesizedExpressionSyntax Update(SyntaxToken openParenToken, ExpressionSyntax expression, SyntaxToken closeParenToken)
        => openParenToken == OpenParenToken && expression == Expression && closeParenToken == CloseParenToken
            ? this
            : Detached<ParenthesizedExpressionSyntax>(RequiredGreen(openParenToken, nameof(openParenToken)), RequiredGreen(expression, nameof(expression)), RequiredGreen(closeParenToken, nameof(closeParenToken)));

    public ParenthesizedExpressionSyntax WithOpenParenToken(SyntaxToken openParenToken) => Update(openParenToken, Expression, CloseParenToken);
    public ParenthesizedExpressionSyntax WithExpression(ExpressionSyntax expression) => Update(OpenParenToken, expression, CloseParenToken);
    public ParenthesizedExpressionSyntax WithCloseParenToken(SyntaxToken closeParenToken) => Update(OpenParenToken, Expression, closeParenToken);
}

/// <summary>A prefix unary operator expression such as <c>-x</c>, <c>+x</c>, or <c>NOT x</c>.</summary>
public sealed class PrefixUnaryExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _operand;

    internal PrefixUnaryExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken OperatorToken => GetToken(0);
    public ExpressionSyntax Operand => (ExpressionSyntax)GetInlineSlot(ref _operand, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _operand, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitPrefixUnaryExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitPrefixUnaryExpression(this);

    public PrefixUnaryExpressionSyntax Update(SyntaxToken operatorToken, ExpressionSyntax operand)
        => operatorToken == OperatorToken && operand == Operand
            ? this
            : Detached<PrefixUnaryExpressionSyntax>(RequiredGreen(operatorToken, nameof(operatorToken)), RequiredGreen(operand, nameof(operand)));

    public PrefixUnaryExpressionSyntax WithOperatorToken(SyntaxToken operatorToken) => Update(operatorToken, Operand);
    public PrefixUnaryExpressionSyntax WithOperand(ExpressionSyntax operand) => Update(OperatorToken, operand);
}

/// <summary>A binary operator expression such as <c>a + b</c>, <c>a &amp;&amp; b</c>, or <c>a == b</c>.</summary>
public sealed class BinaryExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _left;
    private SyntaxNode? _right;

    internal BinaryExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public ExpressionSyntax Left => (ExpressionSyntax)GetInlineSlot0(ref _left);
    public SyntaxToken OperatorToken => GetToken(1);
    public ExpressionSyntax Right => (ExpressionSyntax)GetInlineSlot(ref _right, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _left, 0, position) : GetInlineSlotAt(ref _right, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitBinaryExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitBinaryExpression(this);

    public BinaryExpressionSyntax Update(ExpressionSyntax left, SyntaxToken operatorToken, ExpressionSyntax right)
        => left == Left && operatorToken == OperatorToken && right == Right
            ? this
            : Detached<BinaryExpressionSyntax>(RequiredGreen(left, nameof(left)), RequiredGreen(operatorToken, nameof(operatorToken)), RequiredGreen(right, nameof(right)));

    public BinaryExpressionSyntax WithLeft(ExpressionSyntax left) => Update(left, OperatorToken, Right);
    public BinaryExpressionSyntax WithOperatorToken(SyntaxToken operatorToken) => Update(Left, operatorToken, Right);
    public BinaryExpressionSyntax WithRight(ExpressionSyntax right) => Update(Left, OperatorToken, right);
}

/// <summary>A DAX <c>IN</c> membership test expression such as <c>'Sales'[Year] IN { 2025, 2026 }</c>.</summary>
public sealed class MembershipExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _left;
    private SyntaxNode? _right;

    internal MembershipExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public ExpressionSyntax Left => (ExpressionSyntax)GetInlineSlot0(ref _left);
    public SyntaxToken InKeyword => GetToken(1);
    public ExpressionSyntax Right => (ExpressionSyntax)GetInlineSlot(ref _right, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _left, 0, position) : GetInlineSlotAt(ref _right, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitMembershipExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitMembershipExpression(this);

    public MembershipExpressionSyntax Update(ExpressionSyntax left, SyntaxToken inKeyword, ExpressionSyntax right)
        => left == Left && inKeyword == InKeyword && right == Right
            ? this
            : Detached<MembershipExpressionSyntax>(RequiredGreen(left, nameof(left)), RequiredGreen(inKeyword, nameof(inKeyword)), RequiredGreen(right, nameof(right)));

    public MembershipExpressionSyntax WithLeft(ExpressionSyntax left) => Update(left, InKeyword, Right);
    public MembershipExpressionSyntax WithInKeyword(SyntaxToken inKeyword) => Update(Left, inKeyword, Right);
    public MembershipExpressionSyntax WithRight(ExpressionSyntax right) => Update(Left, InKeyword, right);
}

/// <summary>A column with a bracketed variation suffix, such as <c>'Fact'[EstimatedCloseDate].[Date]</c>.</summary>
public sealed class VariationExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _column;
    private SyntaxNode? _variation;

    internal VariationExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public QualifiedNameSyntax Column => (QualifiedNameSyntax)GetInlineSlot0(ref _column);
    public SyntaxToken DotToken => GetToken(1);
    public BracketedNameSyntax Variation => (BracketedNameSyntax)GetInlineSlot(ref _variation, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _column, 0, position) : GetInlineSlotAt(ref _variation, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVariationExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVariationExpression(this);

    public VariationExpressionSyntax Update(QualifiedNameSyntax column, SyntaxToken dotToken, BracketedNameSyntax variation)
        => column == Column && dotToken == DotToken && variation == Variation
            ? this
            : Detached<VariationExpressionSyntax>(RequiredGreen(column, nameof(column)), RequiredGreen(dotToken, nameof(dotToken)), RequiredGreen(variation, nameof(variation)));

    public VariationExpressionSyntax WithColumn(QualifiedNameSyntax column) => Update(column, DotToken, Variation);
    public VariationExpressionSyntax WithDotToken(SyntaxToken dotToken) => Update(Column, dotToken, Variation);
    public VariationExpressionSyntax WithVariation(BracketedNameSyntax variation) => Update(Column, DotToken, variation);
}

/// <summary>A function or UDF invocation expression such as <c>SUM('Sales'[Amount])</c>.</summary>
public sealed class CallExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _argumentList;

    internal CallExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public NameSyntax Name => (NameSyntax)GetInlineSlot0(ref _name);
    public ArgumentListSyntax ArgumentList => (ArgumentListSyntax)GetInlineSlot(ref _argumentList, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _name, 0, position) : GetInlineSlotAt(ref _argumentList, 1, position);

    /// <summary>Decoded function or UDF name without trivia (for example, <c>SUM</c>, <c>PERCENTILE.INC</c>, or <c>Demo.Total</c>).</summary>
    public string FunctionName => Name switch
    {
        IdentifierNameSyntax id => id.ValueText,
        DottedNameSyntax dotted => dotted.ValueText,
        QuotedNameSyntax quoted => quoted.ValueText,
        BracketedNameSyntax bracketed => bracketed.ValueText,
        QualifiedNameSyntax qualified => $"{qualified.QualifierName}[{qualified.ObjectName}]",
        _ => Name.ToString()
    };

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitCallExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitCallExpression(this);

    public CallExpressionSyntax Update(NameSyntax name, ArgumentListSyntax argumentList)
        => name == Name && argumentList == ArgumentList
            ? this
            : Detached<CallExpressionSyntax>(RequiredGreen(name, nameof(name)), RequiredGreen(argumentList, nameof(argumentList)));

    public CallExpressionSyntax WithName(NameSyntax name) => Update(name, ArgumentList);
    public CallExpressionSyntax WithArgumentList(ArgumentListSyntax argumentList) => Update(Name, argumentList);
}

/// <summary>A literal expression (integer, decimal, scientific, string, or date literal).</summary>
public sealed class LiteralExpressionSyntax : ExpressionSyntax
{
    internal LiteralExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxToken Token => GetToken(0);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitLiteralExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitLiteralExpression(this);

    public LiteralExpressionSyntax Update(SyntaxToken token)
        => token == Token ? this : Detached<LiteralExpressionSyntax>(RequiredGreen(token, nameof(token)));

    public LiteralExpressionSyntax WithToken(SyntaxToken token) => Update(token);
}

/// <summary>A <c>VAR ... RETURN ...</c> expression block.</summary>
public sealed class VariableExpressionSyntax : ExpressionSyntax
{
    private object? _declarations;
    private SyntaxNode? _return;

    internal VariableExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxList<VariableDeclarationSyntax> Declarations => GetList<VariableDeclarationSyntax>(0);
    public ReturnClauseSyntax Return => (ReturnClauseSyntax)GetInlineSlot(ref _return, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _return, 1, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _declarations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVariableExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVariableExpression(this);

    public VariableExpressionSyntax Update(SyntaxList<VariableDeclarationSyntax> declarations, ReturnClauseSyntax returnClause)
        => ReferenceEquals(declarations.Green, Declarations.Green) && returnClause == Return
            ? this
            : Detached<VariableExpressionSyntax>(declarations.Green, RequiredGreen(returnClause, nameof(returnClause)));

    public VariableExpressionSyntax WithDeclarations(SyntaxList<VariableDeclarationSyntax> declarations) => Update(declarations, Return);
    public VariableExpressionSyntax WithReturn(ReturnClauseSyntax returnClause) => Update(Declarations, returnClause);
}

/// <summary>A DAX table constructor expression enclosed in braces, such as <c>{ 1, 2, 3 }</c>.</summary>
public sealed class TableConstructorExpressionSyntax : ExpressionSyntax
{
    private object? _elements;

    internal TableConstructorExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _elements, list, listSlot, position);

    public SyntaxToken OpenBraceToken => GetToken(0);
    public SeparatedSyntaxList<ExpressionSyntax> Elements => GetSeparatedList<ExpressionSyntax>(1);
    public SyntaxToken CloseBraceToken => GetToken(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitTableConstructorExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitTableConstructorExpression(this);

    public TableConstructorExpressionSyntax Update(SyntaxToken openBraceToken, SeparatedSyntaxList<ExpressionSyntax> elements, SyntaxToken closeBraceToken)
        => openBraceToken == OpenBraceToken && ReferenceEquals(elements.Green, Elements.Green) && closeBraceToken == CloseBraceToken
            ? this
            : Detached<TableConstructorExpressionSyntax>(RequiredGreen(openBraceToken, nameof(openBraceToken)), elements.Green, RequiredGreen(closeBraceToken, nameof(closeBraceToken)));

    public TableConstructorExpressionSyntax WithOpenBraceToken(SyntaxToken openBraceToken) => Update(openBraceToken, Elements, CloseBraceToken);
    public TableConstructorExpressionSyntax WithElements(SeparatedSyntaxList<ExpressionSyntax> elements) => Update(OpenBraceToken, elements, CloseBraceToken);
    public TableConstructorExpressionSyntax WithCloseBraceToken(SyntaxToken closeBraceToken) => Update(OpenBraceToken, Elements, closeBraceToken);
}

/// <summary>A parenthesized row tuple inside a table constructor, such as <c>(1, "A")</c>.</summary>
public sealed class RowConstructorExpressionSyntax : ExpressionSyntax
{
    private object? _fields;

    internal RowConstructorExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _fields, list, listSlot, position);

    public SyntaxToken OpenParenToken => GetToken(0);
    public SeparatedSyntaxList<ExpressionSyntax> Fields => GetSeparatedList<ExpressionSyntax>(1);
    public SyntaxToken CloseParenToken => GetToken(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitRowConstructorExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitRowConstructorExpression(this);

    public RowConstructorExpressionSyntax Update(SyntaxToken openParenToken, SeparatedSyntaxList<ExpressionSyntax> fields, SyntaxToken closeParenToken)
        => openParenToken == OpenParenToken && ReferenceEquals(fields.Green, Fields.Green) && closeParenToken == CloseParenToken
            ? this
            : Detached<RowConstructorExpressionSyntax>(RequiredGreen(openParenToken, nameof(openParenToken)), fields.Green, RequiredGreen(closeParenToken, nameof(closeParenToken)));

    public RowConstructorExpressionSyntax WithOpenParenToken(SyntaxToken openParenToken) => Update(openParenToken, Fields, CloseParenToken);
    public RowConstructorExpressionSyntax WithFields(SeparatedSyntaxList<ExpressionSyntax> fields) => Update(OpenParenToken, fields, CloseParenToken);
    public RowConstructorExpressionSyntax WithCloseParenToken(SyntaxToken closeParenToken) => Update(OpenParenToken, Fields, closeParenToken);
}

/// <summary>A UDF lambda expression of the form <c>(params) =&gt; body</c>.</summary>
public sealed class LambdaExpressionSyntax : ExpressionSyntax
{
    private SyntaxNode? _parameterList;
    private SyntaxNode? _body;

    internal LambdaExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public ParameterListSyntax ParameterList => (ParameterListSyntax)GetInlineSlot0(ref _parameterList);
    public SyntaxToken ArrowToken => GetToken(1);
    public ExpressionSyntax Body => (ExpressionSyntax)GetInlineSlot(ref _body, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _parameterList, 0, position) : GetInlineSlotAt(ref _body, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitLambdaExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitLambdaExpression(this);

    public LambdaExpressionSyntax Update(ParameterListSyntax parameterList, SyntaxToken arrowToken, ExpressionSyntax body)
        => parameterList == ParameterList && arrowToken == ArrowToken && body == Body
            ? this
            : Detached<LambdaExpressionSyntax>(RequiredGreen(parameterList, nameof(parameterList)), RequiredGreen(arrowToken, nameof(arrowToken)), RequiredGreen(body, nameof(body)));

    public LambdaExpressionSyntax WithParameterList(ParameterListSyntax parameterList) => Update(parameterList, ArrowToken, Body);
    public LambdaExpressionSyntax WithArrowToken(SyntaxToken arrowToken) => Update(ParameterList, arrowToken, Body);
    public LambdaExpressionSyntax WithBody(ExpressionSyntax body) => Update(ParameterList, ArrowToken, body);
}

/// <summary>A zero-width recovery placeholder inserted when an expected expression is missing.</summary>
public sealed class MissingExpressionSyntax : ExpressionSyntax
{
    internal MissingExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public override bool IsRecoveryNode => true;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitMissingExpression(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitMissingExpression(this);
}
