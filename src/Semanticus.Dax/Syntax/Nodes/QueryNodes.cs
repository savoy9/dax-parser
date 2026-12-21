using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary><c>DEFINE definition*</c> section at the head of a DAX query.</summary>
public sealed class DefineSectionSyntax : SyntaxNode
{
    private object? _definitions;

    internal DefineSectionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _definitions, list, listSlot, position);

    public SyntaxToken DefineKeyword => GetToken(0);
    public SyntaxList<QueryDefinitionSyntax> Definitions => GetList<QueryDefinitionSyntax>(1);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitDefineSection(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitDefineSection(this);

    public DefineSectionSyntax Update(SyntaxToken defineKeyword, SyntaxList<QueryDefinitionSyntax> definitions)
        => defineKeyword == DefineKeyword && ReferenceEquals(definitions.Green, Definitions.Green)
            ? this
            : Detached<DefineSectionSyntax>(RequiredGreen(defineKeyword, nameof(defineKeyword)), definitions.Green);

    public DefineSectionSyntax WithDefineKeyword(SyntaxToken defineKeyword) => Update(defineKeyword, Definitions);
    public DefineSectionSyntax WithDefinitions(SyntaxList<QueryDefinitionSyntax> definitions) => Update(DefineKeyword, definitions);
}

/// <summary>Optional trailing metadata property annotation on a query definition (e.g. <c>FORMAT_STRING = "$#,0.00"</c>).</summary>
public sealed class DefinitionAnnotationSyntax : SyntaxNode
{
    private SyntaxNode? _value;

