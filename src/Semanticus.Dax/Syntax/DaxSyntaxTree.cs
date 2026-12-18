using System.Diagnostics.CodeAnalysis;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// One parsed DAX syntax tree. Root type is determined solely by <see cref="Options"/>.<see cref="DaxParseOptions.SourceKind"/>.
/// </summary>
public sealed class DaxSyntaxTree
{
    private readonly GreenSyntaxNode _greenRoot;
    private CompilationUnitSyntax? _root;

    private DaxSyntaxTree(DaxSourceText text, DaxParseOptions options, GreenSyntaxNode greenRoot)
    {
        Text = text;
        Options = options;
        _greenRoot = greenRoot;
    }

    public DaxSourceText Text { get; }
    public DaxParseOptions Options { get; }

    public CompilationUnitSyntax Root
        => _root ??= (CompilationUnitSyntax)_greenRoot.CreateRed(null, 0, this);

    // ---- entrypoints ----

    public static DaxSyntaxTree Parse(DaxSourceText text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        var effective = options ?? DaxParseOptions.Default;
        return new DaxSyntaxTree(text, effective, DaxParser.ParseRoot(text, effective, cancellationToken));
    }

    public static DaxSyntaxTree ParseExpression(string text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        var effective = options ?? DaxParseOptions.Default;
        if (GetRootFamily(effective.SourceKind) != DaxRootFamily.Expression)
            throw new ArgumentException($"ParseExpression requires an expression source kind; {effective.SourceKind} maps to the {GetRootFamily(effective.SourceKind)} root.", nameof(options));
        return Parse(DaxSourceText.From(text), effective, cancellationToken);
    }

