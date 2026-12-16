namespace Semanticus.Dax.Syntax;

/// <summary>Total O(1) mapping between lexical token/trivia enums and <see cref="SyntaxKind"/>.</summary>
internal static class SyntaxKindFacts
{
    private static readonly SyntaxKind[] TokenMap =
    [
        SyntaxKind.None,
        SyntaxKind.BadToken,
        SyntaxKind.EndOfFileToken,
        SyntaxKind.IdentifierToken,
        SyntaxKind.QuotedIdentifierToken,
        SyntaxKind.BracketedIdentifierToken,
        SyntaxKind.IntegerLiteralToken,
        SyntaxKind.DecimalLiteralToken,
        SyntaxKind.ScientificLiteralToken,
        SyntaxKind.DateLiteralToken,
        SyntaxKind.StringLiteralToken,
        SyntaxKind.DefineKeyword,
        SyntaxKind.EvaluateKeyword,
        SyntaxKind.OrderKeyword,
        SyntaxKind.ByKeyword,
        SyntaxKind.StartKeyword,
        SyntaxKind.AtKeyword,
        SyntaxKind.VarKeyword,
        SyntaxKind.ReturnKeyword,
        SyntaxKind.MeasureKeyword,
        SyntaxKind.ColumnKeyword,
        SyntaxKind.TableKeyword,
        SyntaxKind.FunctionKeyword,
        SyntaxKind.WithKeyword,
        SyntaxKind.VisualKeyword,
        SyntaxKind.ShapeKeyword,
        SyntaxKind.AxisKeyword,
        SyntaxKind.GroupKeyword,
        SyntaxKind.TotalKeyword,
        SyntaxKind.DensifyKeyword,
        SyntaxKind.InKeyword,
        SyntaxKind.NotKeyword,
        SyntaxKind.OpenParenToken,
        SyntaxKind.CloseParenToken,
        SyntaxKind.OpenBraceToken,
        SyntaxKind.CloseBraceToken,
        SyntaxKind.CommaToken,
        SyntaxKind.DotToken,
        SyntaxKind.AtToken,
        SyntaxKind.ColonToken,
        SyntaxKind.PlusToken,
        SyntaxKind.MinusToken,
        SyntaxKind.StarToken,
        SyntaxKind.SlashToken,
        SyntaxKind.CaretToken,
        SyntaxKind.AmpersandToken,
        SyntaxKind.EqualsToken,
        SyntaxKind.StrictEqualsToken,
        SyntaxKind.NotEqualsToken,
        SyntaxKind.LessThanToken,
        SyntaxKind.LessThanOrEqualsToken,
        SyntaxKind.GreaterThanToken,
        SyntaxKind.GreaterThanOrEqualsToken,
        SyntaxKind.AndAndToken,
        SyntaxKind.OrOrToken,
        SyntaxKind.LambdaArrowToken
    ];

    private static readonly SyntaxKind[] TriviaMap =
    [
        SyntaxKind.None,
        SyntaxKind.WhitespaceTrivia,
        SyntaxKind.EndOfLineTrivia,
        SyntaxKind.ByteOrderMarkTrivia,
        SyntaxKind.SlashSlashCommentTrivia,
        SyntaxKind.DashDashCommentTrivia,
        SyntaxKind.DocumentationCommentTrivia,
        SyntaxKind.DelimitedCommentTrivia,
        SyntaxKind.SkippedTokensTrivia
    ];

    internal static SyntaxKind FromTokenKind(DaxTokenKind kind)
    {
        var idx = (uint)kind;
        if (idx < (uint)TokenMap.Length) return TokenMap[idx];
        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped DaxTokenKind.");
    }

    internal static SyntaxKind FromTriviaKind(DaxTriviaKind kind)
    {
        var idx = (uint)kind;
        if (idx < (uint)TriviaMap.Length) return TriviaMap[idx];
        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped DaxTriviaKind.");
    }

    internal static bool IsKeywordKind(SyntaxKind kind) => (int)kind is >= 1000 and <= 1099;
    internal static bool IsTriviaKind(SyntaxKind kind) => (int)kind is >= 1200 and <= 1299;
    internal static bool IsTokenKind(SyntaxKind kind) => (int)kind is (>= 1 and <= 349) or (>= 1000 and <= 1099);
    internal static bool IsNodeKind(SyntaxKind kind) => (int)kind >= 2000;
}
