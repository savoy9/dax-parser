using Semanticus.Dax.Lexing;

namespace Semanticus.Dax.Syntax;

/// <summary>Kind predicates, fixed spellings, DAX quoting helpers, and binary operator precedence ladder (lower binds tighter).</summary>
public static class DaxSyntaxFacts
{
    public static bool IsKeyword(SyntaxKind kind) => SyntaxKindFacts.IsKeywordKind(kind);

    public static bool IsLiteral(SyntaxKind kind) => kind is
        SyntaxKind.IntegerLiteralToken or SyntaxKind.DecimalLiteralToken or
        SyntaxKind.ScientificLiteralToken or SyntaxKind.DateLiteralToken or SyntaxKind.StringLiteralToken;

    /// <summary>Returns <c>true</c> for bare, single-quoted, or bracketed identifier tokens.</summary>
    public static bool IsIdentifier(SyntaxKind kind) => kind is
        SyntaxKind.IdentifierToken or SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken;

    public static bool IsTrivia(SyntaxKind kind) => SyntaxKindFacts.IsTriviaKind(kind);

    /// <summary>Returns <c>true</c> for single-line (<c>//</c>, <c>--</c>, <c>///</c>) and delimited (<c>/* */</c>) comment trivia.</summary>
    public static bool IsCommentTrivia(SyntaxKind kind) => kind is
        SyntaxKind.SlashSlashCommentTrivia or SyntaxKind.DashDashCommentTrivia or
        SyntaxKind.DocumentationCommentTrivia or SyntaxKind.DelimitedCommentTrivia;

    public static bool IsBinaryOperator(SyntaxKind kind) => GetBinaryOperatorPrecedence(kind) != 0;

    /// <summary>Returns <c>true</c> for DAX prefix unary operators (<c>+</c>, <c>-</c>, <c>NOT</c>, <c>@</c>).</summary>
    public static bool IsPrefixUnaryOperator(SyntaxKind kind) => kind is
        SyntaxKind.PlusToken or SyntaxKind.MinusToken or SyntaxKind.NotKeyword or SyntaxKind.AtToken;

    /// <summary>Returns <c>true</c> for right-associative binary operators (<c>^</c>).</summary>
    public static bool IsRightAssociative(SyntaxKind kind) => kind == SyntaxKind.CaretToken;

    /// <summary>Operator precedence level 2-10 (lower binds tighter), or 0 if not a binary operator.</summary>
    public static int GetBinaryOperatorPrecedence(SyntaxKind kind) => kind switch
    {
        SyntaxKind.CaretToken => 2,
        SyntaxKind.StarToken or SyntaxKind.SlashToken => 4,
        SyntaxKind.PlusToken or SyntaxKind.MinusToken => 5,
        SyntaxKind.AmpersandToken => 6,
        SyntaxKind.EqualsToken or SyntaxKind.StrictEqualsToken or SyntaxKind.NotEqualsToken or
        SyntaxKind.LessThanToken or SyntaxKind.LessThanOrEqualsToken or
        SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanOrEqualsToken or
        SyntaxKind.InKeyword => 7,
        SyntaxKind.AndAndToken => 9,
        SyntaxKind.OrOrToken => 10,
        _ => 0
    };

    public static string? GetFixedText(SyntaxKind kind) => kind switch
    {
        SyntaxKind.OpenParenToken => "(",
        SyntaxKind.CloseParenToken => ")",
        SyntaxKind.OpenBraceToken => "{",
        SyntaxKind.CloseBraceToken => "}",
        SyntaxKind.CommaToken => ",",
        SyntaxKind.DotToken => ".",
        SyntaxKind.AtToken => "@",
        SyntaxKind.ColonToken => ":",
        SyntaxKind.PlusToken => "+",
        SyntaxKind.MinusToken => "-",
        SyntaxKind.StarToken => "*",
        SyntaxKind.SlashToken => "/",
        SyntaxKind.CaretToken => "^",
        SyntaxKind.AmpersandToken => "&",
        SyntaxKind.EqualsToken => "=",
        SyntaxKind.StrictEqualsToken => "==",
        SyntaxKind.NotEqualsToken => "<>",
        SyntaxKind.LessThanToken => "<",
        SyntaxKind.LessThanOrEqualsToken => "<=",
        SyntaxKind.GreaterThanToken => ">",
        SyntaxKind.GreaterThanOrEqualsToken => ">=",
        SyntaxKind.AndAndToken => "&&",
        SyntaxKind.OrOrToken => "||",
        SyntaxKind.LambdaArrowToken => "=>",
        SyntaxKind.EndOfFileToken => "",
        SyntaxKind.DefineKeyword => "DEFINE",
        SyntaxKind.EvaluateKeyword => "EVALUATE",
        SyntaxKind.OrderKeyword => "ORDER",
        SyntaxKind.ByKeyword => "BY",
        SyntaxKind.StartKeyword => "START",
        SyntaxKind.AtKeyword => "AT",
        SyntaxKind.VarKeyword => "VAR",
        SyntaxKind.ReturnKeyword => "RETURN",
        SyntaxKind.MeasureKeyword => "MEASURE",
        SyntaxKind.ColumnKeyword => "COLUMN",
        SyntaxKind.TableKeyword => "TABLE",
        SyntaxKind.FunctionKeyword => "FUNCTION",
        SyntaxKind.WithKeyword => "WITH",
        SyntaxKind.VisualKeyword => "VISUAL",
        SyntaxKind.ShapeKeyword => "SHAPE",
        SyntaxKind.AxisKeyword => "AXIS",
        SyntaxKind.GroupKeyword => "GROUP",
        SyntaxKind.TotalKeyword => "TOTAL",
        SyntaxKind.DensifyKeyword => "DENSIFY",
        SyntaxKind.InKeyword => "IN",
        SyntaxKind.NotKeyword => "NOT",
        _ => null
    };

    /// <summary>Tests a bare name independently of its position. TOTAL can also introduce a visual shape clause.</summary>
    public static bool IsValidBareIdentifier(string text)
    {
        if (string.IsNullOrEmpty(text) || !CharInfo.IsIdentifierStart(text[0])) return false;
        for (var i = 1; i < text.Length; i++)
            if (!CharInfo.IsIdentifierPart(text[i])) return false;
        return Scanner.ClassifyKeyword(text.AsSpan()) is DaxTokenKind.IdentifierToken or DaxTokenKind.TotalKeyword;
    }

    /// <summary>Wraps a DAX table name in single quotes, doubling any embedded single quote (<c>'</c> -> <c>''</c>).</summary>
    public static string QuoteTableName(string name)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        return $"'{name.Replace("'", "''", StringComparison.Ordinal)}'";
    }

    /// <summary>Wraps a DAX column or measure name in square brackets, doubling any embedded closing bracket (<c>]</c> -> <c>]]</c>).</summary>
    public static string QuoteBracketedName(string name)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        return $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
    }

    /// <summary>Wraps a DAX string literal in double quotes, doubling any embedded double quote (<c>"</c> -> <c>""</c>).</summary>
    public static string QuoteStringLiteral(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
