namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// A positionless green syntax node with ordered child slots in source order.
/// Nodes with 0-3 slots store them inline without allocating a slot array.
/// </summary>
internal class GreenSyntaxNode : GreenNode
{
    private readonly GreenNode? _slot0;
    private readonly GreenNode? _slot1;
    private readonly GreenNode? _slot2;
    private readonly GreenNode?[]? _slots;
    private readonly int _slotCount;

    internal GreenSyntaxNode(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _slotCount = 0;
        FullWidth = 0;
        Flags = InitFlags(kind, diagnostics);
    }

    internal GreenSyntaxNode(SyntaxKind kind, GreenNode? s0, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _slot0 = s0;
        _slotCount = 1;
        var flags = InitFlags(kind, diagnostics);
        var width = 0;
        if (s0 is not null) { width += s0.FullWidth; flags |= s0.Flags; }
        FullWidth = width;
        Flags = flags;
    }

    internal GreenSyntaxNode(SyntaxKind kind, GreenNode? s0, GreenNode? s1, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _slot0 = s0;
        _slot1 = s1;
        _slotCount = 2;
        var flags = InitFlags(kind, diagnostics);
        var width = 0;
        if (s0 is not null) { width += s0.FullWidth; flags |= s0.Flags; }
        if (s1 is not null) { width += s1.FullWidth; flags |= s1.Flags; }
        FullWidth = width;
        Flags = flags;
    }

    internal GreenSyntaxNode(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _slot0 = s0;
        _slot1 = s1;
        _slot2 = s2;
        _slotCount = 3;
        var flags = InitFlags(kind, diagnostics);
        var width = 0;
        if (s0 is not null) { width += s0.FullWidth; flags |= s0.Flags; }
        if (s1 is not null) { width += s1.FullWidth; flags |= s1.Flags; }
        if (s2 is not null) { width += s2.FullWidth; flags |= s2.Flags; }
        FullWidth = width;
        Flags = flags;
    }

    internal GreenSyntaxNode(SyntaxKind kind, GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onSlotVisit = null)
        : base(kind, diagnostics)
    {
        _slots = slots;
        _slotCount = slots.Length;

        var flags = InitFlags(kind, diagnostics);
        var width = 0;
        foreach (var slot in slots)
        {
            if (slot is not null) { width += slot.FullWidth; flags |= slot.Flags; }
            onSlotVisit?.Invoke();
        }

        FullWidth = width;
        Flags = flags;
    }

    private static GreenFlags InitFlags(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics)
    {
        var flags = FlagsFor(diagnostics);
        if (kind is SyntaxKind.MissingExpression or SyntaxKind.SkippedTokens or SyntaxKind.UnknownStatement)
            flags |= GreenFlags.RecoveryNode;
        return flags;
    }

    internal override int SlotCount => _slotCount;

    internal override GreenNode? GetSlot(int index)
        => _slots is not null ? _slots[index] : index switch { 0 => _slot0, 1 => _slot1, _ => _slot2 };

    internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
        => Rebuild(Concat(Diagnostics, diagnostics));

    private protected virtual GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
        => _slots is not null
            ? new GreenSyntaxNode(Kind, _slots, diagnostics)
            : _slotCount switch
            {
                0 => new GreenSyntaxNode(Kind, diagnostics),
                1 => new GreenSyntaxNode(Kind, _slot0, diagnostics),
                2 => new GreenSyntaxNode(Kind, _slot0, _slot1, diagnostics),
                _ => new GreenSyntaxNode(Kind, _slot0, _slot1, _slot2, diagnostics)
            };

