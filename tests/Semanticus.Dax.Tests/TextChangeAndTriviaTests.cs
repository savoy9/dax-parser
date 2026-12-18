using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class TextChangeAndTriviaTests
{
    [Fact]
    public void TextChange_value_equality_and_guards()
    {
        var a = new TextChange(new TextSpan(2, 3), "abc");
        var b = new TextChange(new TextSpan(2, 3), "abc");
        var c = new TextChange(new TextSpan(2, 3), "xyz");

        Assert.True(a == b);
        Assert.False(a != b);
        Assert.True(a != c);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Contains("abc", a.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => new TextChange(new TextSpan(0, 0), null!));
    }

    [Fact]
    public void WithChanges_returns_same_instance_for_empty_changes_and_preserves_path()
    {
        var source = DaxSourceText.From("SUM('Sales'[Amount])", "measures/sales.dax");

        Assert.Same(source, source.WithChanges());
        Assert.Same(source, source.WithChanges(Array.Empty<TextChange>()));

        var updated = source.WithChanges(new TextChange(new TextSpan(4, 7), "'Orders'"));
        Assert.Equal("SUM('Orders'[Amount])", updated.Text);
        Assert.Equal("measures/sales.dax", updated.Path);
    }

    [Fact]
    public void WithChanges_applies_unsorted_adjacent_and_zero_width_edits_cleanly()
    {
        var source = DaxSourceText.From("SUM('Sales'[Amount]) + COUNT('Sales'[Id])");

        // Supply edits in reverse order: replace second 'Sales', then first 'Sales', plus insert prefix at 0.
        var first = source.Text.IndexOf("'Sales'", StringComparison.Ordinal);
        var second = source.Text.LastIndexOf("'Sales'", StringComparison.Ordinal);
        var updated = source.WithChanges(
            new TextChange(new TextSpan(second, 7), "'FactSales'"),
            new TextChange(new TextSpan(first, 7), "'FactSales'"),
            new TextChange(new TextSpan(0, 0), "/* v2 */ "));

        Assert.Equal("/* v2 */ SUM('FactSales'[Amount]) + COUNT('FactSales'[Id])", updated.Text);

        // Adjacent replacements and stacked zero-width insertions at the same offset preserve input order.
        var simple = DaxSourceText.From("abcd");
        var adjacent = simple.WithChanges(
            new TextChange(new TextSpan(0, 2), "XX"),
            new TextChange(new TextSpan(2, 0), "1"),
            new TextChange(new TextSpan(2, 0), "2"),
            new TextChange(new TextSpan(2, 2), "YY"));
        Assert.Equal("XX12YY", adjacent.Text);
    }

    [Fact]
    public void WithChanges_rejects_overlapping_out_of_range_and_default_changes()
    {
        var source = DaxSourceText.From("1 + 2");

        Assert.Throws<ArgumentNullException>(() => source.WithChanges((TextChange[])null!));
        Assert.Throws<ArgumentNullException>(() => source.WithChanges((IEnumerable<TextChange>)null!));
        Assert.Throws<ArgumentException>(() => source.WithChanges(default(TextChange)));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.WithChanges(new TextChange(new TextSpan(4, 5), "x")));
        Assert.Throws<ArgumentException>(() => source.WithChanges(
            new TextChange(new TextSpan(0, 3), "a"),
            new TextChange(new TextSpan(2, 2), "b")));
    }

    [Theory]
    [InlineData("SUM('Sales'[Amount])", "SUM('Sales'[Amount])", 20, 0, "")]
    [InlineData("SUM('Sales'[Amount])", "SUM('Orders'[Amount])", 5, 4, "Order")]
    [InlineData("1 + 2", "1 + 2 + 3", 5, 0, " + 3")]
    [InlineData("1 + 2 + 3", "1 + 2", 5, 4, "")]
    [InlineData("", "BLANK()", 0, 0, "BLANK()")]
    [InlineData("BLANK()", "", 0, 7, "")]
    public void GetTextChange_computes_minimal_span_and_round_trips(
        string before,
        string after,
        int expectedStart,
        int expectedLength,
        string expectedNewText)
    {
        var oldText = DaxSourceText.From(before);
        var newText = DaxSourceText.From(after);

        var change = oldText.GetTextChange(newText);

        Assert.Equal(new TextSpan(expectedStart, expectedLength), change.Span);
        Assert.Equal(expectedNewText, change.NewText);
        Assert.Equal(after, oldText.WithChanges(change).Text);
    }

    [Fact]
    public void GetTextChange_throws_on_null()
    {
        var source = DaxSourceText.From("1");
        Assert.Throws<ArgumentNullException>(() => source.GetTextChange(null!));
    }

    [Fact]
    public void DaxSyntaxTree_WithChanges_reparses_preserving_options_and_returns_same_for_empty()
    {
        var options = new DaxParseOptions { SourceKind = DaxSourceKind.Query, MaximumNestingDepth = 64 };
        var source = DaxSourceText.From("DEFINE MEASURE 'Sales'[Net] = SUM('Sales'[Amount]) EVALUATE { 'Sales'[Net] }", "q.dax");
        var tree = DaxSyntaxTree.Parse(source, options);

        Assert.Same(tree, tree.WithChanges());

        var edits = tree.Root.DescendantTokens()
            .Where(t => t.Kind == SyntaxKind.QuotedIdentifierToken && t.ValueText == "Sales")
            .Select(t => new TextChange(t.Span, DaxSyntaxFacts.QuoteTableName("Fact Sales")))
            .ToArray();

        var updated = tree.WithChanges(edits);

        Assert.Equal(options, updated.Options);
        Assert.Equal("q.dax", updated.Text.Path);
        Assert.Empty(updated.GetDiagnostics());
        Assert.Equal(
            "DEFINE MEASURE 'Fact Sales'[Net] = SUM('Fact Sales'[Amount]) EVALUATE { 'Fact Sales'[Net] }",
            updated.Root.ToFullString());
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("    ")]
    [InlineData("\t")]
    [InlineData("\u00A0")]
    public void SyntaxTrivia_Whitespace_creates_valid_trivia(string text)
    {
        var trivia = SyntaxTrivia.Whitespace(text);
        Assert.Equal(SyntaxKind.WhitespaceTrivia, trivia.Kind);
        Assert.Equal(text, trivia.Text);
        Assert.False(trivia.HasStructure);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    public void SyntaxTrivia_EndOfLine_creates_valid_trivia(string text)
    {
        var trivia = SyntaxTrivia.EndOfLine(text);
        Assert.Equal(SyntaxKind.EndOfLineTrivia, trivia.Kind);
        Assert.Equal(text, trivia.Text);
    }

    [Theory]
    [InlineData("// note", SyntaxKind.SlashSlashCommentTrivia)]
    [InlineData("-- sql comment", SyntaxKind.DashDashCommentTrivia)]
    [InlineData("/// doc comment", SyntaxKind.DocumentationCommentTrivia)]
    [InlineData("/* block\ncomment */", SyntaxKind.DelimitedCommentTrivia)]
    public void SyntaxTrivia_Comment_classifies_comment_kinds(string text, SyntaxKind expectedKind)
    {
        var trivia = SyntaxTrivia.Comment(text);
        Assert.Equal(expectedKind, trivia.Kind);
        Assert.Equal(text, trivia.Text);
        Assert.True(DaxSyntaxFacts.IsCommentTrivia(trivia.Kind));
    }

    [Fact]
    public void SyntaxTrivia_factories_validate_inputs()
    {
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Whitespace(""));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Whitespace(" a"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Whitespace("\n"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.EndOfLine(""));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.EndOfLine("\n\n"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Comment(""));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Comment("not a comment"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Comment("// line1\nline2"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Comment("/*"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Create(SyntaxKind.IdentifierToken, "x"));
        Assert.Throws<ArgumentException>(() => SyntaxTrivia.Create(SyntaxKind.SkippedTokensTrivia, "x"));
        Assert.Throws<ArgumentNullException>(() => SyntaxTrivia.Create(SyntaxKind.WhitespaceTrivia, null!));

        var bom = SyntaxTrivia.Create(SyntaxKind.ByteOrderMarkTrivia, "\uFEFF");
        Assert.Equal(SyntaxKind.ByteOrderMarkTrivia, bom.Kind);
        Assert.Equal("\uFEFF", bom.Text);
    }

    [Fact]
    public void SyntaxToken_trivia_helpers_and_rewriter_compose_losslessly()
    {
        var tree = Parse("  1 + 2  ");
        var first = tree.Root.GetFirstToken();
        var last = tree.Root.GetLastToken();

        Assert.True(first.HasLeadingTrivia);
        Assert.True(first.HasTrailingTrivia);
        Assert.False(first.WithoutTrivia().HasLeadingTrivia);
        Assert.False(first.WithoutTrivia().HasTrailingTrivia);
        Assert.Equal("1", first.WithoutTrivia().ToFullString());
        Assert.Equal(SyntaxKind.None, default(SyntaxToken).WithoutTrivia().Kind);

        var decorated = last
            .WithLeadingTrivia(SyntaxTrivia.Whitespace(" "))
            .WithTrailingTrivia(SyntaxTrivia.Whitespace(" "), SyntaxTrivia.Comment("// end"));
        Assert.Equal(" 2 // end", decorated.ToFullString());

        var rewritten = new HeaderCommentRewriter().Visit(tree.Root)!;
        Assert.Equal("// generated\n  1 + 2  ", rewritten.ToFullString());
    }

    private sealed class HeaderCommentRewriter : DaxSyntaxRewriter
    {
        private bool _inserted;

        public override SyntaxToken VisitToken(SyntaxToken token)
        {
            if (_inserted || token.FullSpan.Length == 0) return token;
            _inserted = true;
            var trivia = new List<SyntaxTrivia>
            {
                SyntaxTrivia.Comment("// generated"),
                SyntaxTrivia.EndOfLine("\n")
            };
            trivia.AddRange(token.LeadingTrivia);
            return token.WithLeadingTrivia(trivia);
        }
    }
}