    internal DefinitionAnnotationSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken NameToken => GetToken(0);
    public SyntaxToken EqualsToken => GetToken(1);
    public ExpressionSyntax Value => (ExpressionSyntax)GetInlineSlot(ref _value, 2);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _value, 2, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitDefinitionAnnotation(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitDefinitionAnnotation(this);

    public DefinitionAnnotationSyntax Update(SyntaxToken nameToken, SyntaxToken equalsToken, ExpressionSyntax value)
        => nameToken == NameToken && equalsToken == EqualsToken && value == Value
            ? this
            : Detached<DefinitionAnnotationSyntax>(RequiredGreen(nameToken, nameof(nameToken)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(value, nameof(value)));

    public DefinitionAnnotationSyntax WithNameToken(SyntaxToken nameToken) => Update(nameToken, EqualsToken, Value);
    public DefinitionAnnotationSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(NameToken, equalsToken, Value);
    public DefinitionAnnotationSyntax WithValue(ExpressionSyntax value) => Update(NameToken, EqualsToken, value);
}

/// <summary><c>MEASURE target = expr [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class MeasureDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _expression;
    private object? _annotations;

    internal MeasureDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken MeasureKeyword => GetToken(0);
    public override SyntaxToken Keyword => MeasureKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _expression, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitMeasureDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitMeasureDefinition(this);

    public MeasureDefinitionSyntax Update(SyntaxToken measureKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression)
        => Update(measureKeyword, name, equalsToken, expression, Annotations);

    public MeasureDefinitionSyntax Update(SyntaxToken measureKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => measureKeyword == MeasureKeyword && name == Name && equalsToken == EqualsToken && expression == Expression && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<MeasureDefinitionSyntax>(RequiredGreen(measureKeyword, nameof(measureKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)), annotations.Green);

    public MeasureDefinitionSyntax WithMeasureKeyword(SyntaxToken measureKeyword) => Update(measureKeyword, Name, EqualsToken, Expression, Annotations);
    public MeasureDefinitionSyntax WithName(NameSyntax name) => Update(MeasureKeyword, name, EqualsToken, Expression, Annotations);
    public MeasureDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(MeasureKeyword, Name, equalsToken, Expression, Annotations);
    public MeasureDefinitionSyntax WithExpression(ExpressionSyntax expression) => Update(MeasureKeyword, Name, EqualsToken, expression, Annotations);
    public MeasureDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(MeasureKeyword, Name, EqualsToken, Expression, annotations);
}

/// <summary><c>COLUMN target = expr [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class ColumnDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _expression;
    private object? _annotations;

    internal ColumnDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken ColumnKeyword => GetToken(0);
    public override SyntaxToken Keyword => ColumnKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _expression, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitColumnDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitColumnDefinition(this);

    public ColumnDefinitionSyntax Update(SyntaxToken columnKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression)
        => Update(columnKeyword, name, equalsToken, expression, Annotations);

    public ColumnDefinitionSyntax Update(SyntaxToken columnKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => columnKeyword == ColumnKeyword && name == Name && equalsToken == EqualsToken && expression == Expression && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<ColumnDefinitionSyntax>(RequiredGreen(columnKeyword, nameof(columnKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)), annotations.Green);

    public ColumnDefinitionSyntax WithColumnKeyword(SyntaxToken columnKeyword) => Update(columnKeyword, Name, EqualsToken, Expression, Annotations);
    public ColumnDefinitionSyntax WithName(NameSyntax name) => Update(ColumnKeyword, name, EqualsToken, Expression, Annotations);
    public ColumnDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(ColumnKeyword, Name, equalsToken, Expression, Annotations);
    public ColumnDefinitionSyntax WithExpression(ExpressionSyntax expression) => Update(ColumnKeyword, Name, EqualsToken, expression, Annotations);
    public ColumnDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(ColumnKeyword, Name, EqualsToken, Expression, annotations);
}

/// <summary><c>TABLE target = expr [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class TableDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _expression;
    private object? _annotations;

    internal TableDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken TableKeyword => GetToken(0);
    public override SyntaxToken Keyword => TableKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _expression, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitTableDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitTableDefinition(this);

    public TableDefinitionSyntax Update(SyntaxToken tableKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression)
        => Update(tableKeyword, name, equalsToken, expression, Annotations);

    public TableDefinitionSyntax Update(SyntaxToken tableKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => tableKeyword == TableKeyword && name == Name && equalsToken == EqualsToken && expression == Expression && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<TableDefinitionSyntax>(RequiredGreen(tableKeyword, nameof(tableKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)), annotations.Green);

    public TableDefinitionSyntax WithTableKeyword(SyntaxToken tableKeyword) => Update(tableKeyword, Name, EqualsToken, Expression, Annotations);
    public TableDefinitionSyntax WithName(NameSyntax name) => Update(TableKeyword, name, EqualsToken, Expression, Annotations);
    public TableDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(TableKeyword, Name, equalsToken, Expression, Annotations);
    public TableDefinitionSyntax WithExpression(ExpressionSyntax expression) => Update(TableKeyword, Name, EqualsToken, expression, Annotations);
    public TableDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(TableKeyword, Name, EqualsToken, Expression, annotations);
}

/// <summary><c>VAR ident = expr</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class QueryVariableDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _initializer;

    internal QueryVariableDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken VarKeyword => GetToken(0);
    public override SyntaxToken Keyword => VarKeyword;
    public SyntaxToken Identifier => GetToken(1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Initializer => (ExpressionSyntax)GetInlineSlot(ref _initializer, 3);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _initializer, 3, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitQueryVariableDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitQueryVariableDefinition(this);

    public QueryVariableDefinitionSyntax Update(SyntaxToken varKeyword, SyntaxToken identifier, SyntaxToken equalsToken, ExpressionSyntax initializer)
        => varKeyword == VarKeyword && identifier == Identifier && equalsToken == EqualsToken && initializer == Initializer
            ? this
            : Detached<QueryVariableDefinitionSyntax>(RequiredGreen(varKeyword, nameof(varKeyword)), RequiredGreen(identifier, nameof(identifier)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(initializer, nameof(initializer)));

    public QueryVariableDefinitionSyntax WithVarKeyword(SyntaxToken varKeyword) => Update(varKeyword, Identifier, EqualsToken, Initializer);
    public QueryVariableDefinitionSyntax WithIdentifier(SyntaxToken identifier) => Update(VarKeyword, identifier, EqualsToken, Initializer);
    public QueryVariableDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(VarKeyword, Identifier, equalsToken, Initializer);
    public QueryVariableDefinitionSyntax WithInitializer(ExpressionSyntax initializer) => Update(VarKeyword, Identifier, EqualsToken, initializer);
}

/// <summary><c>FUNCTION name = lambda [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class FunctionDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _lambda;
    private object? _annotations;

    internal FunctionDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken FunctionKeyword => GetToken(0);
    public override SyntaxToken Keyword => FunctionKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public LambdaExpressionSyntax Lambda => (LambdaExpressionSyntax)GetInlineSlot(ref _lambda, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _lambda, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitFunctionDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitFunctionDefinition(this);

    public FunctionDefinitionSyntax Update(SyntaxToken functionKeyword, NameSyntax name, SyntaxToken equalsToken, LambdaExpressionSyntax lambda)
        => Update(functionKeyword, name, equalsToken, lambda, Annotations);

    public FunctionDefinitionSyntax Update(SyntaxToken functionKeyword, NameSyntax name, SyntaxToken equalsToken, LambdaExpressionSyntax lambda, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => functionKeyword == FunctionKeyword && name == Name && equalsToken == EqualsToken && lambda == Lambda && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<FunctionDefinitionSyntax>(RequiredGreen(functionKeyword, nameof(functionKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(lambda, nameof(lambda)), annotations.Green);

    public FunctionDefinitionSyntax WithFunctionKeyword(SyntaxToken functionKeyword) => Update(functionKeyword, Name, EqualsToken, Lambda, Annotations);
    public FunctionDefinitionSyntax WithName(NameSyntax name) => Update(FunctionKeyword, name, EqualsToken, Lambda, Annotations);
    public FunctionDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(FunctionKeyword, Name, equalsToken, Lambda, Annotations);
    public FunctionDefinitionSyntax WithLambda(LambdaExpressionSyntax lambda) => Update(FunctionKeyword, Name, EqualsToken, lambda, Annotations);
    public FunctionDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(FunctionKeyword, Name, EqualsToken, Lambda, annotations);
}

/// <summary><c>MPARAMETER name = expr [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class MParameterDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _expression;
    private object? _annotations;

    internal MParameterDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken MParameterKeyword => GetToken(0);
    public override SyntaxToken Keyword => MParameterKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _expression, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitMParameterDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitMParameterDefinition(this);

    public MParameterDefinitionSyntax Update(SyntaxToken mParameterKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => mParameterKeyword == MParameterKeyword && name == Name && equalsToken == EqualsToken && expression == Expression && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<MParameterDefinitionSyntax>(RequiredGreen(mParameterKeyword, nameof(mParameterKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)), annotations.Green);

    public MParameterDefinitionSyntax WithMParameterKeyword(SyntaxToken mParameterKeyword) => Update(mParameterKeyword, Name, EqualsToken, Expression, Annotations);
    public MParameterDefinitionSyntax WithName(NameSyntax name) => Update(MParameterKeyword, name, EqualsToken, Expression, Annotations);
    public MParameterDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(MParameterKeyword, Name, equalsToken, Expression, Annotations);
    public MParameterDefinitionSyntax WithExpression(ExpressionSyntax expression) => Update(MParameterKeyword, Name, EqualsToken, expression, Annotations);
    public MParameterDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(MParameterKeyword, Name, EqualsToken, Expression, annotations);
}

/// <summary><c>ENTITY name = expr [annotations]</c> inside a query <c>DEFINE</c> section.</summary>
public sealed class EntityDefinitionSyntax : QueryDefinitionSyntax
{
    private SyntaxNode? _name;
    private SyntaxNode? _expression;
    private object? _annotations;

    internal EntityDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken EntityKeyword => GetToken(0);
    public override SyntaxToken Keyword => EntityKeyword;
    public NameSyntax Name => (NameSyntax)GetInlineSlot(ref _name, 1);
    public override SyntaxToken EqualsToken => GetToken(2);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 3);
    public SyntaxList<DefinitionAnnotationSyntax> Annotations => GetList<DefinitionAnnotationSyntax>(4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _name, 1, position)
            : GetInlineSlotAt(ref _expression, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _annotations, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitEntityDefinition(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitEntityDefinition(this);

    public EntityDefinitionSyntax Update(SyntaxToken entityKeyword, NameSyntax name, SyntaxToken equalsToken, ExpressionSyntax expression, SyntaxList<DefinitionAnnotationSyntax> annotations)
        => entityKeyword == EntityKeyword && name == Name && equalsToken == EqualsToken && expression == Expression && ReferenceEquals(annotations.Green, Annotations.Green)
            ? this
            : Detached<EntityDefinitionSyntax>(RequiredGreen(entityKeyword, nameof(entityKeyword)), RequiredGreen(name, nameof(name)), RequiredGreen(equalsToken, nameof(equalsToken)), RequiredGreen(expression, nameof(expression)), annotations.Green);

    public EntityDefinitionSyntax WithEntityKeyword(SyntaxToken entityKeyword) => Update(entityKeyword, Name, EqualsToken, Expression, Annotations);
    public EntityDefinitionSyntax WithName(NameSyntax name) => Update(EntityKeyword, name, EqualsToken, Expression, Annotations);
    public EntityDefinitionSyntax WithEqualsToken(SyntaxToken equalsToken) => Update(EntityKeyword, Name, equalsToken, Expression, Annotations);
    public EntityDefinitionSyntax WithExpression(ExpressionSyntax expression) => Update(EntityKeyword, Name, EqualsToken, expression, Annotations);
    public EntityDefinitionSyntax WithAnnotations(SyntaxList<DefinitionAnnotationSyntax> annotations) => Update(EntityKeyword, Name, EqualsToken, Expression, annotations);
}

/// <summary><c>EVALUATE expr [ WITH VISUAL SHAPE ... ] [ ORDER BY ... ] [ START AT ... ]</c>.</summary>
public sealed class EvaluateStatementSyntax : QueryStatementSyntax
{
    private SyntaxNode? _expression;
    private SyntaxNode? _visualShape;
    private SyntaxNode? _orderBy;
    private SyntaxNode? _startAt;

    internal EvaluateStatementSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken EvaluateKeyword => GetToken(0);
    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot(ref _expression, 1);
    public VisualShapeClauseSyntax? VisualShape => (VisualShapeClauseSyntax?)GetInlineOptionalSlot(ref _visualShape, 2);
    public OrderByClauseSyntax? OrderBy => (OrderByClauseSyntax?)GetInlineOptionalSlot(ref _orderBy, 3);
    public StartAtClauseSyntax? StartAt => (StartAtClauseSyntax?)GetInlineOptionalSlot(ref _startAt, 4);

    internal override SyntaxNode GetNodeAt(int index, int position) => index switch
    {
        1 => GetInlineSlotAt(ref _expression, 1, position),
        2 => GetInlineSlotAt(ref _visualShape, 2, position),
        3 => GetInlineSlotAt(ref _orderBy, 3, position),
        _ => GetInlineSlotAt(ref _startAt, 4, position)
    };

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitEvaluateStatement(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitEvaluateStatement(this);

    public EvaluateStatementSyntax Update(
        SyntaxToken evaluateKeyword,
        ExpressionSyntax expression,
        VisualShapeClauseSyntax? visualShape,
        OrderByClauseSyntax? orderBy,
        StartAtClauseSyntax? startAt)
        => evaluateKeyword == EvaluateKeyword && expression == Expression && visualShape == VisualShape && orderBy == OrderBy && startAt == StartAt
            ? this
            : Detached<EvaluateStatementSyntax>(RequiredGreen(evaluateKeyword, nameof(evaluateKeyword)), RequiredGreen(expression, nameof(expression)), visualShape?.Green, orderBy?.Green, startAt?.Green);

    public EvaluateStatementSyntax WithEvaluateKeyword(SyntaxToken evaluateKeyword) => Update(evaluateKeyword, Expression, VisualShape, OrderBy, StartAt);
    public EvaluateStatementSyntax WithExpression(ExpressionSyntax expression) => Update(EvaluateKeyword, expression, VisualShape, OrderBy, StartAt);
    public EvaluateStatementSyntax WithVisualShape(VisualShapeClauseSyntax? visualShape) => Update(EvaluateKeyword, Expression, visualShape, OrderBy, StartAt);
    public EvaluateStatementSyntax WithOrderBy(OrderByClauseSyntax? orderBy) => Update(EvaluateKeyword, Expression, VisualShape, orderBy, StartAt);
    public EvaluateStatementSyntax WithStartAt(StartAtClauseSyntax? startAt) => Update(EvaluateKeyword, Expression, VisualShape, OrderBy, startAt);
}

/// <summary><c>ORDER BY item, ...</c> clause on an <c>EVALUATE</c> statement or visual axis.</summary>
public sealed class OrderByClauseSyntax : SyntaxNode
{
    private object? _items;

    internal OrderByClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _items, list, listSlot, position);

    public SyntaxToken OrderKeyword => GetToken(0);
    public SyntaxToken ByKeyword => GetToken(1);
    public SeparatedSyntaxList<OrderByItemSyntax> Items => GetSeparatedList<OrderByItemSyntax>(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitOrderByClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitOrderByClause(this);

    public OrderByClauseSyntax Update(SyntaxToken orderKeyword, SyntaxToken byKeyword, SeparatedSyntaxList<OrderByItemSyntax> items)
        => orderKeyword == OrderKeyword && byKeyword == ByKeyword && ReferenceEquals(items.Green, Items.Green)
            ? this
            : Detached<OrderByClauseSyntax>(RequiredGreen(orderKeyword, nameof(orderKeyword)), RequiredGreen(byKeyword, nameof(byKeyword)), items.Green);

    public OrderByClauseSyntax WithOrderKeyword(SyntaxToken orderKeyword) => Update(orderKeyword, ByKeyword, Items);
    public OrderByClauseSyntax WithByKeyword(SyntaxToken byKeyword) => Update(OrderKeyword, byKeyword, Items);
    public OrderByClauseSyntax WithItems(SeparatedSyntaxList<OrderByItemSyntax> items) => Update(OrderKeyword, ByKeyword, items);
}

/// <summary>One <c>expr [ ASC | DESC ]</c> entry in an <c>ORDER BY</c> clause.</summary>
public sealed class OrderByItemSyntax : SyntaxNode
{
    private SyntaxNode? _expression;

    internal OrderByItemSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public ExpressionSyntax Expression => (ExpressionSyntax)GetInlineSlot0(ref _expression);
    public SyntaxToken DirectionToken => GetToken(1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _expression, 0, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitOrderByItem(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitOrderByItem(this);

    public OrderByItemSyntax Update(ExpressionSyntax expression, SyntaxToken directionToken)
        => expression == Expression && directionToken == DirectionToken
            ? this
            : Detached<OrderByItemSyntax>(RequiredGreen(expression, nameof(expression)), directionToken.Green);

    public OrderByItemSyntax WithExpression(ExpressionSyntax expression) => Update(expression, DirectionToken);
    public OrderByItemSyntax WithDirectionToken(SyntaxToken directionToken) => Update(Expression, directionToken);
}

/// <summary><c>START AT expr, ...</c> clause on an <c>EVALUATE</c> statement.</summary>
public sealed class StartAtClauseSyntax : SyntaxNode
{
    private object? _values;

    internal StartAtClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _values, list, listSlot, position);

    public SyntaxToken StartKeyword => GetToken(0);
    public SyntaxToken AtKeyword => GetToken(1);
    public SeparatedSyntaxList<ExpressionSyntax> Values => GetSeparatedList<ExpressionSyntax>(2);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitStartAtClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitStartAtClause(this);

    public StartAtClauseSyntax Update(SyntaxToken startKeyword, SyntaxToken atKeyword, SeparatedSyntaxList<ExpressionSyntax> values)
        => startKeyword == StartKeyword && atKeyword == AtKeyword && ReferenceEquals(values.Green, Values.Green)
            ? this
            : Detached<StartAtClauseSyntax>(RequiredGreen(startKeyword, nameof(startKeyword)), RequiredGreen(atKeyword, nameof(atKeyword)), values.Green);

    public StartAtClauseSyntax WithStartKeyword(SyntaxToken startKeyword) => Update(startKeyword, AtKeyword, Values);
    public StartAtClauseSyntax WithAtKeyword(SyntaxToken atKeyword) => Update(StartKeyword, atKeyword, Values);
    public StartAtClauseSyntax WithValues(SeparatedSyntaxList<ExpressionSyntax> values) => Update(StartKeyword, AtKeyword, values);
}

/// <summary><c>WITH VISUAL SHAPE AXIS ... [DENSIFY "..."]</c> typed clause.</summary>
public sealed class VisualShapeClauseSyntax : SyntaxNode
{
    private object? _axes;
    private SyntaxNode? _densify;

    internal VisualShapeClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken WithKeyword => GetToken(0);
    public SyntaxToken VisualKeyword => GetToken(1);
    public SyntaxToken ShapeKeyword => GetToken(2);
    public SyntaxList<VisualAxisClauseSyntax> Axes => GetList<VisualAxisClauseSyntax>(3);
    public VisualDensifyClauseSyntax? Densify => (VisualDensifyClauseSyntax?)GetInlineOptionalSlot(ref _densify, 4);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _densify, 4, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _axes, list, listSlot, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualShapeClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualShapeClause(this);

    public VisualShapeClauseSyntax Update(
        SyntaxToken withKeyword,
        SyntaxToken visualKeyword,
        SyntaxToken shapeKeyword,
        SyntaxList<VisualAxisClauseSyntax> axes,
        VisualDensifyClauseSyntax? densify)
        => withKeyword == WithKeyword && visualKeyword == VisualKeyword && shapeKeyword == ShapeKeyword
           && ReferenceEquals(axes.Green, Axes.Green) && densify == Densify
            ? this
            : Detached<VisualShapeClauseSyntax>(
                RequiredGreen(withKeyword, nameof(withKeyword)),
                RequiredGreen(visualKeyword, nameof(visualKeyword)),
                RequiredGreen(shapeKeyword, nameof(shapeKeyword)),
                axes.Green,
                densify?.Green);

    public VisualShapeClauseSyntax WithWithKeyword(SyntaxToken withKeyword) => Update(withKeyword, VisualKeyword, ShapeKeyword, Axes, Densify);
    public VisualShapeClauseSyntax WithVisualKeyword(SyntaxToken visualKeyword) => Update(WithKeyword, visualKeyword, ShapeKeyword, Axes, Densify);
    public VisualShapeClauseSyntax WithShapeKeyword(SyntaxToken shapeKeyword) => Update(WithKeyword, VisualKeyword, shapeKeyword, Axes, Densify);
    public VisualShapeClauseSyntax WithAxes(SyntaxList<VisualAxisClauseSyntax> axes) => Update(WithKeyword, VisualKeyword, ShapeKeyword, axes, Densify);
    public VisualShapeClauseSyntax WithDensify(VisualDensifyClauseSyntax? densify) => Update(WithKeyword, VisualKeyword, ShapeKeyword, Axes, densify);
}

/// <summary><c>AXIS &lt;AxisId&gt; [GROUP ...] [TOTAL ...] [ORDER BY ...] [BLANKS FIRST|LAST]</c> inside <c>WITH VISUAL SHAPE</c>.</summary>
public sealed class VisualAxisClauseSyntax : SyntaxNode
{
    private SyntaxNode? _axisId;
    private object? _clauses;
    private SyntaxNode? _orderBy;

    internal VisualAxisClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken AxisKeyword => GetToken(0);
    public ExpressionSyntax AxisId => (ExpressionSyntax)GetInlineSlot(ref _axisId, 1);
    public SyntaxList<SyntaxNode> Clauses => GetList<SyntaxNode>(2);
    public OrderByClauseSyntax? OrderBy => (OrderByClauseSyntax?)GetInlineOptionalSlot(ref _orderBy, 3);
    public SyntaxToken BlanksToken => GetToken(4);
    public SyntaxToken BlanksPositionToken => GetToken(5);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 1
            ? GetInlineSlotAt(ref _axisId, 1, position)
            : GetInlineSlotAt(ref _orderBy, 3, position);

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _clauses, list, listSlot, position);

    public IEnumerable<VisualGroupClauseSyntax> Groups => Clauses.OfType<VisualGroupClauseSyntax>();
    public IEnumerable<VisualTotalClauseSyntax> Totals => Clauses.OfType<VisualTotalClauseSyntax>();

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualAxisClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualAxisClause(this);

    public VisualAxisClauseSyntax Update(
        SyntaxToken axisKeyword,
        ExpressionSyntax axisId,
        SyntaxList<SyntaxNode> clauses,
        OrderByClauseSyntax? orderBy,
        SyntaxToken blanksToken,
        SyntaxToken blanksPositionToken)
        => axisKeyword == AxisKeyword && axisId == AxisId && ReferenceEquals(clauses.Green, Clauses.Green)
           && orderBy == OrderBy && blanksToken == BlanksToken && blanksPositionToken == BlanksPositionToken
            ? this
            : Detached<VisualAxisClauseSyntax>(
                RequiredGreen(axisKeyword, nameof(axisKeyword)),
                RequiredGreen(axisId, nameof(axisId)),
                clauses.Green,
                orderBy?.Green,
                blanksToken.Green,
                blanksPositionToken.Green);

    public VisualAxisClauseSyntax WithAxisKeyword(SyntaxToken axisKeyword) => Update(axisKeyword, AxisId, Clauses, OrderBy, BlanksToken, BlanksPositionToken);
    public VisualAxisClauseSyntax WithAxisId(ExpressionSyntax axisId) => Update(AxisKeyword, axisId, Clauses, OrderBy, BlanksToken, BlanksPositionToken);
    public VisualAxisClauseSyntax WithClauses(SyntaxList<SyntaxNode> clauses) => Update(AxisKeyword, AxisId, clauses, OrderBy, BlanksToken, BlanksPositionToken);
    public VisualAxisClauseSyntax WithOrderBy(OrderByClauseSyntax? orderBy) => Update(AxisKeyword, AxisId, Clauses, orderBy, BlanksToken, BlanksPositionToken);
    public VisualAxisClauseSyntax WithBlanksToken(SyntaxToken blanksToken) => Update(AxisKeyword, AxisId, Clauses, OrderBy, blanksToken, BlanksPositionToken);
    public VisualAxisClauseSyntax WithBlanksPositionToken(SyntaxToken blanksPositionToken) => Update(AxisKeyword, AxisId, Clauses, OrderBy, BlanksToken, blanksPositionToken);
}

/// <summary><c>GROUP expr, ...</c> clause inside a <see cref="VisualAxisClauseSyntax"/>.</summary>
public sealed class VisualGroupClauseSyntax : SyntaxNode
{
    private object? _items;

    internal VisualGroupClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _items, list, listSlot, position);

    public SyntaxToken GroupKeyword => GetToken(0);
    public SeparatedSyntaxList<ExpressionSyntax> Items => GetSeparatedList<ExpressionSyntax>(1);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualGroupClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualGroupClause(this);

    public VisualGroupClauseSyntax Update(SyntaxToken groupKeyword, SeparatedSyntaxList<ExpressionSyntax> items)
        => groupKeyword == GroupKeyword && ReferenceEquals(items.Green, Items.Green)
            ? this
            : Detached<VisualGroupClauseSyntax>(RequiredGreen(groupKeyword, nameof(groupKeyword)), items.Green);

    public VisualGroupClauseSyntax WithGroupKeyword(SyntaxToken groupKeyword) => Update(groupKeyword, Items);
    public VisualGroupClauseSyntax WithItems(SeparatedSyntaxList<ExpressionSyntax> items) => Update(GroupKeyword, items);
}

/// <summary><c>TOTAL expr, ...</c> clause inside a <see cref="VisualAxisClauseSyntax"/>.</summary>
public sealed class VisualTotalClauseSyntax : SyntaxNode
{
    private object? _items;

    internal VisualTotalClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _items, list, listSlot, position);

    public SyntaxToken TotalKeyword => GetToken(0);
    public SeparatedSyntaxList<ExpressionSyntax> Items => GetSeparatedList<ExpressionSyntax>(1);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualTotalClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualTotalClause(this);

    public VisualTotalClauseSyntax Update(SyntaxToken totalKeyword, SeparatedSyntaxList<ExpressionSyntax> items)
        => totalKeyword == TotalKeyword && ReferenceEquals(items.Green, Items.Green)
            ? this
            : Detached<VisualTotalClauseSyntax>(RequiredGreen(totalKeyword, nameof(totalKeyword)), items.Green);

    public VisualTotalClauseSyntax WithTotalKeyword(SyntaxToken totalKeyword) => Update(totalKeyword, Items);
    public VisualTotalClauseSyntax WithItems(SeparatedSyntaxList<ExpressionSyntax> items) => Update(TotalKeyword, items);
}

/// <summary><c>DENSIFY &lt;string-literal&gt;</c> clause inside <see cref="VisualShapeClauseSyntax"/>.</summary>
public sealed class VisualDensifyClauseSyntax : SyntaxNode
{
    private SyntaxNode? _columnName;

    internal VisualDensifyClauseSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public SyntaxToken DensifyKeyword => GetToken(0);
    public ExpressionSyntax ColumnName => (ExpressionSyntax)GetInlineSlot(ref _columnName, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => GetInlineSlotAt(ref _columnName, 1, position);

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitVisualDensifyClause(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitVisualDensifyClause(this);

    public VisualDensifyClauseSyntax Update(SyntaxToken densifyKeyword, ExpressionSyntax columnName)
        => densifyKeyword == DensifyKeyword && columnName == ColumnName
            ? this
            : Detached<VisualDensifyClauseSyntax>(RequiredGreen(densifyKeyword, nameof(densifyKeyword)), RequiredGreen(columnName, nameof(columnName)));

    public VisualDensifyClauseSyntax WithDensifyKeyword(SyntaxToken densifyKeyword) => Update(densifyKeyword, ColumnName);
    public VisualDensifyClauseSyntax WithColumnName(ExpressionSyntax columnName) => Update(DensifyKeyword, columnName);
}

/// <summary>Recovery node preserving an unrecognized query statement without losing any tokens.</summary>
public sealed class UnknownStatementSyntax : QueryStatementSyntax
{
    internal UnknownStatementSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxTokenList Tokens => GetTokenList(0);
    public override bool IsRecoveryNode => true;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitUnknownStatement(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitUnknownStatement(this);

    public UnknownStatementSyntax Update(SyntaxTokenList tokens)
        => ReferenceEquals(tokens.Green, Tokens.Green) ? this : Detached<UnknownStatementSyntax>(tokens.Green);

    public UnknownStatementSyntax WithTokens(SyntaxTokenList tokens) => Update(tokens);
}
