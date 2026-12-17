using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class TokenNavigationAndFactsTests
{
    private static (SyntaxKind Kind, TextSpan Span, TextSpan FullSpan, string Text) Snapshot(SyntaxToken token)
        => (token.Kind, token.Span, token.FullSpan, token.Text);

    private static List<SyntaxToken> WalkForward(SyntaxNode root, bool includeZeroWidth)
    {
        var list = new List<SyntaxToken>();
        for (var tok = root.GetFirstToken(includeZeroWidth); tok.Kind != SyntaxKind.None; tok = tok.GetNextToken(includeZeroWidth))
            list.Add(tok);
        return list;
    }

    private static List<SyntaxToken> WalkBackward(SyntaxNode root, bool includeZeroWidth)
    {
        var list = new List<SyntaxToken>();
        for (var tok = root.GetLastToken(includeZeroWidth); tok.Kind != SyntaxKind.None; tok = tok.GetPreviousToken(includeZeroWidth))
            list.Add(tok);
        list.Reverse();
        return list;
    }

    [Theory]
    [InlineData("SUM('Sales'[Amount]) + 1", DaxSourceKind.Expression)]
    [InlineData("VAR x = 10 VAR y = x * 2 RETURN DIVIDE(x, y, BLANK())", DaxSourceKind.Expression)]
    [InlineData("F(a, , c)", DaxSourceKind.Expression)]
    [InlineData("SUM('Sales'[Amount] +", DaxSourceKind.Expression)]
    [InlineData("(x: INT64 VAL = 1, y) => x ^ y", DaxSourceKind.UdfBody)]
    [InlineData("DEFINE MEASURE 'Sales'[Total] = SUM('Sales'[Amount]) EVALUATE SUMMARIZE('Sales', 'Date'[Year]) ORDER BY 'Date'[Year] ASC", DaxSourceKind.Query)]
    [InlineData("DEFINE MPARAMETER 'P' = 1 ENTITY 'Sales' = {} EVALUATE 'Sales'", DaxSourceKind.Query)]
    [InlineData("DEFINE EVALUATE 'Sales' WITH VISUAL SHAPE AXIS ROWS GROUP 'Date'[Year] TOTAL 'Sales'[Total]", DaxSourceKind.Query)]
    public void GetNextToken_and_GetPreviousToken_match_DescendantTokens_without_zero_width(string source, DaxSourceKind sourceKind)
    {
        var tree = Parse(source, Options(sourceKind: sourceKind));
        var expected = tree.Root.DescendantTokens()
            .Where(t => t.FullSpan.Length > 0)
            .Select(Snapshot)
            .ToArray();

        var forward = WalkForward(tree.Root, includeZeroWidth: false).Select(Snapshot).ToArray();
        var backward = WalkBackward(tree.Root, includeZeroWidth: false).Select(Snapshot).ToArray();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, forward);
        Assert.Equal(expected, backward);
    }

    [Theory]
    [InlineData("SUM('Sales'[Amount]) + 1", DaxSourceKind.Expression)]
    [InlineData("F(a, , c)", DaxSourceKind.Expression)]
    [InlineData("SUM('Sales'[Amount] +", DaxSourceKind.Expression)]
    [InlineData("1 + +", DaxSourceKind.Expression)]
    [InlineData("DEFINE MEASURE 'Sales'[M] = 1 EVALUATE 'Sales'", DaxSourceKind.Query)]
    [InlineData("", DaxSourceKind.Expression)]
    public void GetNextToken_and_GetPreviousToken_match_DescendantTokens_with_zero_width(string source, DaxSourceKind sourceKind)
    {
        var tree = Parse(source, Options(sourceKind: sourceKind));
        var expected = tree.Root.DescendantTokens()
            .Select(Snapshot)
            .ToArray();

        var forward = WalkForward(tree.Root, includeZeroWidth: true).Select(Snapshot).ToArray();
        var backward = WalkBackward(tree.Root, includeZeroWidth: true).Select(Snapshot).ToArray();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, forward);
        Assert.Equal(expected, backward);
    }

    [Fact]
    public void Default_and_detached_tokens_return_default_adjacent_tokens()
    {
        SyntaxToken empty = default;
        Assert.Equal(SyntaxKind.None, empty.GetNextToken().Kind);
        Assert.Equal(SyntaxKind.None, empty.GetPreviousToken().Kind);
        Assert.Equal(SyntaxKind.None, empty.GetNextToken(includeZeroWidth: true).Kind);
        Assert.Equal(SyntaxKind.None, empty.GetPreviousToken(includeZeroWidth: true).Kind);

        var tree = Parse("1 + 2");
        var detached = tree.Root.GetFirstToken().WithLeadingTrivia(Array.Empty<SyntaxTrivia>());
        Assert.Null(detached.Parent);
        Assert.Equal(SyntaxKind.None, detached.GetNextToken().Kind);
        Assert.Equal(SyntaxKind.None, detached.GetPreviousToken().Kind);
    }

    [Fact]
    public void Empty_source_has_no_non_zero_width_tokens_and_single_eof_with_zero_width()
    {
        var tree = Parse("");
        Assert.Equal(SyntaxKind.None, tree.Root.GetFirstToken(includeZeroWidth: false).Kind);
        Assert.Equal(SyntaxKind.None, tree.Root.GetLastToken(includeZeroWidth: false).Kind);

        var eof = tree.Root.GetFirstToken(includeZeroWidth: true);
        Assert.Equal(SyntaxKind.EndOfFileToken, eof.Kind);
        Assert.Equal(SyntaxKind.None, eof.GetNextToken(includeZeroWidth: true).Kind);
        Assert.Equal(SyntaxKind.None, eof.GetPreviousToken(includeZeroWidth: true).Kind);
    }

    [Fact]
    public void Token_navigation_handles_deep_chain_in_process()
    {
        const int terms = 2_000;
        var source = Repeat("1 + ", terms - 1) + "1";
        var tree = Parse(source);

        var forward = WalkForward(tree.Root, includeZeroWidth: false);
        var backward = WalkBackward(tree.Root, includeZeroWidth: false);

        Assert.Equal(2 * terms - 1, forward.Count);
        Assert.Equal(forward.Select(Snapshot), backward.Select(Snapshot));
    }

    [Theory]
    [InlineData(SyntaxKind.IdentifierToken, true)]
    [InlineData(SyntaxKind.QuotedIdentifierToken, true)]
    [InlineData(SyntaxKind.BracketedIdentifierToken, true)]
    [InlineData(SyntaxKind.StringLiteralToken, false)]
    [InlineData(SyntaxKind.VarKeyword, false)]
    public void DaxSyntaxFacts_IsIdentifier_classifies_identifier_tokens(SyntaxKind kind, bool expected)
    {
        Assert.Equal(expected, DaxSyntaxFacts.IsIdentifier(kind));
    }

    [Theory]
    [InlineData(SyntaxKind.SlashSlashCommentTrivia, true)]
    [InlineData(SyntaxKind.DashDashCommentTrivia, true)]
    [InlineData(SyntaxKind.DocumentationCommentTrivia, true)]
    [InlineData(SyntaxKind.DelimitedCommentTrivia, true)]
    [InlineData(SyntaxKind.WhitespaceTrivia, false)]
    [InlineData(SyntaxKind.EndOfLineTrivia, false)]
    [InlineData(SyntaxKind.IdentifierToken, false)]
    public void DaxSyntaxFacts_IsCommentTrivia_classifies_comment_trivia(SyntaxKind kind, bool expected)
    {
        Assert.Equal(expected, DaxSyntaxFacts.IsCommentTrivia(kind));
    }

    [Theory]
    [InlineData(SyntaxKind.PlusToken, true)]
    [InlineData(SyntaxKind.MinusToken, true)]
    [InlineData(SyntaxKind.NotKeyword, true)]
    [InlineData(SyntaxKind.AtToken, true)]
    [InlineData(SyntaxKind.StarToken, false)]
    [InlineData(SyntaxKind.CaretToken, false)]
    public void DaxSyntaxFacts_IsPrefixUnaryOperator_classifies_unary_operators(SyntaxKind kind, bool expected)
    {
        Assert.Equal(expected, DaxSyntaxFacts.IsPrefixUnaryOperator(kind));
    }

    [Theory]
    [InlineData(SyntaxKind.CaretToken, true)]
    [InlineData(SyntaxKind.PlusToken, false)]
    [InlineData(SyntaxKind.MinusToken, false)]
    [InlineData(SyntaxKind.StarToken, false)]
    [InlineData(SyntaxKind.EqualsToken, false)]
    public void DaxSyntaxFacts_IsRightAssociative_is_true_only_for_caret(SyntaxKind kind, bool expected)
    {
        Assert.Equal(expected, DaxSyntaxFacts.IsRightAssociative(kind));
    }

    [Theory]
    [InlineData("Sales", "'Sales'")]
    [InlineData("Sales Orders", "'Sales Orders'")]
    [InlineData("Bob's Sales", "'Bob''s Sales'")]
    [InlineData("A''B", "'A''''B'")]
    [InlineData("Données 2026", "'Données 2026'")]
    public void QuoteTableName_escapes_and_round_trips_through_parser(string raw, string expected)
    {
        var quoted = DaxSyntaxFacts.QuoteTableName(raw);
        Assert.Equal(expected, quoted);

        var tree = Parse($"{quoted}[Amount]");
        Assert.Empty(tree.GetDiagnostics());
        var token = tree.Root.GetFirstToken();
        Assert.Equal(SyntaxKind.QuotedIdentifierToken, token.Kind);
        Assert.Equal(raw, token.ValueText);
    }

    [Theory]
    [InlineData("Amount", "[Amount]")]
    [InlineData("Gross Margin %", "[Gross Margin %]")]
    [InlineData("Sales [AUD]", "[Sales [AUD]]]")]
    [InlineData("A]]B", "[A]]]]B]")]
    public void QuoteBracketedName_escapes_and_round_trips_through_parser(string raw, string expected)
    {
        var quoted = DaxSyntaxFacts.QuoteBracketedName(raw);
        Assert.Equal(expected, quoted);

        var tree = Parse(quoted);
        Assert.Empty(tree.GetDiagnostics());
        var token = tree.Root.GetFirstToken();
        Assert.Equal(SyntaxKind.BracketedIdentifierToken, token.Kind);
        Assert.Equal(raw, token.ValueText);
    }

    [Theory]
    [InlineData("", "\"\"")]
    [InlineData("hello", "\"hello\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("line1\nline2", "\"line1\nline2\"")]
    [InlineData("Café ☕", "\"Café ☕\"")]
    public void QuoteStringLiteral_escapes_and_round_trips_through_parser(string raw, string expected)
    {
        var quoted = DaxSyntaxFacts.QuoteStringLiteral(raw);
        Assert.Equal(expected, quoted);

        var tree = Parse(quoted);
        Assert.Empty(tree.GetDiagnostics());
        var token = tree.Root.GetFirstToken();
        Assert.Equal(SyntaxKind.StringLiteralToken, token.Kind);
        Assert.Equal(raw, token.ValueText);
    }

    [Fact]
    public void Quoting_helpers_throw_on_null_argument()
    {
        Assert.Throws<ArgumentNullException>(() => DaxSyntaxFacts.QuoteTableName(null!));
        Assert.Throws<ArgumentNullException>(() => DaxSyntaxFacts.QuoteBracketedName(null!));
        Assert.Throws<ArgumentNullException>(() => DaxSyntaxFacts.QuoteStringLiteral(null!));
    }
}
