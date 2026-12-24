namespace Semanticus.Dax.Syntax;

/// <summary>
/// Parser diagnostic codes (<c>DAXP</c>). PR-1 occupies 1001-1084; PR-2 occupies 1200-1299.
/// </summary>
public static class DaxParserDiagnosticCodes
{
    public const string ExpressionExpected = "DAXP1001";
    public const string CloseParenExpected = "DAXP1002";
    public const string CloseBraceExpected = "DAXP1003";
    public const string CommaExpected = "DAXP1004";
    public const string UnexpectedTokensSkipped = "DAXP1005";
    public const string UnexpectedContentAfterExpression = "DAXP1006";
    public const string MaximumNestingDepthExceeded = "DAXP1007";
    public const string IdentifierExpected = "DAXP1008";

    public const string LeadingEqualsNotPermitted = "DAXP1020";

    public const string DottedNameNotCallable = "DAXP1040";
    public const string EmptyDottedSegment = "DAXP1041";
    public const string DottedNameCannotQualify = "DAXP1042";
    public const string KeywordNotPermittedAsName = "DAXP1043";
    public const string NotCallable = "DAXP1045";

    public const string LambdaArrowExpected = "DAXP1060";
    public const string ParameterNameExpected = "DAXP1061";
    public const string ParameterHintExpected = "DAXP1062";
    public const string UnrecognizedParameterHint = "DAXP1063";
    public const string TooManyParameterHints = "DAXP1064";
    public const string ParameterHintsOutOfOrder = "DAXP1065";
    public const string DuplicateParameterHint = "DAXP1066";
    public const string LambdaOnlyAtUdfRoot = "DAXP1067";
    public const string ParameterListOpenParenExpected = "DAXP1068";
    public const string KeywordNotPermittedAsParameterName = "DAXP1069";

    public const string ReturnExpected = "DAXP1080";
    public const string VariableNameExpected = "DAXP1081";
    public const string VariableEqualsExpected = "DAXP1082";
    public const string VariableNameCannotBeDelimited = "DAXP1083";
    public const string KeywordNotPermittedAsVariableName = "DAXP1084";

    // PR-2 query & formula definition diagnostics (DAXP1200-DAXP1299)
    public const string EvaluateStatementExpected = "DAXP1200";
    public const string DefinitionNameExpected = "DAXP1201";
    public const string DefinitionEqualsExpected = "DAXP1202";
    public const string ByExpected = "DAXP1203";
    public const string AtExpected = "DAXP1204";
    public const string UnknownQueryStatement = "DAXP1205";
    public const string VisualShapeKeywordExpected = "DAXP1206";
    public const string QualifiedDefinitionNameExpected = "DAXP1207";
    public const string TableNameExpected = "DAXP1208";
    public const string FunctionNameExpected = "DAXP1209";

    public static DaxDiagnosticSeverity GetDefaultSeverity(string code) => code switch
    {
        UnrecognizedParameterHint => DaxDiagnosticSeverity.Warning,

        ExpressionExpected or CloseParenExpected or CloseBraceExpected or CommaExpected
            or UnexpectedTokensSkipped or UnexpectedContentAfterExpression or MaximumNestingDepthExceeded
            or IdentifierExpected or LeadingEqualsNotPermitted or DottedNameNotCallable
            or EmptyDottedSegment or DottedNameCannotQualify or KeywordNotPermittedAsName or NotCallable
            or LambdaArrowExpected or ParameterNameExpected or ParameterHintExpected
            or TooManyParameterHints or ParameterHintsOutOfOrder or DuplicateParameterHint
            or LambdaOnlyAtUdfRoot or ParameterListOpenParenExpected or KeywordNotPermittedAsParameterName
            or ReturnExpected or VariableNameExpected or VariableEqualsExpected
            or VariableNameCannotBeDelimited or KeywordNotPermittedAsVariableName
            or EvaluateStatementExpected or DefinitionNameExpected or DefinitionEqualsExpected
            or ByExpected or AtExpected or UnknownQueryStatement or VisualShapeKeywordExpected
            or QualifiedDefinitionNameExpected or TableNameExpected or FunctionNameExpected
            => DaxDiagnosticSeverity.Error,

        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown DAXP diagnostic code.")
    };

    public static string GetDefaultMessage(string code) => code switch
    {
        ExpressionExpected => "Expression expected.",
        CloseParenExpected => "')' expected.",
        CloseBraceExpected => "'}' expected.",
        CommaExpected => "',' expected.",
        UnexpectedTokensSkipped => "Unexpected tokens; they were skipped.",
        UnexpectedContentAfterExpression => "Unexpected content after the end of the expression.",
        MaximumNestingDepthExceeded => "Maximum nesting depth exceeded.",
        IdentifierExpected => "Identifier expected.",
        LeadingEqualsNotPermitted => "A leading '=' is not permitted for this source kind.",
        DottedNameNotCallable => "A dotted name is valid only as a function or UDF name.",
        EmptyDottedSegment => "Empty segment in a dotted name.",
        DottedNameCannotQualify => "A dotted name cannot qualify a bracketed name.",
        KeywordNotPermittedAsName => "Reserved keyword is not permitted as a name in this position.",
        NotCallable => "Only an identifier or a dotted name can be called.",
        LambdaArrowExpected => "'=>' expected after the parameter list.",
        ParameterNameExpected => "Parameter name expected.",
        ParameterHintExpected => "Parameter type hint expected after ':'.",
        UnrecognizedParameterHint => "Unrecognized parameter type hint.",
        TooManyParameterHints => "Too many parameter type hints; at most three are permitted.",
        ParameterHintsOutOfOrder => "Parameter type hints are out of order; the order is type, subtype, passing mode.",
        DuplicateParameterHint => "Duplicate parameter type hint.",
        LambdaOnlyAtUdfRoot => "A lambda is permitted only as a UDF body root.",
        ParameterListOpenParenExpected => "'(' expected at the start of a UDF parameter list.",
        KeywordNotPermittedAsParameterName => "A reserved keyword cannot be used as a parameter name.",
        ReturnExpected => "RETURN expected after the variable declarations.",
        VariableNameExpected => "Variable name expected.",
        VariableEqualsExpected => "'=' expected in a variable declaration.",
        VariableNameCannotBeDelimited => "A variable name cannot be delimited or dotted.",
        KeywordNotPermittedAsVariableName => "A reserved keyword cannot be used as a variable name.",
        EvaluateStatementExpected => "EVALUATE statement expected.",
        DefinitionNameExpected => "Definition target name expected.",
        DefinitionEqualsExpected => "'=' expected in definition.",
        ByExpected => "BY expected after ORDER.",
        AtExpected => "AT expected after START.",
        UnknownQueryStatement => "Unexpected statement in query.",
        VisualShapeKeywordExpected => "VISUAL SHAPE expected after WITH.",
        QualifiedDefinitionNameExpected => "MEASURE and COLUMN require a table-qualified name such as 'Table'[Name].",
        TableNameExpected => "TABLE requires a bare or single-quoted table name.",
        FunctionNameExpected => "FUNCTION requires a bare or dotted function name.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown DAXP diagnostic code.")
    };
}
