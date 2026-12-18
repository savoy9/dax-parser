using Semanticus.Dax.Syntax;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class SyntaxReplacementTests
{
    [Fact]
    public void ReplaceNode_replaces_expression_preserving_static_root_type_and_trivia()
    {
        var tree = Parse("SUM('Sales'[Amount]) + COUNT('Sales'[Id])");
        var root = tree.GetExpressionRoot();
        var binary = (BinaryExpressionSyntax)root.Expression;
        var replacement = Parse("DIVIDE(1, 2)").GetExpressionRoot().Expression;

        ExpressionCompilationUnitSyntax updated = root.ReplaceNode(binary.Right, replacement);

        Assert.Equal("SUM('Sales'[Amount]) + DIVIDE(1, 2)", updated.ToFullString());
        // Untouched left branch keeps structural green sharing.
        var updatedBinary = (BinaryExpressionSyntax)updated.Expression;
        Assert.Equal(binary.Left.ToFullString(), updatedBinary.Left.ToFullString());
        Assert.Same(binary.Left.Green, updatedBinary.Left.Green);
    }

    [Fact]
    public void ReplaceNode_replaces_node_inside_separated_list_and_subtree_root()
    {
        var tree = Parse("CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2025, 'Date'[Month] = 1)");
        var root = tree.GetExpressionRoot();
        var call = (CallExpressionSyntax)root.Expression;
        var secondArg = call.ArgumentList.Arguments[1];
        var newArg = ((CallExpressionSyntax)Parse("F('Date'[Year] = 2026)").GetExpressionRoot().Expression).ArgumentList.Arguments[0];

        // Replace inside full root (trailing space belongs to the preceding comma token).
        var updatedRoot = root.ReplaceNode(secondArg, newArg);
        Assert.Equal("CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026, 'Date'[Month] = 1)", updatedRoot.ToFullString());

        // Replace relative to a non-zero-offset subtree root.
        var filterExpr = (BinaryExpressionSyntax)((ArgumentSyntax)secondArg).Expression;
        var newYear = Parse("2026").GetExpressionRoot().Expression;
        BinaryExpressionSyntax updatedFilter = filterExpr.ReplaceNode(filterExpr.Right, newYear);
        Assert.Equal("'Date'[Year] = 2026", updatedFilter.ToFullString());
    }

    [Fact]
    public void ReplaceNode_handles_root_replacement_noop_and_validation_guards()
    {
        var root = Parse("1 + 2").GetExpressionRoot();
        var otherRoot = Parse("3 + 4").GetExpressionRoot();

        Assert.Same(root, root.ReplaceNode(root, root));
        Assert.Same(root, root.ReplaceNode(root.Expression, root.Expression));
        Assert.Equal("3 + 4", root.ReplaceNode(root, otherRoot).ToFullString());

        Assert.Throws<ArgumentNullException>(() => ((ExpressionCompilationUnitSyntax)null!).ReplaceNode(root.Expression, otherRoot.Expression));
        Assert.Throws<ArgumentNullException>(() => root.ReplaceNode(null!, otherRoot.Expression));
        Assert.Throws<ArgumentNullException>(() => root.ReplaceNode(root.Expression, null!));
        Assert.Throws<ArgumentException>(() => root.ReplaceNode(otherRoot.Expression, root.Expression));
        Assert.Throws<ArgumentException>(() => root.ReplaceNode(root, otherRoot.Expression));
    }

    [Fact]
    public void ReplaceNodes_rewrites_nested_nodes_bottom_up_passing_rewritten_inner_to_outer()
    {
        var root = Parse("(1 + 2) * (3 + 4)").GetExpressionRoot();
        var literals = root.DescendantNodes().OfType<LiteralExpressionSyntax>().ToArray();
        var parens = root.DescendantNodes().OfType<ParenthesizedExpressionSyntax>().ToArray();
        var targets = literals.Cast<SyntaxNode>().Concat(parens).ToArray();

        var seenPairs = new List<(string Original, string Rewritten)>();

        var updated = root.ReplaceNodes(targets, (original, rewritten) =>
        {
            if (original is LiteralExpressionSyntax lit)
            {
                var doubled = (int.Parse(lit.Token.Text) * 10).ToString();
                return lit.WithToken(lit.Token.WithText(doubled));
            }

            seenPairs.Add((original.ToFullString(), rewritten.ToFullString()));
            return rewritten;
        });

        Assert.Equal("(10 + 20) * (30 + 40)", updated.ToFullString());
        Assert.Equal(2, seenPairs.Count);
        Assert.Contains(("(1 + 2) ", "(10 + 20) "), seenPairs);
        Assert.Contains(("(3 + 4)", "(30 + 40)"), seenPairs);
    }

    [Fact]
    public void ReplaceNodes_handles_empty_root_plus_descendant_and_validation_guards()
    {
        var root = Parse("1 + 2").GetExpressionRoot();
        var other = Parse("9").GetExpressionRoot();

        Assert.Same(root, root.ReplaceNodes(Array.Empty<SyntaxNode>(), (_, r) => r));

        var lit = root.DescendantNodes().OfType<LiteralExpressionSyntax>().First();
        var updated = root.ReplaceNodes(
            new SyntaxNode[] { root, lit },
            (orig, rewritten) => orig is LiteralExpressionSyntax l
                ? l.WithToken(l.Token.WithText("10"))
                : rewritten);
        Assert.Equal("10 + 2", updated.ToFullString());

        Assert.Throws<ArgumentNullException>(() => root.ReplaceNodes<ExpressionCompilationUnitSyntax, SyntaxNode>(null!, (_, r) => r));
        Assert.Throws<ArgumentNullException>(() => root.ReplaceNodes(new SyntaxNode[] { lit }, null!));
        Assert.Throws<ArgumentException>(() => root.ReplaceNodes(new SyntaxNode[] { null! }, (_, r) => r));
        Assert.Throws<ArgumentException>(() => root.ReplaceNodes(new SyntaxNode[] { other.Expression }, (_, r) => r));
        Assert.Throws<InvalidOperationException>(() => root.ReplaceNodes(new SyntaxNode[] { lit }, (_, _) => null!));
    }

    [Fact]
    public void ReplaceToken_and_ReplaceTokens_update_tokens_preserving_trivia_and_sharing()
    {
        var query = DaxSyntaxTree.ParseQuery(
            "DEFINE MEASURE 'Sales'[Net] = SUM('Sales'[Amount]) EVALUATE { 'Sales'[Net] }").GetQueryRoot();

        var salesTokens = query.DescendantTokens()
            .Where(t => t.Kind == SyntaxKind.QuotedIdentifierToken && t.ValueText == "Sales")
            .ToArray();
        Assert.Equal(3, salesTokens.Length);

        // Single token replacement preserves trivia and other tokens.
        var single = query.ReplaceToken(salesTokens[0], salesTokens[0].WithText("'Orders'", "Orders"));
        Assert.Equal(
            "DEFINE MEASURE 'Orders'[Net] = SUM('Sales'[Amount]) EVALUATE { 'Sales'[Net] }",
            single.ToFullString());

        // Batch token replacement across whole query in one pass.
        var batch = query.ReplaceTokens(
            salesTokens,
            (orig, _) => orig.WithText(DaxSyntaxFacts.QuoteTableName("Fact Sales"), "Fact Sales"));
        Assert.Equal(
            "DEFINE MEASURE 'Fact Sales'[Net] = SUM('Fact Sales'[Amount]) EVALUATE { 'Fact Sales'[Net] }",
            batch.ToFullString());

        // Replacing a comma separator token inside a SeparatedSyntaxList.
        var callRoot = Parse("F(1, 2, 3)").GetExpressionRoot();
        var comma = callRoot.DescendantTokens().First(t => t.Kind == SyntaxKind.CommaToken);
        var commentedComma = callRoot.ReplaceToken(
            comma,
            comma.WithTrailingTrivia(SyntaxTrivia.Whitespace(" "), SyntaxTrivia.Comment("/* mid */"), SyntaxTrivia.Whitespace(" ")));
        Assert.Equal("F(1, /* mid */ 2, 3)", commentedComma.ToFullString());
    }

    [Fact]
    public void ReplaceToken_and_ReplaceTokens_handle_noop_and_validation_guards()
    {
        var root = Parse("1 + 2").GetExpressionRoot();
        var first = root.GetFirstToken();
        var otherTok = Parse("9").GetExpressionRoot().GetFirstToken();
        var detached = first.WithText("99");

        Assert.Same(root, root.ReplaceToken(first, first));
        Assert.Same(root, root.ReplaceTokens(Array.Empty<SyntaxToken>(), (_, r) => r));

        Assert.Throws<ArgumentException>(() => root.ReplaceToken(default, first));
        Assert.Throws<ArgumentException>(() => root.ReplaceToken(first, default));
        Assert.Throws<ArgumentException>(() => root.ReplaceToken(detached, first));
        Assert.Throws<ArgumentException>(() => root.ReplaceToken(otherTok, first));

        Assert.Throws<ArgumentNullException>(() => root.ReplaceTokens(null!, (_, r) => r));
        Assert.Throws<ArgumentNullException>(() => root.ReplaceTokens(new[] { first }, null!));
        Assert.Throws<ArgumentException>(() => root.ReplaceTokens(new[] { default(SyntaxToken) }, (_, r) => r));
        Assert.Throws<ArgumentException>(() => root.ReplaceTokens(new[] { detached }, (_, r) => r));
        Assert.Throws<ArgumentException>(() => root.ReplaceTokens(new[] { otherTok }, (_, r) => r));
        Assert.Throws<InvalidOperationException>(() => root.ReplaceTokens(new[] { first }, (_, _) => default));
    }

    [Fact]
    public void ReplaceNode_and_ReplaceToken_survive_deep_chain_in_process()
    {
        const int terms = 2_000;
        var prefix = Repeat("1 + ", terms - 1);
        var root = Parse(prefix + "3").GetExpressionRoot();

        var firstTok = root.GetFirstToken();
        var replacedFirst = root.ReplaceToken(firstTok, firstTok.WithText("9"));
        Assert.StartsWith("9 + 1 + ", replacedFirst.ToFullString(), StringComparison.Ordinal);
        Assert.EndsWith(" + 3", replacedFirst.ToFullString(), StringComparison.Ordinal);

        var lastTok = root.GetLastToken();
        var lastLit = (LiteralExpressionSyntax)lastTok.Parent!;
        var replacedLast = root.ReplaceNode(lastLit, lastLit.WithToken(lastTok.WithText("99")));
        Assert.Equal(prefix + "99", replacedLast.ToFullString());
    }
}
