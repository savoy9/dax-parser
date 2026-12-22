namespace Semanticus.Dax.Syntax;

/// <summary>
/// Public syntax-kind inventory. Numeric values are frozen.
/// Reserved ranges: 350-999, 1100-1199, 1300-1999, 2700-2999, 3500-3999, 4003-4099, 4100+.
/// </summary>
public enum SyntaxKind
{
    None = 0,

    // Punctuation and structural tokens (1-99)
    OpenParenToken = 1,
    CloseParenToken = 2,
    OpenBraceToken = 3,
    CloseBraceToken = 4,
    CommaToken = 5,
    DotToken = 6,
    AtToken = 7,
    ColonToken = 8,

    // Operator tokens (100-199)
    PlusToken = 100,
    MinusToken = 101,
    StarToken = 102,
    SlashToken = 103,
    CaretToken = 104,
    AmpersandToken = 105,
    EqualsToken = 106,
    StrictEqualsToken = 107,
    NotEqualsToken = 108,
    LessThanToken = 109,
    LessThanOrEqualsToken = 110,
    GreaterThanToken = 111,
    GreaterThanOrEqualsToken = 112,
    AndAndToken = 113,
    OrOrToken = 114,
    LambdaArrowToken = 115,

    // Literal tokens (200-249)
    IntegerLiteralToken = 200,
    DecimalLiteralToken = 201,
    ScientificLiteralToken = 202,
    DateLiteralToken = 203,
    StringLiteralToken = 204,

    // Name tokens (250-299)
    IdentifierToken = 250,
    QuotedIdentifierToken = 251,
    BracketedIdentifierToken = 252,

    // Terminal / recovery tokens (300-349)
    BadToken = 300,
    EndOfFileToken = 301,

    // Reserved-keyword tokens (1000-1099)
    DefineKeyword = 1000,
    EvaluateKeyword = 1001,
    OrderKeyword = 1002,
    ByKeyword = 1003,
    StartKeyword = 1004,
    AtKeyword = 1005,
    VarKeyword = 1006,
    ReturnKeyword = 1007,
    MeasureKeyword = 1008,
    ColumnKeyword = 1009,
    TableKeyword = 1010,
    FunctionKeyword = 1011,
    WithKeyword = 1012,
    VisualKeyword = 1013,
    ShapeKeyword = 1014,
    AxisKeyword = 1015,
    GroupKeyword = 1016,
    TotalKeyword = 1017,
    DensifyKeyword = 1018,
    InKeyword = 1019,
    NotKeyword = 1020,

    // Trivia kinds (1200-1299)
    WhitespaceTrivia = 1200,
    EndOfLineTrivia = 1201,
    ByteOrderMarkTrivia = 1202,
    SlashSlashCommentTrivia = 1203,
    DashDashCommentTrivia = 1204,
    DocumentationCommentTrivia = 1205,
    DelimitedCommentTrivia = 1206,
    SkippedTokensTrivia = 1207,

    // Expression nodes (2000-2199)
    ParenthesizedExpression = 2000,
    PrefixUnaryExpression = 2001,
    BinaryExpression = 2002,
    MembershipExpression = 2003,
    CallExpression = 2004,
    LiteralExpression = 2005,
    VariationExpression = 2006,

    // Name nodes (2200-2299)
    IdentifierName = 2200,
    QuotedName = 2201,
    BracketedName = 2202,
    QualifiedName = 2203,
    DottedName = 2204,

    // Argument / list nodes (2300-2399)
    ArgumentList = 2300,
    Argument = 2301,
    OmittedArgument = 2302,

    // Variable nodes (2400-2499)
    VariableExpression = 2400,
    VariableDeclaration = 2401,
    ReturnClause = 2402,

    // Constructor nodes (2500-2599)
    TableConstructorExpression = 2500,
    RowConstructorExpression = 2501,

    // UDF nodes (2600-2699)
    LambdaExpression = 2600,
    ParameterList = 2601,
    Parameter = 2602,
    ParameterTypeClause = 2603,
    TypeHint = 2604,
    SubtypeHint = 2605,
    PassingModeHint = 2606,
    DefaultValueClause = 2607,

    // Roots (3000-3099)
    ExpressionCompilationUnit = 3000,
    UdfBodyCompilationUnit = 3001,
    QueryCompilationUnit = 3002,
    VisualCalculationCompilationUnit = 3003,
    FormulaDefinitionCompilationUnit = 3004,

    // Query statements and clauses (3100-3199)
    EvaluateStatement = 3100,
    OrderByClause = 3101,
    OrderByItem = 3102,
    StartAtClause = 3103,
    DefineSection = 3104,

    // Query definitions (3200-3299)
    MeasureDefinition = 3200,
    ColumnDefinition = 3201,
    TableDefinition = 3202,
    QueryVariableDefinition = 3203,
    FunctionDefinition = 3204,
    MParameterDefinition = 3205,
    EntityDefinition = 3206,
    DefinitionAnnotation = 3207,

    // Visual shape (3300-3399)
    VisualShapeClause = 3300,
    VisualAxisClause = 3301,
    VisualGroupClause = 3302,
    VisualTotalClause = 3303,
    VisualDensifyClause = 3304,

    // Recovery nodes (4000-4099)
    SkippedTokens = 4000,
    MissingExpression = 4001,
    UnknownStatement = 4002
}
