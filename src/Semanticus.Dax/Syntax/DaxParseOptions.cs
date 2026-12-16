namespace Semanticus.Dax.Syntax;

/// <summary>Identifies the DAX syntactic root kind expected when parsing a source buffer.</summary>
public enum DaxSourceKind
{
    Expression,
    Measure,
    CalculatedColumn,
    CalculatedTable,
    CalculationItem,
    FormatStringExpression,
    RowLevelSecurity,
    DetailRows,
    DataCoverage,
    UdfBody,
    Query,
    VisualCalculation,
    FormulaDefinition
}

/// <summary>Target DAX grammar version used when configuring <see cref="DaxParseOptions"/>.</summary>
public enum DaxLanguageVersion
{
    V1,
    Latest
}

/// <summary>Host capability carrier passed through to the binder; never read by the parser.</summary>
public sealed class DaxTargetCapabilities
{
    private static readonly IReadOnlySet<string> EmptySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static DaxTargetCapabilities Unknown { get; } = new();

    public DaxTargetCapabilities(int? compatibilityLevel = null, string? productVersion = null, IEnumerable<string>? capabilities = null)
    {
        CompatibilityLevel = compatibilityLevel;
        ProductVersion = productVersion;
        Capabilities = capabilities is null ? EmptySet : new HashSet<string>(capabilities, StringComparer.OrdinalIgnoreCase);
    }

    public int? CompatibilityLevel { get; }
    public string? ProductVersion { get; }
    public IReadOnlySet<string> Capabilities { get; }
    public bool Has(string capability) => Capabilities.Contains(capability);
}

/// <summary>Configuration options controlling how <see cref="DaxSyntaxTree"/> parses DAX source text.</summary>
public sealed class DaxParseOptions
{
    public static DaxParseOptions Default { get; } = new();

    public DaxLanguageVersion LanguageVersion { get; init; } = DaxLanguageVersion.V1;
    public DaxSourceKind SourceKind { get; init; } = DaxSourceKind.Expression;
    public bool AllowLeadingEquals { get; init; }
    public DaxTargetCapabilities? TargetCapabilities { get; init; }
    public int MaximumNestingDepth { get; init; } = 256;
}