    internal virtual SyntaxNode CreateRed(SyntaxNode? parent, int position, DaxSyntaxTree tree) => Kind switch
    {
        SyntaxKind.ParenthesizedExpression => new ParenthesizedExpressionSyntax(this, parent, position, tree),
        SyntaxKind.PrefixUnaryExpression => new PrefixUnaryExpressionSyntax(this, parent, position, tree),
        SyntaxKind.BinaryExpression => new BinaryExpressionSyntax(this, parent, position, tree),
        SyntaxKind.MembershipExpression => new MembershipExpressionSyntax(this, parent, position, tree),
        SyntaxKind.CallExpression => new CallExpressionSyntax(this, parent, position, tree),
        SyntaxKind.LiteralExpression => new LiteralExpressionSyntax(this, parent, position, tree),

        SyntaxKind.IdentifierName => new IdentifierNameSyntax(this, parent, position, tree),
        SyntaxKind.QuotedName => new QuotedNameSyntax(this, parent, position, tree),
        SyntaxKind.BracketedName => new BracketedNameSyntax(this, parent, position, tree),
        SyntaxKind.QualifiedName => new QualifiedNameSyntax(this, parent, position, tree),
        SyntaxKind.DottedName => new DottedNameSyntax(this, parent, position, tree),

        SyntaxKind.ArgumentList => new ArgumentListSyntax(this, parent, position, tree),
        SyntaxKind.Argument => new ArgumentSyntax(this, parent, position, tree),
        SyntaxKind.OmittedArgument => new OmittedArgumentSyntax(this, parent, position, tree),

        SyntaxKind.VariableExpression => new VariableExpressionSyntax(this, parent, position, tree),
        SyntaxKind.VariableDeclaration => new VariableDeclarationSyntax(this, parent, position, tree),
        SyntaxKind.ReturnClause => new ReturnClauseSyntax(this, parent, position, tree),

        SyntaxKind.TableConstructorExpression => new TableConstructorExpressionSyntax(this, parent, position, tree),
        SyntaxKind.RowConstructorExpression => new RowConstructorExpressionSyntax(this, parent, position, tree),

        SyntaxKind.LambdaExpression => new LambdaExpressionSyntax(this, parent, position, tree),
        SyntaxKind.ParameterList => new ParameterListSyntax(this, parent, position, tree),
        SyntaxKind.Parameter => new ParameterSyntax(this, parent, position, tree),
        SyntaxKind.ParameterTypeClause => new ParameterTypeClauseSyntax(this, parent, position, tree),
        SyntaxKind.TypeHint => new TypeHintSyntax(this, parent, position, tree),
        SyntaxKind.SubtypeHint => new SubtypeHintSyntax(this, parent, position, tree),
        SyntaxKind.PassingModeHint => new PassingModeHintSyntax(this, parent, position, tree),
        SyntaxKind.DefaultValueClause => new DefaultValueClauseSyntax(this, parent, position, tree),

        SyntaxKind.ExpressionCompilationUnit => new ExpressionCompilationUnitSyntax(this, parent, position, tree),
        SyntaxKind.UdfBodyCompilationUnit => new UdfBodyCompilationUnitSyntax(this, parent, position, tree),
        SyntaxKind.QueryCompilationUnit => new QueryCompilationUnitSyntax(this, parent, position, tree),
        SyntaxKind.VisualCalculationCompilationUnit => new VisualCalculationCompilationUnitSyntax(this, parent, position, tree),
        SyntaxKind.FormulaDefinitionCompilationUnit => new FormulaDefinitionCompilationUnitSyntax(this, parent, position, tree),

        SyntaxKind.EvaluateStatement => new EvaluateStatementSyntax(this, parent, position, tree),
        SyntaxKind.OrderByClause => new OrderByClauseSyntax(this, parent, position, tree),
        SyntaxKind.OrderByItem => new OrderByItemSyntax(this, parent, position, tree),
        SyntaxKind.StartAtClause => new StartAtClauseSyntax(this, parent, position, tree),
        SyntaxKind.DefineSection => new DefineSectionSyntax(this, parent, position, tree),

        SyntaxKind.MeasureDefinition => new MeasureDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.ColumnDefinition => new ColumnDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.TableDefinition => new TableDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.QueryVariableDefinition => new QueryVariableDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.FunctionDefinition => new FunctionDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.MParameterDefinition => new MParameterDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.EntityDefinition => new EntityDefinitionSyntax(this, parent, position, tree),
        SyntaxKind.DefinitionAnnotation => new DefinitionAnnotationSyntax(this, parent, position, tree),

        SyntaxKind.VisualShapeClause => new VisualShapeClauseSyntax(this, parent, position, tree),
        SyntaxKind.VisualAxisClause => new VisualAxisClauseSyntax(this, parent, position, tree),
        SyntaxKind.VisualGroupClause => new VisualGroupClauseSyntax(this, parent, position, tree),
        SyntaxKind.VisualTotalClause => new VisualTotalClauseSyntax(this, parent, position, tree),
        SyntaxKind.VisualDensifyClause => new VisualDensifyClauseSyntax(this, parent, position, tree),

        SyntaxKind.SkippedTokens => new SkippedTokensSyntax(this, parent, position, tree),
        SyntaxKind.MissingExpression => new MissingExpressionSyntax(this, parent, position, tree),
        SyntaxKind.UnknownStatement => new UnknownStatementSyntax(this, parent, position, tree),

        _ => throw new InvalidOperationException($"Unmapped green node kind {Kind}.")
    };
}

/// <summary>Internal list container backing SyntaxList, SeparatedSyntaxList, and SyntaxTokenList.</summary>
internal sealed class GreenSyntaxList : GreenSyntaxNode
{
    internal static readonly GreenSyntaxList Empty = new(Array.Empty<GreenNode?>(), null);

    internal GreenSyntaxList(GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onSlotVisit = null)
        : base(SyntaxKind.None, slots, diagnostics, onSlotVisit) { }

    internal GreenSyntaxList(GreenNode? single, Action? onSlotVisit = null)
        : base(SyntaxKind.None, single)
    {
        onSlotVisit?.Invoke();
    }

    internal GreenSyntaxList(GreenNode? s0, GreenNode? s1, Action? onSlotVisit = null)
        : base(SyntaxKind.None, s0, s1)
    {
        if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); }
    }

    internal GreenSyntaxList(GreenNode? s0, GreenNode? s1, GreenNode? s2, Action? onSlotVisit = null)
        : base(SyntaxKind.None, s0, s1, s2)
    {
        if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); onSlotVisit(); }
    }

    internal override bool IsList => true;

    private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
    {
        var copy = new GreenNode?[SlotCount];
        for (var i = 0; i < copy.Length; i++) copy[i] = GetSlot(i);
        return new GreenSyntaxList(copy, diagnostics);
    }

    internal override SyntaxNode CreateRed(SyntaxNode? parent, int position, DaxSyntaxTree tree)
        => throw new InvalidOperationException("A green list has no red node; project through a syntax list struct.");
}
