using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Green;

/// <summary>Factory helpers for green nodes, tokens, trivia, and lists with zero-array fast paths.</summary>
internal static class GreenFactory
{
    internal static readonly GreenSyntaxNode EmptyMissingExpression = GreenSyntaxNode.Create(SyntaxKind.MissingExpression);
    internal static readonly GreenSyntaxNode EmptyOmittedArgument = GreenSyntaxNode.Create(SyntaxKind.OmittedArgument);

    private static readonly GreenTrivia SpaceTrivia = new(SyntaxKind.WhitespaceTrivia, " ");
    private static readonly GreenTrivia TwoSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "  ");
    private static readonly GreenTrivia FourSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "    ");
    private static readonly GreenTrivia EightSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "        ");
    private static readonly GreenTrivia TwelveSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "            ");
    private static readonly GreenTrivia SixteenSpaceTrivia = new(SyntaxKind.WhitespaceTrivia, "                ");
    private static readonly GreenTrivia TabTrivia = new(SyntaxKind.WhitespaceTrivia, "\t");
    private static readonly GreenTrivia LfTrivia = new(SyntaxKind.EndOfLineTrivia, "\n");
    private static readonly GreenTrivia CrLfTrivia = new(SyntaxKind.EndOfLineTrivia, "\r\n");
    private static readonly GreenTrivia CrTrivia = new(SyntaxKind.EndOfLineTrivia, "\r");

    private static readonly GreenTrivia[] SpaceTriviaArray = [SpaceTrivia];
    private static readonly GreenTrivia[] TwoSpaceTriviaArray = [TwoSpaceTrivia];
    private static readonly GreenTrivia[] FourSpaceTriviaArray = [FourSpaceTrivia];
    private static readonly GreenTrivia[] EightSpaceTriviaArray = [EightSpaceTrivia];
    private static readonly GreenTrivia[] TwelveSpaceTriviaArray = [TwelveSpaceTrivia];
    private static readonly GreenTrivia[] SixteenSpaceTriviaArray = [SixteenSpaceTrivia];
    private static readonly GreenTrivia[] TabTriviaArray = [TabTrivia];
    private static readonly GreenTrivia[] LfTriviaArray = [LfTrivia];
    private static readonly GreenTrivia[] CrLfTriviaArray = [CrLfTrivia];
    private static readonly GreenTrivia[] CrTriviaArray = [CrTrivia];

    private static readonly GreenToken BareEof = GreenToken.Create(SyntaxKind.EndOfFileToken, string.Empty, string.Empty);
    private static readonly GreenToken BareOpenParen = GreenToken.Create(SyntaxKind.OpenParenToken, "(", "(");
    private static readonly GreenToken OpenParenLf = GreenToken.Create(SyntaxKind.OpenParenToken, "(", "(", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken OpenParenCrLf = GreenToken.Create(SyntaxKind.OpenParenToken, "(", "(", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken BareCloseParen = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")");
    private static readonly GreenToken CloseParenSpace = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken CloseParenLf = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken CloseParenCrLf = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken BareComma = GreenToken.Create(SyntaxKind.CommaToken, ",", ",");
    private static readonly GreenToken CommaSpace = GreenToken.Create(SyntaxKind.CommaToken, ",", ",", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken CommaLf = GreenToken.Create(SyntaxKind.CommaToken, ",", ",", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken CommaCrLf = GreenToken.Create(SyntaxKind.CommaToken, ",", ",", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken BareOpenBrace = GreenToken.Create(SyntaxKind.OpenBraceToken, "{", "{");
    private static readonly GreenToken OpenBraceSpace = GreenToken.Create(SyntaxKind.OpenBraceToken, "{", "{", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken BareCloseBrace = GreenToken.Create(SyntaxKind.CloseBraceToken, "}", "}");
    private static readonly GreenToken CloseBraceSpace = GreenToken.Create(SyntaxKind.CloseBraceToken, "}", "}", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken CloseBraceLf = GreenToken.Create(SyntaxKind.CloseBraceToken, "}", "}", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken CloseBraceCrLf = GreenToken.Create(SyntaxKind.CloseBraceToken, "}", "}", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken BareDot = GreenToken.Create(SyntaxKind.DotToken, ".", ".");
    private static readonly GreenToken BareColon = GreenToken.Create(SyntaxKind.ColonToken, ":", ":");
    private static readonly GreenToken ColonSpace = GreenToken.Create(SyntaxKind.ColonToken, ":", ":", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken BareEquals = GreenToken.Create(SyntaxKind.EqualsToken, "=", "=");
    private static readonly GreenToken EqualsSpace = GreenToken.Create(SyntaxKind.EqualsToken, "=", "=", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken PlusSpace = GreenToken.Create(SyntaxKind.PlusToken, "+", "+", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken MinusSpace = GreenToken.Create(SyntaxKind.MinusToken, "-", "-", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken StarSpace = GreenToken.Create(SyntaxKind.StarToken, "*", "*", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken SlashSpace = GreenToken.Create(SyntaxKind.SlashToken, "/", "/", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken GreaterThanSpace = GreenToken.Create(SyntaxKind.GreaterThanToken, ">", ">", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken GreaterThanOrEqualsSpace = GreenToken.Create(SyntaxKind.GreaterThanOrEqualsToken, ">=", ">=", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken LessThanSpace = GreenToken.Create(SyntaxKind.LessThanToken, "<", "<", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken LessThanOrEqualsSpace = GreenToken.Create(SyntaxKind.LessThanOrEqualsToken, "<=", "<=", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken NotEqualsSpace = GreenToken.Create(SyntaxKind.NotEqualsToken, "<>", "<>", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken StrictEqualsSpace = GreenToken.Create(SyntaxKind.StrictEqualsToken, "==", "==", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken AndAndSpace = GreenToken.Create(SyntaxKind.AndAndToken, "&&", "&&", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken OrOrSpace = GreenToken.Create(SyntaxKind.OrOrToken, "||", "||", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken LambdaArrowSpace = GreenToken.Create(SyntaxKind.LambdaArrowToken, "=>", "=>", trailingTrivia: SpaceTriviaArray);

    // Common uppercase DAX keyword singletons
    private static readonly GreenToken VarSpace = GreenToken.Create(SyntaxKind.VarKeyword, "VAR", "VAR", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken ReturnSpace = GreenToken.Create(SyntaxKind.ReturnKeyword, "RETURN", "RETURN", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken ReturnLf = GreenToken.Create(SyntaxKind.ReturnKeyword, "RETURN", "RETURN", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken ReturnCrLf = GreenToken.Create(SyntaxKind.ReturnKeyword, "RETURN", "RETURN", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken DefineLf = GreenToken.Create(SyntaxKind.DefineKeyword, "DEFINE", "DEFINE", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken DefineCrLf = GreenToken.Create(SyntaxKind.DefineKeyword, "DEFINE", "DEFINE", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken DefineSpace = GreenToken.Create(SyntaxKind.DefineKeyword, "DEFINE", "DEFINE", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken EvaluateSpace = GreenToken.Create(SyntaxKind.EvaluateKeyword, "EVALUATE", "EVALUATE", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken EvaluateLf = GreenToken.Create(SyntaxKind.EvaluateKeyword, "EVALUATE", "EVALUATE", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken EvaluateCrLf = GreenToken.Create(SyntaxKind.EvaluateKeyword, "EVALUATE", "EVALUATE", trailingTrivia: CrLfTriviaArray);
    private static readonly GreenToken MeasureSpace = GreenToken.Create(SyntaxKind.MeasureKeyword, "MEASURE", "MEASURE", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken ColumnSpace = GreenToken.Create(SyntaxKind.ColumnKeyword, "COLUMN", "COLUMN", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken TableSpace = GreenToken.Create(SyntaxKind.TableKeyword, "TABLE", "TABLE", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FunctionSpace = GreenToken.Create(SyntaxKind.FunctionKeyword, "FUNCTION", "FUNCTION", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken OrderSpace = GreenToken.Create(SyntaxKind.OrderKeyword, "ORDER", "ORDER", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken BySpace = GreenToken.Create(SyntaxKind.ByKeyword, "BY", "BY", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken StartSpace = GreenToken.Create(SyntaxKind.StartKeyword, "START", "START", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken AtSpace = GreenToken.Create(SyntaxKind.AtKeyword, "AT", "AT", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken InSpace = GreenToken.Create(SyntaxKind.InKeyword, "IN", "IN", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken NotSpace = GreenToken.Create(SyntaxKind.NotKeyword, "NOT", "NOT", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken WithSpace = GreenToken.Create(SyntaxKind.WithKeyword, "WITH", "WITH", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken VisualSpace = GreenToken.Create(SyntaxKind.VisualKeyword, "VISUAL", "VISUAL", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken ShapeLf = GreenToken.Create(SyntaxKind.ShapeKeyword, "SHAPE", "SHAPE", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken ShapeSpace = GreenToken.Create(SyntaxKind.ShapeKeyword, "SHAPE", "SHAPE", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken AxisSpace = GreenToken.Create(SyntaxKind.AxisKeyword, "AXIS", "AXIS", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken GroupSpace = GreenToken.Create(SyntaxKind.GroupKeyword, "GROUP", "GROUP", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken TotalSpace = GreenToken.Create(SyntaxKind.TotalKeyword, "TOTAL", "TOTAL", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FourSpaceVarSpace = GreenToken.Create(SyntaxKind.VarKeyword, "VAR", "VAR", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FourSpaceReturnLf = GreenToken.Create(SyntaxKind.ReturnKeyword, "RETURN", "RETURN", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: LfTriviaArray);
    private static readonly GreenToken FourSpaceMeasureSpace = GreenToken.Create(SyntaxKind.MeasureKeyword, "MEASURE", "MEASURE", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FourSpaceFunctionSpace = GreenToken.Create(SyntaxKind.FunctionKeyword, "FUNCTION", "FUNCTION", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FourSpaceAxisSpace = GreenToken.Create(SyntaxKind.AxisKeyword, "AXIS", "AXIS", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken FourSpaceCloseParen = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", leadingTrivia: FourSpaceTriviaArray);
    private static readonly GreenToken FourSpaceCloseParenLf = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", leadingTrivia: FourSpaceTriviaArray, trailingTrivia: LfTriviaArray);
    private static readonly GreenToken EightSpaceCloseParen = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", leadingTrivia: EightSpaceTriviaArray);
    private static readonly GreenToken EightSpaceCloseParenLf = GreenToken.Create(SyntaxKind.CloseParenToken, ")", ")", leadingTrivia: EightSpaceTriviaArray, trailingTrivia: LfTriviaArray);
    private static readonly GreenToken EightSpaceGroupSpace = GreenToken.Create(SyntaxKind.GroupKeyword, "GROUP", "GROUP", leadingTrivia: EightSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken EightSpaceTotalSpace = GreenToken.Create(SyntaxKind.TotalKeyword, "TOTAL", "TOTAL", leadingTrivia: EightSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken EightSpaceOrderSpace = GreenToken.Create(SyntaxKind.OrderKeyword, "ORDER", "ORDER", leadingTrivia: EightSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken EightSpaceDensifySpace = GreenToken.Create(SyntaxKind.DensifyKeyword, "DENSIFY", "DENSIFY", leadingTrivia: EightSpaceTriviaArray, trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken BareZero = GreenToken.Create(SyntaxKind.IntegerLiteralToken, "0", "0");
    private static readonly GreenToken BareOne = GreenToken.Create(SyntaxKind.IntegerLiteralToken, "1", "1");
    private static readonly GreenToken ZeroSpace = GreenToken.Create(SyntaxKind.IntegerLiteralToken, "0", "0", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken OneSpace = GreenToken.Create(SyntaxKind.IntegerLiteralToken, "1", "1", trailingTrivia: SpaceTriviaArray);

    // Top bare DAX built-in function/identifier token singletons
    private static readonly GreenToken BareSum = GreenToken.Create(SyntaxKind.IdentifierToken, "SUM", "SUM");
    private static readonly GreenToken BareCalculate = GreenToken.Create(SyntaxKind.IdentifierToken, "CALCULATE", "CALCULATE");
    private static readonly GreenToken BareDivide = GreenToken.Create(SyntaxKind.IdentifierToken, "DIVIDE", "DIVIDE");
    private static readonly GreenToken BareAll = GreenToken.Create(SyntaxKind.IdentifierToken, "ALL", "ALL");
    private static readonly GreenToken BareIf = GreenToken.Create(SyntaxKind.IdentifierToken, "IF", "IF");
    private static readonly GreenToken BareTrue = GreenToken.Create(SyntaxKind.IdentifierToken, "TRUE", "TRUE");
    private static readonly GreenToken BareFalse = GreenToken.Create(SyntaxKind.IdentifierToken, "FALSE", "FALSE");
    private static readonly GreenToken BareBlank = GreenToken.Create(SyntaxKind.IdentifierToken, "BLANK", "BLANK");
    private static readonly GreenToken BareSwitch = GreenToken.Create(SyntaxKind.IdentifierToken, "SWITCH", "SWITCH");
    private static readonly GreenToken BareFilter = GreenToken.Create(SyntaxKind.IdentifierToken, "FILTER", "FILTER");
    private static readonly GreenToken BareValues = GreenToken.Create(SyntaxKind.IdentifierToken, "VALUES", "VALUES");
    private static readonly GreenToken BareCountRows = GreenToken.Create(SyntaxKind.IdentifierToken, "COUNTROWS", "COUNTROWS");
    private static readonly GreenToken BareMin = GreenToken.Create(SyntaxKind.IdentifierToken, "MIN", "MIN");
    private static readonly GreenToken BareMax = GreenToken.Create(SyntaxKind.IdentifierToken, "MAX", "MAX");
    private static readonly GreenToken BareRow = GreenToken.Create(SyntaxKind.IdentifierToken, "ROW", "ROW");
    private static readonly GreenToken BareAddColumns = GreenToken.Create(SyntaxKind.IdentifierToken, "ADDCOLUMNS", "ADDCOLUMNS");
    private static readonly GreenToken BareSummarize = GreenToken.Create(SyntaxKind.IdentifierToken, "SUMMARIZE", "SUMMARIZE");
    private static readonly GreenToken BareSummarizeColumns = GreenToken.Create(SyntaxKind.IdentifierToken, "SUMMARIZECOLUMNS", "SUMMARIZECOLUMNS");
    private static readonly GreenToken BareCalculateTable = GreenToken.Create(SyntaxKind.IdentifierToken, "CALCULATETABLE", "CALCULATETABLE");
    private static readonly GreenToken BareSamePeriodLastYear = GreenToken.Create(SyntaxKind.IdentifierToken, "SAMEPERIODLASTYEAR", "SAMEPERIODLASTYEAR");
    private static readonly GreenToken BareAsc = GreenToken.Create(SyntaxKind.IdentifierToken, "ASC", "ASC");
    private static readonly GreenToken AscLf = GreenToken.Create(SyntaxKind.IdentifierToken, "ASC", "ASC", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken BareDesc = GreenToken.Create(SyntaxKind.IdentifierToken, "DESC", "DESC");
    private static readonly GreenToken DescLf = GreenToken.Create(SyntaxKind.IdentifierToken, "DESC", "DESC", trailingTrivia: LfTriviaArray);
    private static readonly GreenToken BareVal = GreenToken.Create(SyntaxKind.IdentifierToken, "VAL", "VAL");
    private static readonly GreenToken DecimalSpace = GreenToken.Create(SyntaxKind.IdentifierToken, "DECIMAL", "DECIMAL", trailingTrivia: SpaceTriviaArray);
    private static readonly GreenToken DoubleSpace = GreenToken.Create(SyntaxKind.IdentifierToken, "DOUBLE", "DOUBLE", trailingTrivia: SpaceTriviaArray);

    // Prebuilt leaf IdentifierName and LiteralExpression singletons
    private static readonly GreenSyntaxNode IdSum = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareSum);
    private static readonly GreenSyntaxNode IdCalculate = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareCalculate);
    private static readonly GreenSyntaxNode IdDivide = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareDivide);
    private static readonly GreenSyntaxNode IdAll = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareAll);
    private static readonly GreenSyntaxNode IdIf = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareIf);
    private static readonly GreenSyntaxNode IdTrue = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareTrue);
    private static readonly GreenSyntaxNode IdFalse = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareFalse);
    private static readonly GreenSyntaxNode IdBlank = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareBlank);
    private static readonly GreenSyntaxNode IdSwitch = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareSwitch);
    private static readonly GreenSyntaxNode IdFilter = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareFilter);
    private static readonly GreenSyntaxNode IdValues = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareValues);
    private static readonly GreenSyntaxNode IdCountRows = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareCountRows);
    private static readonly GreenSyntaxNode IdMin = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareMin);
    private static readonly GreenSyntaxNode IdMax = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareMax);
    private static readonly GreenSyntaxNode IdRow = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareRow);
    private static readonly GreenSyntaxNode IdAddColumns = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareAddColumns);
    private static readonly GreenSyntaxNode IdSummarize = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareSummarize);
    private static readonly GreenSyntaxNode IdSummarizeColumns = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareSummarizeColumns);
    private static readonly GreenSyntaxNode IdCalculateTable = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareCalculateTable);
    private static readonly GreenSyntaxNode IdSamePeriodLastYear = GreenSyntaxNode.Create(SyntaxKind.IdentifierName, BareSamePeriodLastYear);
    private static readonly GreenSyntaxNode LitZero = GreenSyntaxNode.Create(SyntaxKind.LiteralExpression, BareZero);
    private static readonly GreenSyntaxNode LitOne = GreenSyntaxNode.Create(SyntaxKind.LiteralExpression, BareOne);
    private static readonly GreenSyntaxNode LitZeroSpace = GreenSyntaxNode.Create(SyntaxKind.LiteralExpression, ZeroSpace);
    private static readonly GreenSyntaxNode LitOneSpace = GreenSyntaxNode.Create(SyntaxKind.LiteralExpression, OneSpace);

    private static readonly GreenSyntaxNode EmptyArgList = GreenSyntaxNode.Create(SyntaxKind.ArgumentList, BareOpenParen, GreenSyntaxList.Empty, BareCloseParen);
    private static readonly GreenSyntaxNode EmptyArgListSpace = GreenSyntaxNode.Create(SyntaxKind.ArgumentList, BareOpenParen, GreenSyntaxList.Empty, CloseParenSpace);
    private static readonly GreenSyntaxNode EmptyArgListLf = GreenSyntaxNode.Create(SyntaxKind.ArgumentList, BareOpenParen, GreenSyntaxList.Empty, CloseParenLf);
    private static readonly GreenSyntaxNode EmptyArgListCrLf = GreenSyntaxNode.Create(SyntaxKind.ArgumentList, BareOpenParen, GreenSyntaxList.Empty, CloseParenCrLf);

    internal static IReadOnlyList<GreenTrivia> SingleTriviaArray(GreenTrivia trivia)
        => ReferenceEquals(trivia, SpaceTrivia) ? SpaceTriviaArray
         : ReferenceEquals(trivia, LfTrivia) ? LfTriviaArray
         : ReferenceEquals(trivia, CrLfTrivia) ? CrLfTriviaArray
         : ReferenceEquals(trivia, FourSpaceTrivia) ? FourSpaceTriviaArray
         : ReferenceEquals(trivia, EightSpaceTrivia) ? EightSpaceTriviaArray
         : ReferenceEquals(trivia, TwelveSpaceTrivia) ? TwelveSpaceTriviaArray
         : ReferenceEquals(trivia, SixteenSpaceTrivia) ? SixteenSpaceTriviaArray
         : ReferenceEquals(trivia, TwoSpaceTrivia) ? TwoSpaceTriviaArray
         : ReferenceEquals(trivia, TabTrivia) ? TabTriviaArray
         : ReferenceEquals(trivia, CrTrivia) ? CrTriviaArray
         : [trivia];

    internal static GreenSyntaxNode? TryGetSingletonNode(SyntaxKind kind, GreenNode? s0)
    {
        if (kind == SyntaxKind.IdentifierName)
        {
            if (ReferenceEquals(s0, BareSum)) return IdSum;
            if (ReferenceEquals(s0, BareCalculate)) return IdCalculate;
            if (ReferenceEquals(s0, BareDivide)) return IdDivide;
            if (ReferenceEquals(s0, BareAll)) return IdAll;
            if (ReferenceEquals(s0, BareIf)) return IdIf;
            if (ReferenceEquals(s0, BareTrue)) return IdTrue;
            if (ReferenceEquals(s0, BareFalse)) return IdFalse;
            if (ReferenceEquals(s0, BareBlank)) return IdBlank;
            if (ReferenceEquals(s0, BareSwitch)) return IdSwitch;
            if (ReferenceEquals(s0, BareFilter)) return IdFilter;
            if (ReferenceEquals(s0, BareValues)) return IdValues;
            if (ReferenceEquals(s0, BareCountRows)) return IdCountRows;
            if (ReferenceEquals(s0, BareMin)) return IdMin;
            if (ReferenceEquals(s0, BareMax)) return IdMax;
            if (ReferenceEquals(s0, BareRow)) return IdRow;
            if (ReferenceEquals(s0, BareAddColumns)) return IdAddColumns;
            if (ReferenceEquals(s0, BareSummarize)) return IdSummarize;
            if (ReferenceEquals(s0, BareSummarizeColumns)) return IdSummarizeColumns;
            if (ReferenceEquals(s0, BareCalculateTable)) return IdCalculateTable;
            if (ReferenceEquals(s0, BareSamePeriodLastYear)) return IdSamePeriodLastYear;
            return null;
        }
        if (kind == SyntaxKind.LiteralExpression)
        {
            if (ReferenceEquals(s0, BareZero)) return LitZero;
            if (ReferenceEquals(s0, BareOne)) return LitOne;
            if (ReferenceEquals(s0, ZeroSpace)) return LitZeroSpace;
            if (ReferenceEquals(s0, OneSpace)) return LitOneSpace;
        }
        return null;
    }

    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0)
        => TryGetSingletonNode(kind, s0) ?? GreenSyntaxNode.Create(kind, s0);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1) => GreenSyntaxNode.Create(kind, s0, s1);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2) => GreenSyntaxNode.Create(kind, s0, s1, s2);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3) => GreenSyntaxNode.Create(kind, s0, s1, s2, s3);
    internal static GreenSyntaxNode Node(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4) => GreenSyntaxNode.Create(kind, s0, s1, s2, s3, s4);
    internal static GreenSyntaxNode Node(SyntaxKind kind, params GreenNode?[] slots) => GreenSyntaxNode.Create(kind, slots);

    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0) => GreenSyntaxNode.Create(kind, s0, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0, GreenNode? s1) => GreenSyntaxNode.Create(kind, s0, s1, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0, GreenNode? s1, GreenNode? s2) => GreenSyntaxNode.Create(kind, s0, s1, s2, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3) => GreenSyntaxNode.Create(kind, s0, s1, s2, s3, diagnostics);
    internal static GreenSyntaxNode Node(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics, params GreenNode?[] slots) => GreenSyntaxNode.Create(kind, slots, diagnostics);

    internal static GreenSyntaxNode MissingExpression(IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => diagnostics is { Count: > 0 } ? GreenSyntaxNode.Create(SyntaxKind.MissingExpression, diagnostics) : EmptyMissingExpression;

    internal static GreenSyntaxNode ArgumentList(GreenToken open, GreenSyntaxList list, GreenToken close)
    {
        if (ReferenceEquals(list, GreenSyntaxList.Empty) && ReferenceEquals(open, BareOpenParen))
        {
            if (ReferenceEquals(close, BareCloseParen)) return EmptyArgList;
            if (ReferenceEquals(close, CloseParenSpace)) return EmptyArgListSpace;
            if (ReferenceEquals(close, CloseParenLf)) return EmptyArgListLf;
            if (ReferenceEquals(close, CloseParenCrLf)) return EmptyArgListCrLf;
        }
        return GreenSyntaxNode.Create(SyntaxKind.ArgumentList, open, list, close);
    }

    internal static GreenTrivia Trivia(DaxTriviaKind kind, string text, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
    {
        if (diagnostics is null)
        {
            if (kind == DaxTriviaKind.WhitespaceTrivia)
            {
                if (ReferenceEquals(text, " ")) return SpaceTrivia;
                if (ReferenceEquals(text, "  ")) return TwoSpaceTrivia;
                if (ReferenceEquals(text, "    ")) return FourSpaceTrivia;
                if (ReferenceEquals(text, "        ")) return EightSpaceTrivia;
                if (ReferenceEquals(text, "            ")) return TwelveSpaceTrivia;
                if (ReferenceEquals(text, "                ")) return SixteenSpaceTrivia;
                if (ReferenceEquals(text, "\t")) return TabTrivia;
                return new(SyntaxKind.WhitespaceTrivia, text);
            }
            if (kind == DaxTriviaKind.EndOfLineTrivia)
            {
                if (ReferenceEquals(text, "\n")) return LfTrivia;
                if (ReferenceEquals(text, "\r\n")) return CrLfTrivia;
                if (ReferenceEquals(text, "\r")) return CrTrivia;
                return new(SyntaxKind.EndOfLineTrivia, text);
            }
        }
        return new(SyntaxKindFacts.FromTriviaKind(kind), text, diagnostics);
    }

    internal static GreenTrivia Trivia(DaxTrivia trivia, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => Trivia(trivia.Kind, trivia.Text, diagnostics);

    internal static GreenToken? TryGetSingletonToken(
        SyntaxKind kind,
        string text,
        IReadOnlyList<GreenTrivia>? leadingTrivia,
        IReadOnlyList<GreenTrivia>? trailingTrivia)
    {
        if (leadingTrivia is null)
            {
                if (trailingTrivia is null)
                {
                    switch (kind)
                    {
                        case SyntaxKind.EndOfFileToken: return BareEof;
                        case SyntaxKind.OpenParenToken: return BareOpenParen;
                        case SyntaxKind.CloseParenToken: return BareCloseParen;
                        case SyntaxKind.CommaToken: return BareComma;
                        case SyntaxKind.OpenBraceToken: return BareOpenBrace;
                        case SyntaxKind.CloseBraceToken: return BareCloseBrace;
                        case SyntaxKind.DotToken: return BareDot;
                        case SyntaxKind.ColonToken: return BareColon;
                        case SyntaxKind.EqualsToken: return BareEquals;
                        case SyntaxKind.IntegerLiteralToken when ReferenceEquals(text, "0"): return BareZero;
                        case SyntaxKind.IntegerLiteralToken when ReferenceEquals(text, "1"): return BareOne;
                        case SyntaxKind.IdentifierToken:
                            if (ReferenceEquals(text, "SUM")) return BareSum;
                            if (ReferenceEquals(text, "CALCULATE")) return BareCalculate;
                            if (ReferenceEquals(text, "DIVIDE")) return BareDivide;
                            if (ReferenceEquals(text, "ALL")) return BareAll;
                            if (ReferenceEquals(text, "IF")) return BareIf;
                            if (ReferenceEquals(text, "TRUE")) return BareTrue;
                            if (ReferenceEquals(text, "FALSE")) return BareFalse;
                            if (ReferenceEquals(text, "BLANK")) return BareBlank;
                            if (ReferenceEquals(text, "SWITCH")) return BareSwitch;
                            if (ReferenceEquals(text, "FILTER")) return BareFilter;
                            if (ReferenceEquals(text, "VALUES")) return BareValues;
                            if (ReferenceEquals(text, "COUNTROWS")) return BareCountRows;
                            if (ReferenceEquals(text, "MIN")) return BareMin;
                            if (ReferenceEquals(text, "MAX")) return BareMax;
                            if (ReferenceEquals(text, "ROW")) return BareRow;
                            if (ReferenceEquals(text, "ADDCOLUMNS")) return BareAddColumns;
                            if (ReferenceEquals(text, "SUMMARIZE")) return BareSummarize;
                            if (ReferenceEquals(text, "SUMMARIZECOLUMNS")) return BareSummarizeColumns;
                            if (ReferenceEquals(text, "CALCULATETABLE")) return BareCalculateTable;
                            if (ReferenceEquals(text, "SAMEPERIODLASTYEAR")) return BareSamePeriodLastYear;
                            if (ReferenceEquals(text, "ASC")) return BareAsc;
                            if (ReferenceEquals(text, "DESC")) return BareDesc;
                            if (ReferenceEquals(text, "VAL")) return BareVal;
                            break;
                    }
                }
                else if (ReferenceEquals(trailingTrivia, SpaceTriviaArray))
                {
                    switch (kind)
                    {
                        case SyntaxKind.IdentifierToken when ReferenceEquals(text, "DECIMAL"): return DecimalSpace;
                        case SyntaxKind.IdentifierToken when ReferenceEquals(text, "DOUBLE"): return DoubleSpace;
                        case SyntaxKind.CommaToken: return CommaSpace;
                        case SyntaxKind.CloseParenToken: return CloseParenSpace;
                        case SyntaxKind.OpenBraceToken: return OpenBraceSpace;
                        case SyntaxKind.CloseBraceToken: return CloseBraceSpace;
                        case SyntaxKind.ColonToken: return ColonSpace;
                        case SyntaxKind.EqualsToken: return EqualsSpace;
                        case SyntaxKind.PlusToken: return PlusSpace;
                        case SyntaxKind.MinusToken: return MinusSpace;
                        case SyntaxKind.StarToken: return StarSpace;
                        case SyntaxKind.SlashToken: return SlashSpace;
                        case SyntaxKind.GreaterThanToken: return GreaterThanSpace;
                        case SyntaxKind.GreaterThanOrEqualsToken: return GreaterThanOrEqualsSpace;
                        case SyntaxKind.LessThanToken: return LessThanSpace;
                        case SyntaxKind.LessThanOrEqualsToken: return LessThanOrEqualsSpace;
                        case SyntaxKind.NotEqualsToken: return NotEqualsSpace;
                        case SyntaxKind.StrictEqualsToken: return StrictEqualsSpace;
                        case SyntaxKind.AndAndToken: return AndAndSpace;
                        case SyntaxKind.OrOrToken: return OrOrSpace;
                        case SyntaxKind.LambdaArrowToken: return LambdaArrowSpace;
                        case SyntaxKind.VarKeyword when ReferenceEquals(text, "VAR"): return VarSpace;
                        case SyntaxKind.ReturnKeyword when ReferenceEquals(text, "RETURN"): return ReturnSpace;
                        case SyntaxKind.DefineKeyword when ReferenceEquals(text, "DEFINE"): return DefineSpace;
                        case SyntaxKind.EvaluateKeyword when ReferenceEquals(text, "EVALUATE"): return EvaluateSpace;
                        case SyntaxKind.MeasureKeyword when ReferenceEquals(text, "MEASURE"): return MeasureSpace;
                        case SyntaxKind.ColumnKeyword when ReferenceEquals(text, "COLUMN"): return ColumnSpace;
                        case SyntaxKind.TableKeyword when ReferenceEquals(text, "TABLE"): return TableSpace;
                        case SyntaxKind.FunctionKeyword when ReferenceEquals(text, "FUNCTION"): return FunctionSpace;
                        case SyntaxKind.OrderKeyword when ReferenceEquals(text, "ORDER"): return OrderSpace;
                        case SyntaxKind.ByKeyword when ReferenceEquals(text, "BY"): return BySpace;
                        case SyntaxKind.StartKeyword when ReferenceEquals(text, "START"): return StartSpace;
                        case SyntaxKind.AtKeyword when ReferenceEquals(text, "AT"): return AtSpace;
                        case SyntaxKind.InKeyword when ReferenceEquals(text, "IN"): return InSpace;
                        case SyntaxKind.NotKeyword when ReferenceEquals(text, "NOT"): return NotSpace;
                        case SyntaxKind.WithKeyword when ReferenceEquals(text, "WITH"): return WithSpace;
                        case SyntaxKind.VisualKeyword when ReferenceEquals(text, "VISUAL"): return VisualSpace;
                        case SyntaxKind.ShapeKeyword when ReferenceEquals(text, "SHAPE"): return ShapeSpace;
                        case SyntaxKind.AxisKeyword when ReferenceEquals(text, "AXIS"): return AxisSpace;
                        case SyntaxKind.GroupKeyword when ReferenceEquals(text, "GROUP"): return GroupSpace;
                        case SyntaxKind.TotalKeyword when ReferenceEquals(text, "TOTAL"): return TotalSpace;
                        case SyntaxKind.IntegerLiteralToken when ReferenceEquals(text, "0"): return ZeroSpace;
                        case SyntaxKind.IntegerLiteralToken when ReferenceEquals(text, "1"): return OneSpace;
                    }
                }
                else if (ReferenceEquals(trailingTrivia, LfTriviaArray))
                {
                    switch (kind)
                    {
                        case SyntaxKind.OpenParenToken: return OpenParenLf;
                        case SyntaxKind.CommaToken: return CommaLf;
                        case SyntaxKind.CloseParenToken: return CloseParenLf;
                        case SyntaxKind.CloseBraceToken: return CloseBraceLf;
                        case SyntaxKind.ReturnKeyword when ReferenceEquals(text, "RETURN"): return ReturnLf;
                        case SyntaxKind.DefineKeyword when ReferenceEquals(text, "DEFINE"): return DefineLf;
                        case SyntaxKind.EvaluateKeyword when ReferenceEquals(text, "EVALUATE"): return EvaluateLf;
                        case SyntaxKind.ShapeKeyword when ReferenceEquals(text, "SHAPE"): return ShapeLf;
                        case SyntaxKind.IdentifierToken when ReferenceEquals(text, "ASC"): return AscLf;
                        case SyntaxKind.IdentifierToken when ReferenceEquals(text, "DESC"): return DescLf;
                    }
                }
                else if (ReferenceEquals(trailingTrivia, CrLfTriviaArray))
                {
                    switch (kind)
                    {
                        case SyntaxKind.OpenParenToken: return OpenParenCrLf;
                        case SyntaxKind.CommaToken: return CommaCrLf;
                        case SyntaxKind.CloseParenToken: return CloseParenCrLf;
                        case SyntaxKind.CloseBraceToken: return CloseBraceCrLf;
                        case SyntaxKind.ReturnKeyword when ReferenceEquals(text, "RETURN"): return ReturnCrLf;
                        case SyntaxKind.DefineKeyword when ReferenceEquals(text, "DEFINE"): return DefineCrLf;
                        case SyntaxKind.EvaluateKeyword when ReferenceEquals(text, "EVALUATE"): return EvaluateCrLf;
                    }
                }
            }
            else if (ReferenceEquals(leadingTrivia, FourSpaceTriviaArray))
            {
                if (trailingTrivia is null)
                {
                    if (kind == SyntaxKind.CloseParenToken) return FourSpaceCloseParen;
                }
                else if (ReferenceEquals(trailingTrivia, SpaceTriviaArray))
                {
                    if (kind == SyntaxKind.VarKeyword && ReferenceEquals(text, "VAR")) return FourSpaceVarSpace;
                    if (kind == SyntaxKind.MeasureKeyword && ReferenceEquals(text, "MEASURE")) return FourSpaceMeasureSpace;
                    if (kind == SyntaxKind.FunctionKeyword && ReferenceEquals(text, "FUNCTION")) return FourSpaceFunctionSpace;
                    if (kind == SyntaxKind.AxisKeyword && ReferenceEquals(text, "AXIS")) return FourSpaceAxisSpace;
                }
                else if (ReferenceEquals(trailingTrivia, LfTriviaArray))
                {
                    if (kind == SyntaxKind.CloseParenToken) return FourSpaceCloseParenLf;
                    if (kind == SyntaxKind.ReturnKeyword && ReferenceEquals(text, "RETURN")) return FourSpaceReturnLf;
                }
            }
            else if (ReferenceEquals(leadingTrivia, EightSpaceTriviaArray))
            {
                if (trailingTrivia is null)
                {
                    if (kind == SyntaxKind.CloseParenToken) return EightSpaceCloseParen;
                }
                else if (ReferenceEquals(trailingTrivia, LfTriviaArray))
                {
                    if (kind == SyntaxKind.CloseParenToken) return EightSpaceCloseParenLf;
                }
                else if (ReferenceEquals(trailingTrivia, SpaceTriviaArray))
                {
                    if (kind == SyntaxKind.GroupKeyword && ReferenceEquals(text, "GROUP")) return EightSpaceGroupSpace;
                    if (kind == SyntaxKind.TotalKeyword && ReferenceEquals(text, "TOTAL")) return EightSpaceTotalSpace;
                    if (kind == SyntaxKind.OrderKeyword && ReferenceEquals(text, "ORDER")) return EightSpaceOrderSpace;
                    if (kind == SyntaxKind.DensifyKeyword && ReferenceEquals(text, "DENSIFY")) return EightSpaceDensifySpace;
                }
            }
        return null;
    }

    internal static GreenToken Token(
        SyntaxKind kind,
        string text,
        string? valueText,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null,
        bool isTerminated = true)
    {
        if (diagnostics is null && onTriviaVisit is null && isTerminated &&
            TryGetSingletonToken(kind, text, leadingTrivia, trailingTrivia) is { } singleton)
        {
            return singleton;
        }
        return GreenToken.Create(kind, text, valueText, false, leadingTrivia, trailingTrivia, diagnostics, onTriviaVisit, isTerminated);
    }

    internal static GreenToken Token(
        DaxToken token,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null)
        => Token(SyntaxKindFacts.FromTokenKind(token.Kind), token.Text, token.ValueText, leadingTrivia, trailingTrivia, diagnostics, onTriviaVisit);

    internal static GreenToken MissingToken(SyntaxKind kind, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        => GreenToken.Create(kind, string.Empty, string.Empty, true, null, null, diagnostics);

    internal static GreenTrivia SkippedTokensTrivia(IReadOnlyList<GreenToken> tokens, IReadOnlyList<DaxDiagnostic>? diagnostics = null, Action? onVisit = null)
        => new(SyntaxKind.SkippedTokensTrivia, GreenSyntaxNode.Create(SyntaxKind.SkippedTokens, List(tokens, onVisit)), diagnostics);

    internal static GreenSyntaxList SingleList(GreenNode single, Action? onVisit = null)
    {
        onVisit?.Invoke();
        return GreenSyntaxList.Create(single, onVisit);
    }

    internal static GreenSyntaxList SeparatedPair(GreenNode first, GreenToken separator, GreenNode second, Action? onVisit = null)
    {
        if (onVisit is not null) { onVisit(); onVisit(); onVisit(); }
        return GreenSyntaxList.Create(first, separator, second, onVisit);
    }

    internal static GreenSyntaxList ListFromSlice(List<GreenNode?> scratch, int start, int count, Action? onVisit = null)
    {
        if (count == 0) return GreenSyntaxList.Empty;
        if (count == 1)
        {
            onVisit?.Invoke();
            return GreenSyntaxList.Create(scratch[start], onVisit);
        }
        if (count == 2)
        {
            if (onVisit is not null) { onVisit(); onVisit(); }
            return GreenSyntaxList.Create(scratch[start], scratch[start + 1], onVisit);
        }
        if (count == 3)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(scratch[start], scratch[start + 1], scratch[start + 2], onVisit);
        }
        if (count == 4)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(scratch[start], scratch[start + 1], scratch[start + 2], scratch[start + 3], onVisit);
        }
        if (count == 5)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(scratch[start], scratch[start + 1], scratch[start + 2], scratch[start + 3], scratch[start + 4], onVisit);
        }
        var slots = new GreenNode?[count];
        for (var i = 0; i < count; i++)
        {
            slots[i] = scratch[start + i];
            onVisit?.Invoke();
        }
        return GreenSyntaxList.Create(slots, diagnostics: null, onVisit);
    }

    internal static GreenSyntaxList List(IReadOnlyList<GreenNode?> children, Action? onVisit = null)
        => CopyList(children, onVisit);

    internal static GreenSyntaxList List(IReadOnlyList<GreenToken> tokens, Action? onVisit = null)
        => CopyList(tokens, onVisit);

    internal static GreenSyntaxList SeparatedList(IReadOnlyList<GreenNode> items, IReadOnlyList<GreenToken> separators, Action? onVisit = null)
    {
        if (items.Count == 0 && separators.Count == 0) return GreenSyntaxList.Empty;
        if (items.Count == 1 && separators.Count == 0) return SingleList(items[0], onVisit);
        if (items.Count == 2 && separators.Count == 1) return SeparatedPair(items[0], separators[0], items[1], onVisit);

        var slots = new GreenNode?[items.Count + separators.Count];
        int i = 0, s = 0, w = 0;
        while (i < items.Count || s < separators.Count)
        {
            if (i < items.Count) { slots[w++] = items[i++]; onVisit?.Invoke(); }
            if (s < separators.Count) { slots[w++] = separators[s++]; onVisit?.Invoke(); }
        }
        return GreenSyntaxList.Create(slots, diagnostics: null, onVisit);
    }

    private static GreenSyntaxList CopyList<T>(IReadOnlyList<T> children, Action? onVisit) where T : GreenNode?
    {
        var count = children.Count;
        if (count == 0) return GreenSyntaxList.Empty;
        if (count == 1)
        {
            onVisit?.Invoke();
            return GreenSyntaxList.Create(children[0], onVisit);
        }
        if (count == 2)
        {
            if (onVisit is not null) { onVisit(); onVisit(); }
            return GreenSyntaxList.Create(children[0], children[1], onVisit);
        }
        if (count == 3)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(children[0], children[1], children[2], onVisit);
        }
        if (count == 4)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(children[0], children[1], children[2], children[3], onVisit);
        }
        if (count == 5)
        {
            if (onVisit is not null) { onVisit(); onVisit(); onVisit(); onVisit(); onVisit(); }
            return GreenSyntaxList.Create(children[0], children[1], children[2], children[3], children[4], onVisit);
        }
        var slots = new GreenNode?[count];
        for (var i = 0; i < count; i++)
        {
            slots[i] = children[i];
            onVisit?.Invoke();
        }
        return GreenSyntaxList.Create(slots, diagnostics: null, onVisit);
    }
}

/// <summary>Maps each lexical diagnostic to the unique lexical element whose raw span contains its Start.</summary>
internal sealed class LexicalDiagnosticIndex
{
    private readonly IReadOnlyList<DaxDiagnostic> _diagnostics;
    private readonly bool[] _claimed;
    private int _cursor;
    private int _remaining;

    internal LexicalDiagnosticIndex(DaxLexResult lexResult) : this(lexResult.Diagnostics) { }

    internal LexicalDiagnosticIndex(IReadOnlyList<DaxDiagnostic> diagnostics)
    {
        _diagnostics = diagnostics;
        _claimed = _diagnostics.Count == 0 ? Array.Empty<bool>() : new bool[_diagnostics.Count];
        _remaining = _diagnostics.Count;
    }

    internal IReadOnlyList<DaxDiagnostic>? Take(TextSpan rawSpan)
    {
        if (_remaining == 0) return null;

        List<DaxDiagnostic>? owned = null;
        for (var i = _cursor; i < _diagnostics.Count; i++)
        {
            if (_claimed[i]) continue;

            var start = _diagnostics[i].Span.Start;
            if (start >= rawSpan.End && rawSpan.Length != 0) break;

            var contains = rawSpan.Length == 0 ? start == rawSpan.Start : rawSpan.Contains(start);
            if (!contains) continue;

            _claimed[i] = true;
            _remaining--;
            (owned ??= new List<DaxDiagnostic>()).Add(_diagnostics[i]);
        }

        while (_cursor < _claimed.Length && _claimed[_cursor]) _cursor++;
        return owned;
    }

    internal int UnclaimedCount => _remaining;
}