    public static DaxSyntaxTree ParseUdfBody(string text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
        => ParseWithKind(text, DaxSourceKind.UdfBody, options, cancellationToken);

    public static DaxSyntaxTree ParseQuery(string text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
        => ParseWithKind(text, DaxSourceKind.Query, options, cancellationToken);

    public static DaxSyntaxTree ParseVisualCalculation(string text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
        => ParseWithKind(text, DaxSourceKind.VisualCalculation, options, cancellationToken);

    public static DaxSyntaxTree ParseFormulaDefinition(string text, DaxParseOptions? options = null, CancellationToken cancellationToken = default)
        => ParseWithKind(text, DaxSourceKind.FormulaDefinition, options, cancellationToken);

    // ---- typed root accessors ----

    public ExpressionCompilationUnitSyntax GetExpressionRoot()
        => GetRootAs<ExpressionCompilationUnitSyntax>("expression");

    public bool TryGetExpressionRoot([NotNullWhen(true)] out ExpressionCompilationUnitSyntax? root)
        => TryGetRootAs(out root);

    public UdfBodyCompilationUnitSyntax GetUdfBodyRoot()
        => GetRootAs<UdfBodyCompilationUnitSyntax>("UDF-body");

    public bool TryGetUdfBodyRoot([NotNullWhen(true)] out UdfBodyCompilationUnitSyntax? root)
        => TryGetRootAs(out root);

    public QueryCompilationUnitSyntax GetQueryRoot()
        => GetRootAs<QueryCompilationUnitSyntax>("query");

    public bool TryGetQueryRoot([NotNullWhen(true)] out QueryCompilationUnitSyntax? root)
        => TryGetRootAs(out root);

    public VisualCalculationCompilationUnitSyntax GetVisualCalculationRoot()
        => GetRootAs<VisualCalculationCompilationUnitSyntax>("visual-calculation");

    public bool TryGetVisualCalculationRoot([NotNullWhen(true)] out VisualCalculationCompilationUnitSyntax? root)
        => TryGetRootAs(out root);

    public FormulaDefinitionCompilationUnitSyntax GetFormulaDefinitionRoot()
        => GetRootAs<FormulaDefinitionCompilationUnitSyntax>("formula-definition");

    public bool TryGetFormulaDefinitionRoot([NotNullWhen(true)] out FormulaDefinitionCompilationUnitSyntax? root)
        => TryGetRootAs(out root);

    // ---- diagnostics, line mapping, edits ----

    public IReadOnlyList<DaxDiagnostic> GetDiagnostics(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_greenRoot.ContainsDiagnostics) return Array.Empty<DaxDiagnostic>();
        var collected = new List<DaxDiagnostic>();
        DiagnosticCollector.Collect(_greenRoot, collected);
        return DiagnosticCollector.Sorted(collected);
    }

    public LinePosition GetLinePosition(int position) => Text.GetLinePosition(position);

    public LinePositionSpan GetLineSpan(TextSpan span) => Text.GetLineSpan(span);

    public DaxSyntaxTree WithChangedText(DaxSourceText newText, CancellationToken cancellationToken = default)
        => Parse(newText, Options, cancellationToken);

    /// <summary>
    /// Applies one or more non-overlapping <see cref="TextChange"/> edits to <see cref="Text"/> and returns a
    /// reparsed syntax tree with the same <see cref="Options"/> (or this instance if no changes were provided).
    /// </summary>
    public DaxSyntaxTree WithChanges(params TextChange[] changes)
        => WithChanges((IEnumerable<TextChange>)changes);

    /// <summary>
    /// Applies non-overlapping <see cref="TextChange"/> edits to <see cref="Text"/> and returns a
    /// reparsed syntax tree with the same <see cref="Options"/> (or this instance if no changes were provided).
    /// </summary>
    public DaxSyntaxTree WithChanges(IEnumerable<TextChange> changes, CancellationToken cancellationToken = default)
    {
        var updated = Text.WithChanges(changes);
        return ReferenceEquals(updated, Text) ? this : Parse(updated, Options, cancellationToken);
    }

    // ---- source kind -> root family ----

    internal static DaxRootFamily GetRootFamily(DaxSourceKind kind) => kind switch
    {
        DaxSourceKind.Expression or DaxSourceKind.Measure or DaxSourceKind.CalculatedColumn or
        DaxSourceKind.CalculatedTable or DaxSourceKind.CalculationItem or DaxSourceKind.FormatStringExpression or
        DaxSourceKind.RowLevelSecurity or DaxSourceKind.DetailRows or DaxSourceKind.DataCoverage
            => DaxRootFamily.Expression,

        DaxSourceKind.UdfBody => DaxRootFamily.UdfBody,
        DaxSourceKind.Query => DaxRootFamily.Query,
        DaxSourceKind.VisualCalculation => DaxRootFamily.VisualCalculation,
        DaxSourceKind.FormulaDefinition => DaxRootFamily.FormulaDefinition,

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped DaxSourceKind.")
    };

    private static readonly DaxParseOptions UdfBodyDefault = new() { SourceKind = DaxSourceKind.UdfBody };
    private static readonly DaxParseOptions QueryDefault = new() { SourceKind = DaxSourceKind.Query };
    private static readonly DaxParseOptions VisualCalculationDefault = new() { SourceKind = DaxSourceKind.VisualCalculation };
    private static readonly DaxParseOptions FormulaDefinitionDefault = new() { SourceKind = DaxSourceKind.FormulaDefinition };

    private static DaxSyntaxTree ParseWithKind(string text, DaxSourceKind kind, DaxParseOptions? options, CancellationToken cancellationToken)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        DaxParseOptions effective;
        if (options is null)
        {
            effective = kind switch
            {
                DaxSourceKind.UdfBody => UdfBodyDefault,
                DaxSourceKind.Query => QueryDefault,
                DaxSourceKind.VisualCalculation => VisualCalculationDefault,
                DaxSourceKind.FormulaDefinition => FormulaDefinitionDefault,
                _ => new DaxParseOptions { SourceKind = kind }
            };
        }
        else if (options.SourceKind == kind)
        {
            effective = options;
        }
        else
        {
            effective = new DaxParseOptions
            {
                LanguageVersion = options.LanguageVersion,
                SourceKind = kind,
                AllowLeadingEquals = options.AllowLeadingEquals,
                TargetCapabilities = options.TargetCapabilities,
                MaximumNestingDepth = options.MaximumNestingDepth
            };
        }
        return Parse(DaxSourceText.From(text), effective, cancellationToken);
    }

    private TRoot GetRootAs<TRoot>(string familyLabel) where TRoot : CompilationUnitSyntax
        => Root as TRoot
           ?? throw new InvalidOperationException($"Source kind {Options.SourceKind} maps to the {GetRootFamily(Options.SourceKind)} root, not the {familyLabel} root.");

    private bool TryGetRootAs<TRoot>([NotNullWhen(true)] out TRoot? root) where TRoot : CompilationUnitSyntax
    {
        root = Root as TRoot;
        return root is not null;
    }
}

internal enum DaxRootFamily
{
    Expression,
    UdfBody,
    Query,
    VisualCalculation,
    FormulaDefinition
}
