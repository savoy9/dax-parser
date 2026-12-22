namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// A positionless green syntax node with ordered child slots in source order.
/// Specialized arity subclasses (0, 1, 2, 3, N) avoid unused slot fields and slot arrays on small nodes.
/// </summary>
internal abstract class GreenSyntaxNode : GreenNode
{
    private protected GreenSyntaxNode(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics)
        : base(kind, diagnostics)
    {
    }

    internal static GreenSyntaxNode Create(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode0(kind, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode? s0, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode1(kind, s0, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode? s0, GreenNode? s1, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode2(kind, s0, s1, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode3(kind, s0, s1, s2, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode4(kind, s0, s1, s2, s3, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => new GreenSyntaxNode5(kind, s0, s1, s2, s3, s4, diagnostics);

    internal static GreenSyntaxNode Create(SyntaxKind kind, GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onSlotVisit = null)
    {
        if (onSlotVisit is null)
        {
            return slots.Length switch
            {
                0 => new GreenSyntaxNode0(kind, diagnostics),
                1 => new GreenSyntaxNode1(kind, slots[0], diagnostics),
                2 => new GreenSyntaxNode2(kind, slots[0], slots[1], diagnostics),
                3 => new GreenSyntaxNode3(kind, slots[0], slots[1], slots[2], diagnostics),
                4 => new GreenSyntaxNode4(kind, slots[0], slots[1], slots[2], slots[3], diagnostics),
                5 => new GreenSyntaxNode5(kind, slots[0], slots[1], slots[2], slots[3], slots[4], diagnostics),
                _ => new GreenSyntaxNodeN(kind, slots, diagnostics, null)
            };
        }
        return new GreenSyntaxNodeN(kind, slots, diagnostics, onSlotVisit);
    }

    private protected static GreenFlags InitFlags(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics)
    {
        var flags = FlagsFor(diagnostics);
        if (kind is SyntaxKind.MissingExpression or SyntaxKind.SkippedTokens or SyntaxKind.UnknownStatement)
            flags |= GreenFlags.RecoveryNode;
        return flags;
    }

    internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
        => Rebuild(Concat(Diagnostics, diagnostics));

    private protected abstract GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics);

    internal virtual SyntaxNode CreateRed(SyntaxNode? parent, int position, DaxSyntaxTree tree) => Kind switch
    {
        SyntaxKind.ParenthesizedExpression => new ParenthesizedExpressionSyntax(this, parent, position, tree),
        SyntaxKind.PrefixUnaryExpression => new PrefixUnaryExpressionSyntax(this, parent, position, tree),
        SyntaxKind.BinaryExpression => new BinaryExpressionSyntax(this, parent, position, tree),
        SyntaxKind.MembershipExpression => new MembershipExpressionSyntax(this, parent, position, tree),
        SyntaxKind.CallExpression => new CallExpressionSyntax(this, parent, position, tree),
        SyntaxKind.LiteralExpression => new LiteralExpressionSyntax(this, parent, position, tree),
        SyntaxKind.VariationExpression => new VariationExpressionSyntax(this, parent, position, tree),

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

    private sealed class GreenSyntaxNode0 : GreenSyntaxNode
    {
        internal GreenSyntaxNode0(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            FullWidth = 0;
            Flags = InitFlags(kind, diagnostics);
        }

        internal override int SlotCount => 0;
        internal override GreenNode? GetSlot(int index) => null;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode0(Kind, diagnostics);
    }

    private sealed class GreenSyntaxNode1 : GreenSyntaxNode
    {
        private readonly GreenNode? _s0;

        internal GreenSyntaxNode1(SyntaxKind kind, GreenNode? s0, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            _s0 = s0;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            if (s0 is not null) { width = s0.FullWidth; flags |= ChildFlags(s0); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 1;
        internal override GreenNode? GetSlot(int index) => _s0;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode1(Kind, _s0, diagnostics);
    }

    private sealed class GreenSyntaxNode2 : GreenSyntaxNode
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;

        internal GreenSyntaxNode2(SyntaxKind kind, GreenNode? s0, GreenNode? s1, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 2;
        internal override GreenNode? GetSlot(int index) => index == 0 ? _s0 : _s1;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode2(Kind, _s0, _s1, diagnostics);
    }

    private sealed class GreenSyntaxNode3 : GreenSyntaxNode
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;

        internal GreenSyntaxNode3(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 3;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, _ => _s2 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode3(Kind, _s0, _s1, _s2, diagnostics);
    }

    private sealed class GreenSyntaxNode4 : GreenSyntaxNode
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;
        private readonly GreenNode? _s3;

        internal GreenSyntaxNode4(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            _s3 = s3;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            if (s3 is not null) { width += s3.FullWidth; flags |= ChildFlags(s3); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 4;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, 2 => _s2, _ => _s3 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode4(Kind, _s0, _s1, _s2, _s3, diagnostics);
    }

    private sealed class GreenSyntaxNode5 : GreenSyntaxNode
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;
        private readonly GreenNode? _s3;
        private readonly GreenNode? _s4;

        internal GreenSyntaxNode5(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(kind, diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            _s3 = s3;
            _s4 = s4;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            if (s3 is not null) { width += s3.FullWidth; flags |= ChildFlags(s3); }
            if (s4 is not null) { width += s4.FullWidth; flags |= ChildFlags(s4); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 5;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, 2 => _s2, 3 => _s3, _ => _s4 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNode5(Kind, _s0, _s1, _s2, _s3, _s4, diagnostics);
    }

    private sealed class GreenSyntaxNodeN : GreenSyntaxNode
    {
        private readonly GreenNode?[] _slots;

        internal GreenSyntaxNodeN(SyntaxKind kind, GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(kind, diagnostics)
        {
            _slots = slots;
            var flags = InitFlags(kind, diagnostics);
            var width = 0;
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot is not null) { width += slot.FullWidth; flags |= ChildFlags(slot); }
                onSlotVisit?.Invoke();
            }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => _slots.Length;
        internal override GreenNode? GetSlot(int index) => _slots[index];
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxNodeN(Kind, _slots, diagnostics, null);
    }
}

/// <summary>Internal list container backing SyntaxList, SeparatedSyntaxList, and SyntaxTokenList.</summary>
internal abstract class GreenSyntaxList : GreenSyntaxNode
{
    internal static readonly GreenSyntaxList Empty = new GreenSyntaxListEmpty(null);

    private protected GreenSyntaxList(IReadOnlyList<DaxDiagnostic>? diagnostics)
        : base(SyntaxKind.None, diagnostics)
    {
    }

    internal static GreenSyntaxList Create(GreenNode? single, Action? onSlotVisit = null)
        => new GreenSyntaxList1(single, null, onSlotVisit);

    internal static GreenSyntaxList Create(GreenNode? s0, GreenNode? s1, Action? onSlotVisit = null)
        => new GreenSyntaxList2(s0, s1, null, onSlotVisit);

    internal static GreenSyntaxList Create(GreenNode? s0, GreenNode? s1, GreenNode? s2, Action? onSlotVisit = null)
        => new GreenSyntaxList3(s0, s1, s2, null, onSlotVisit);

    internal static GreenSyntaxList Create(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, Action? onSlotVisit = null)
        => new GreenSyntaxList4(s0, s1, s2, s3, null, onSlotVisit);

    internal static GreenSyntaxList Create(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4, Action? onSlotVisit = null)
        => new GreenSyntaxList5(s0, s1, s2, s3, s4, null, onSlotVisit);

    internal static GreenSyntaxList Create(GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onSlotVisit = null)
    {
        if (slots.Length == 0 && diagnostics is null) return Empty;
        if (onSlotVisit is null && diagnostics is null)
        {
            return slots.Length switch
            {
                1 => new GreenSyntaxList1(slots[0], null, null),
                2 => new GreenSyntaxList2(slots[0], slots[1], null, null),
                3 => new GreenSyntaxList3(slots[0], slots[1], slots[2], null, null),
                4 => new GreenSyntaxList4(slots[0], slots[1], slots[2], slots[3], null, null),
                5 => new GreenSyntaxList5(slots[0], slots[1], slots[2], slots[3], slots[4], null, null),
                _ => new GreenSyntaxListN(slots, null, null)
            };
        }
        return new GreenSyntaxListN(slots, diagnostics, onSlotVisit);
    }

    internal override bool IsList => true;

    internal override SyntaxNode CreateRed(SyntaxNode? parent, int position, DaxSyntaxTree tree)
        => throw new InvalidOperationException("A green list has no red node; project through a syntax list struct.");

    private sealed class GreenSyntaxListEmpty : GreenSyntaxList
    {
        internal GreenSyntaxListEmpty(IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(diagnostics)
        {
            FullWidth = 0;
            Flags = FlagsFor(diagnostics);
        }

        internal override int SlotCount => 0;
        internal override GreenNode? GetSlot(int index) => null;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxListEmpty(diagnostics);
    }

    private sealed class GreenSyntaxList1 : GreenSyntaxList
    {
        private readonly GreenNode? _s0;

        internal GreenSyntaxList1(GreenNode? s0, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _s0 = s0;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            if (s0 is not null) { width = s0.FullWidth; flags |= ChildFlags(s0); }
            onSlotVisit?.Invoke();
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 1;
        internal override GreenNode? GetSlot(int index) => _s0;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxList1(_s0, diagnostics, null);
    }

    private sealed class GreenSyntaxList2 : GreenSyntaxList
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;

        internal GreenSyntaxList2(GreenNode? s0, GreenNode? s1, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 2;
        internal override GreenNode? GetSlot(int index) => index == 0 ? _s0 : _s1;
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxList2(_s0, _s1, diagnostics, null);
    }

    private sealed class GreenSyntaxList3 : GreenSyntaxList
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;

        internal GreenSyntaxList3(GreenNode? s0, GreenNode? s1, GreenNode? s2, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); onSlotVisit(); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 3;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, _ => _s2 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxList3(_s0, _s1, _s2, diagnostics, null);
    }

    private sealed class GreenSyntaxList4 : GreenSyntaxList
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;
        private readonly GreenNode? _s3;

        internal GreenSyntaxList4(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            _s3 = s3;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            if (s3 is not null) { width += s3.FullWidth; flags |= ChildFlags(s3); }
            if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); onSlotVisit(); onSlotVisit(); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 4;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, 2 => _s2, _ => _s3 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxList4(_s0, _s1, _s2, _s3, diagnostics, null);
    }

    private sealed class GreenSyntaxList5 : GreenSyntaxList
    {
        private readonly GreenNode? _s0;
        private readonly GreenNode? _s1;
        private readonly GreenNode? _s2;
        private readonly GreenNode? _s3;
        private readonly GreenNode? _s4;

        internal GreenSyntaxList5(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            _s3 = s3;
            _s4 = s4;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            if (s0 is not null) { width += s0.FullWidth; flags |= ChildFlags(s0); }
            if (s1 is not null) { width += s1.FullWidth; flags |= ChildFlags(s1); }
            if (s2 is not null) { width += s2.FullWidth; flags |= ChildFlags(s2); }
            if (s3 is not null) { width += s3.FullWidth; flags |= ChildFlags(s3); }
            if (s4 is not null) { width += s4.FullWidth; flags |= ChildFlags(s4); }
            if (onSlotVisit is not null) { onSlotVisit(); onSlotVisit(); onSlotVisit(); onSlotVisit(); onSlotVisit(); }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => 5;
        internal override GreenNode? GetSlot(int index) => index switch { 0 => _s0, 1 => _s1, 2 => _s2, 3 => _s3, _ => _s4 };
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxList5(_s0, _s1, _s2, _s3, _s4, diagnostics, null);
    }

    private sealed class GreenSyntaxListN : GreenSyntaxList
    {
        private readonly GreenNode?[] _slots;

        internal GreenSyntaxListN(GreenNode?[] slots, IReadOnlyList<DaxDiagnostic>? diagnostics, Action? onSlotVisit)
            : base(diagnostics)
        {
            _slots = slots;
            var flags = FlagsFor(diagnostics);
            var width = 0;
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot is not null) { width += slot.FullWidth; flags |= ChildFlags(slot); }
                onSlotVisit?.Invoke();
            }
            FullWidth = width;
            Flags = flags;
        }

        internal override int SlotCount => _slots.Length;
        internal override GreenNode? GetSlot(int index) => _slots[index];
        private protected override GreenSyntaxNode Rebuild(IReadOnlyList<DaxDiagnostic>? diagnostics)
            => new GreenSyntaxListN(_slots, diagnostics, null);
    }
}
