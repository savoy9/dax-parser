using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>A parenthesized list of call arguments, such as <c>(a, b)</c>.</summary>
public sealed class ArgumentListSyntax : SyntaxNode
{
    private object? _arguments;

    internal ArgumentListSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _arguments, list, listSlot, position);

    public SyntaxToken OpenParenToken => GetToken(0);
    public SeparatedSyntaxList<BaseArgumentSyntax> Arguments => GetSeparatedList<BaseArgumentSyntax>(1);
    public SyntaxToken CloseParenToken => GetToken(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitArgumentList(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitArgumentList(this);

    public ArgumentListSyntax Update(SyntaxToken openParenToken, SeparatedSyntaxList<BaseArgumentSyntax> arguments, SyntaxToken closeParenToken)
        => openParenToken == OpenParenToken && ReferenceEquals(arguments.Green, Arguments.Green) && closeParenToken == CloseParenToken
            ? this
            : Detached<ArgumentListSyntax>(RequiredGreen(openParenToken, nameof(openParenToken)), arguments.Green, RequiredGreen(closeParenToken, nameof(closeParenToken)));

    public ArgumentListSyntax WithOpenParenToken(SyntaxToken openParenToken) => Update(openParenToken, Arguments, CloseParenToken);
    public ArgumentListSyntax WithArguments(SeparatedSyntaxList<BaseArgumentSyntax> arguments) => Update(OpenParenToken, arguments, CloseParenToken);
    public ArgumentListSyntax WithCloseParenToken(SyntaxToken closeParenToken) => Update(OpenParenToken, Arguments, closeParenToken);
}

/// <summary>A present argument expression inside an <see cref="ArgumentListSyntax"/>.</summary>
public sealed class ArgumentSyntax : BaseArgumentSyntax
{
    private SyntaxNode? _expression;

    internal ArgumentSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot0(ref _expression);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 0, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitArgument(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitArgument(this);

    public ArgumentSyntax Update(ExpressionSyntax expression)
        => expression == Expression ? this : Detached<ArgumentSyntax>(RequiredGreen(expression, nameof(expression)));

    public ArgumentSyntax WithExpression(ExpressionSyntax expression) => Update(expression);
}

/// <summary>An omitted positional argument between commas, such as the middle slot in <c>F(a, , c)</c>.</summary>
public sealed class OmittedArgumentSyntax : BaseArgumentSyntax
{
    internal OmittedArgumentSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitOmittedArgument(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitOmittedArgument(this);
}

/// <summary>A <c>VAR name = expression</c> binding inside a <see cref="VariableExpressionSyntax"/>.</summary>
public sealed class VariableDeclarationSyntax : SyntaxNode
{
    private SyntaxNode? _initializer;

    internal VariableDeclarationSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken VarKeyword => GetToken(0);
    public SyntaxToken Identifier => GetToken(1);
    public SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Initializer => (ExpressionSyntax)GetInlineSlot(ref _initializer, 3);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _initializer, 3, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVariableDeclaration(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVariableDeclaration(this);

    public VariableDeclarationSyntax Update(SyntaxToken varKeyword, SyntaxToken identifier, SyntaxToken equalsToken, ExpressionSyntax initializer)
        => varKeyword == VarKeyword && identifier == Identifier && equalsToken == EqualsToken && initializer == Initializer
            ? this
            : Detached<VariableDeclarationSyntax>(RequiredGreen(varKeyword, nameof(varKeyword)), RequiredGreen(identifier, nameof(identifier)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(initializer, nameof(initializer)));

    public VariableDeclarationSyntax WithVarKeyword(SyntaxToken varKeyword) => Update(varKeyword, Identifier, EqualsToken, Initializer);
    public VariableDeclarationSyntax WithIdentifier(SyntaxToken identifier) => Update(VarKeyword, identifier, EqualsToken, Initializer);
    public VariableDeclarationSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(VarKeyword, Identifier, equalsToken, Initializer);
    public VariableDeclarationSyntax WithInitializer(ExpressionSyntax initializer) => Update(VarKeyword, Identifier, EqualsToken, initializer);
}

/// <summary>The <c>RETURN expression</c> clause concluding a <see cref="VariableExpressionSyntax"/>.</summary>
public sealed class ReturnClauseSyntax : SyntaxNode
{
    private SyntaxNode? _expression;

    internal ReturnClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken ReturnKeyword => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitReturnClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitReturnClause(this);

    public ReturnClauseSyntax Update(SyntaxToken returnKeyword, ExpressionSyntax expression)
        => returnKeyword == ReturnKeyword && expression == Expression
            ? this
            : Detached<ReturnClauseSyntax>(RequiredGreen(returnKeyword, nameof(returnKeyword)), RequiredGreen(expression, nameof(expression)));

    public ReturnClauseSyntax WithReturnKeyword(SyntaxToken returnKeyword) => Update(returnKeyword, Expression);
    public ReturnClauseSyntax WithExpression(ExpressionSyntax expression) => Update(ReturnKeyword, expression);
}

/// <summary>A parenthesized UDF parameter list, such as <c>(x : INT64 VAL = 0)</c>.</summary>
public sealed class ParameterListSyntax : SyntaxNode
{
    private object? _parameters;

    internal ParameterListSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _parameters, list, listSlot, position);

    public SyntaxToken OpenParenToken => GetToken(0);
    public SeparatedSyntaxList<ParameterSyntax> Parameters => GetSeparatedList<ParameterSyntax>(1);
    public SyntaxToken CloseParenToken => GetToken(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitParameterList(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitParameterList(this);

    public ParameterListSyntax Update(SyntaxToken openParenToken, SeparatedSyntaxList<ParameterSyntax> parameters, SyntaxToken closeParenToken)
        => openParenToken == OpenParenToken && ReferenceEquals(parameters.Green, Parameters.Green) && closeParenToken == CloseParenToken
            ? this
            : Detached<ParameterListSyntax>(RequiredGreen(openParenToken, nameof(openParenToken)), parameters.Green, RequiredGreen(closeParenToken, nameof(closeParenToken)));

    public ParameterListSyntax WithOpenParenToken(SyntaxToken openParenToken) => Update(openParenToken, Parameters, CloseParenToken);
    public ParameterListSyntax WithParameters(SeparatedSyntaxList<ParameterSyntax> parameters) => Update(OpenParenToken, parameters, CloseParenToken);
    public ParameterListSyntax WithCloseParenToken(SyntaxToken closeParenToken) => Update(OpenParenToken, Parameters, closeParenToken);
}

/// <summary>A single UDF parameter declaration with optional type hints and default value.</summary>
public sealed class ParameterSyntax : SyntaxNode
{
    private SyntaxNode? _typeClause;
    private SyntaxNode? _default;

    internal ParameterSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken Identifier => GetToken(0);
    public ParameterTypeClauseSyntax? TypeClause => (ParameterTypeClauseSyntax?)GetInlineOptionalSlot(ref _typeClause, 1);
    public DefaultValueClauseSyntax? Default => (DefaultValueClauseSyntax?)GetInlineOptionalSlot(ref _default, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1 ? GetInlineSlotAt(ref _typeClause, 1, position) : GetInlineSlotAt(ref _default, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitParameter(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitParameter(this);

    public ParameterSyntax Update(SyntaxToken identifier, ParameterTypeClauseSyntax? typeClause, DefaultValueClauseSyntax? defaultValue)
        => identifier == Identifier && typeClause == TypeClause && defaultValue == Default
            ? this
            : Detached<ParameterSyntax>(RequiredGreen(identifier, nameof(identifier)), typeClause?.Green, defaultValue?.Green);

    public ParameterSyntax WithIdentifier(SyntaxToken identifier) => Update(identifier, TypeClause, Default);
    public ParameterSyntax WithTypeClause(ParameterTypeClauseSyntax? typeClause) => Update(Identifier, typeClause, Default);
    public ParameterSyntax WithDefault(DefaultValueClauseSyntax? defaultValue) => Update(Identifier, TypeClause, defaultValue);
}

/// <summary>The <c>: hints</c> type annotation clause attached to a <see cref="ParameterSyntax"/>.</summary>
public sealed class ParameterTypeClauseSyntax : SyntaxNode
{
    private object? _hints;

    internal ParameterTypeClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _hints, list, listSlot, position);

    public SyntaxToken ColonToken => GetToken(0);
    public SyntaxList<ParameterHintSyntax> Hints => GetList<ParameterHintSyntax>(1);
    public TypeHintSyntax? TypeHint => FirstOfKind<TypeHintSyntax>();
    public SubtypeHintSyntax? SubtypeHint => FirstOfKind<SubtypeHintSyntax>();
    public PassingModeHintSyntax? PassingModeHint => FirstOfKind<PassingModeHintSyntax>();

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitParameterTypeClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitParameterTypeClause(this);

    public ParameterTypeClauseSyntax Update(SyntaxToken colonToken, SyntaxList<ParameterHintSyntax> hints)
        => colonToken == ColonToken && ReferenceEquals(hints.Green, Hints.Green)
            ? this
            : Detached<ParameterTypeClauseSyntax>(RequiredGreen(colonToken, nameof(colonToken)), hints.Green);

    public ParameterTypeClauseSyntax WithColonToken(SyntaxToken colonToken) => Update(colonToken, Hints);
    public ParameterTypeClauseSyntax WithHints(SyntaxList<ParameterHintSyntax> hints) => Update(ColonToken, hints);

    private THint? FirstOfKind<THint>() where THint : ParameterHintSyntax
    {
        foreach (var hint in Hints)
            if (hint is THint match) return match;
        return null;
    }
}

/// <summary>A primary UDF parameter type hint such as <c>INT64</c>, <c>DECIMAL</c>, or <c>TABLE</c>.</summary>
public sealed class TypeHintSyntax : ParameterHintSyntax
{
    internal TypeHintSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public override SyntaxToken Token => GetToken(0);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitTypeHint(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitTypeHint(this);

    public TypeHintSyntax Update(SyntaxToken token)
        => token == Token ? this : Detached<TypeHintSyntax>(RequiredGreen(token, nameof(token)));

    public TypeHintSyntax WithToken(SyntaxToken token) => Update(token);
}

/// <summary>A UDF parameter subtype hint such as <c>SCALAR</c> or <c>VARIANT</c>.</summary>
public sealed class SubtypeHintSyntax : ParameterHintSyntax
{
    internal SubtypeHintSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public override SyntaxToken Token => GetToken(0);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitSubtypeHint(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitSubtypeHint(this);

    public SubtypeHintSyntax Update(SyntaxToken token)
        => token == Token ? this : Detached<SubtypeHintSyntax>(RequiredGreen(token, nameof(token)));

    public SubtypeHintSyntax WithToken(SyntaxToken token) => Update(token);
}

/// <summary>A UDF parameter passing-mode hint such as <c>VAL</c> or <c>EXPR</c>.</summary>
public sealed class PassingModeHintSyntax : ParameterHintSyntax
{
    internal PassingModeHintSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public override SyntaxToken Token => GetToken(0);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitPassingModeHint(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitPassingModeHint(this);

    public PassingModeHintSyntax Update(SyntaxToken token)
        => token == Token ? this : Detached<PassingModeHintSyntax>(RequiredGreen(token, nameof(token)));

    public PassingModeHintSyntax WithToken(SyntaxToken token) => Update(token);
}

/// <summary>The <c>= expression</c> default value clause on a <see cref="ParameterSyntax"/>.</summary>
public sealed class DefaultValueClauseSyntax : SyntaxNode
{
    private SyntaxNode? _expression;

    internal DefaultValueClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken EqualsToken => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitDefaultValueClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitDefaultValueClause(this);

    public DefaultValueClauseSyntax Update(SyntaxToken equalsToken, ExpressionSyntax expression)
        => equalsToken == EqualsToken && expression == Expression
            ? this
            : Detached<DefaultValueClauseSyntax>(RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)));

    public DefaultValueClauseSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(equalsToken, Expression);
    public DefaultValueClauseSyntax WithExpression(ExpressionSyntax expression) => Update(EqualsToken, expression);
}

/// <summary>Structured trivia node holding unexpected tokens skipped during error recovery.</summary>
public sealed class SkippedTokensSyntax : SyntaxNode
{
    internal SkippedTokensSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxTokenList Tokens => GetTokenList(0);
    public override bool IsRecoveryNode => true;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitSkippedTokens(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitSkippedTokens(this);

    public SkippedTokensSyntax Update(SyntaxTokenList tokens)
        => ReferenceEquals(tokens.Green, Tokens.Green) ? this : Detached<SkippedTokensSyntax>(tokens.Green);

    public SkippedTokensSyntax WithTokens(SyntaxTokenList tokens) => Update(tokens);
}
