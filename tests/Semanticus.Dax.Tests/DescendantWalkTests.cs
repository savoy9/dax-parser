using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public sealed class DescendantWalkTests
{
    [Fact]
    public void DescendantNodes_matches_recursive_preorder_across_expressions_udfs_and_queries()
    {
        var trees = new[]
        {
            DaxSyntaxTree.ParseExpression("VAR x = SUM('Sales'[Amount]) RETURN DIVIDE(x, COUNTROWS('Sales'), 0)"),
            DaxSyntaxTree.ParseUdfBody("(amount : DECIMAL VAL = 0) => CALCULATE(SUM('Sales'[Amount]) + amount)"),
            DaxSyntaxTree.ParseQuery("""
                DEFINE
                    MPARAMETER YearParam = 2026
                    MEASURE 'Sales'[Rev] = SUM('Sales'[Amount])
                        FORMAT_STRING = "$#,0.00"
                EVALUATE
                    SUMMARIZECOLUMNS('Date'[Year], "Rev", [Rev])
                WITH VISUAL SHAPE
                    AXIS 0
                        GROUP 'Date'[Year]
                """),
            DaxSyntaxTree.ParseExpression("SUM('Sales'[Amount]) ) trailing"),
        };

        foreach (var tree in trees)
        {
            var expectedNodes = RecursiveNodes(tree.Root).Select(n => (n.Kind, n.Span)).ToArray();
            var actualNodes = tree.Root.DescendantNodes().Select(n => (n.Kind, n.Span)).ToArray();
            Assert.Equal(expectedNodes, actualNodes);

            var expectedItems = RecursiveNodesAndTokens(tree.Root).Select(ItemContract).ToArray();
            var actualItems = tree.Root.DescendantNodesAndTokens().Select(ItemContract).ToArray();
            Assert.Equal(expectedItems, actualItems);
        }
    }

    [Fact]
    public void DescendantNodes_and_tokens_exclude_root_node()
    {
        var tree = DaxSyntaxTree.ParseExpression("1 + 2");
        var nodes = tree.Root.DescendantNodes().ToArray();
        var items = tree.Root.DescendantNodesAndTokens().ToArray();

        Assert.DoesNotContain(nodes, n => ReferenceEquals(n, tree.Root));
        Assert.DoesNotContain(items, i => i.IsNode && ReferenceEquals(i.AsNode(), tree.Root));
        Assert.Contains(nodes, n => n.Kind == SyntaxKind.BinaryExpression);
        Assert.Equal(2, nodes.Count(n => n.Kind == SyntaxKind.LiteralExpression));
    }

    [Fact]
    public void DescendantNodes_predicate_prunes_matching_subtrees()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), FILTER('Sales', 'Sales'[Qty] > 1))";
        var tree = DaxSyntaxTree.ParseExpression(source);

        // Stop descending once we hit a CallExpressionSyntax other than the root outer call.
        var outerCall = tree.Root.DescendantNodes().OfType<CallExpressionSyntax>().First();
        var prunedCalls = outerCall
            .DescendantNodes(n => n is not CallExpressionSyntax || ReferenceEquals(n, outerCall))
            .OfType<CallExpressionSyntax>()
            .Select(c => c.Name.ToString().Trim())
            .ToArray();

        Assert.Equal(new[] { "SUM", "FILTER" }, prunedCalls);

        // Returning false for the starting node yields nothing.
        Assert.Empty(tree.Root.DescendantNodes(_ => false));
        Assert.Empty(tree.Root.DescendantNodesAndTokens(_ => false));
    }

    [Fact]
    public void DescendantNodes_descends_into_structured_trivia_only_when_requested()
    {
        const string malformed = "SUM('Sales'[Amount]) ) stray";
        var tree = DaxSyntaxTree.ParseExpression(malformed);

        var withoutTrivia = tree.Root.DescendantNodes(descendIntoTrivia: false).ToArray();
        var withTrivia = tree.Root.DescendantNodes(descendIntoTrivia: true).ToArray();

        Assert.DoesNotContain(withoutTrivia, n => n.Kind == SyntaxKind.SkippedTokens);
        Assert.Contains(withTrivia, n => n.Kind == SyntaxKind.SkippedTokens);

        var itemsWithTrivia = tree.Root.DescendantNodesAndTokens(descendIntoTrivia: true).ToArray();
        Assert.Contains(itemsWithTrivia, i => i.IsNode && i.Kind == SyntaxKind.SkippedTokens);
        Assert.Contains(itemsWithTrivia, i => i.IsToken && i.AsToken().Text == "stray");
    }

    [Fact]
    public void DescendantNodesAndTokens_preserves_leading_trivia_before_token_order()
    {
        const string malformed = ") 1";
        var tree = DaxSyntaxTree.ParseExpression(malformed);
        var items = tree.Root.DescendantNodesAndTokens(descendIntoTrivia: true).ToArray();

        var skippedIndex = Array.FindIndex(items, i => i.IsNode && i.Kind == SyntaxKind.SkippedTokens);
        var literalTokenIndex = Array.FindIndex(items, i => i.IsToken && i.Kind == SyntaxKind.IntegerLiteralToken);

        Assert.True(skippedIndex >= 0, "Expected a SkippedTokens structured trivia node.");
        Assert.True(literalTokenIndex > skippedIndex, "Leading structured trivia must appear before its owning token.");
    }

    private static IEnumerable<SyntaxNode> RecursiveNodes(SyntaxNode node)
    {
        foreach (var child in node.ChildNodes())
        {
            yield return child;
            foreach (var grandChild in RecursiveNodes(child))
                yield return grandChild;
        }
    }

    private static IEnumerable<SyntaxNodeOrToken> RecursiveNodesAndTokens(SyntaxNode node)
    {
        foreach (var child in node.ChildNodesAndTokens())
        {
            yield return child;
            if (child.AsNode() is { } childNode)
            {
                foreach (var grandChild in RecursiveNodesAndTokens(childNode))
                    yield return grandChild;
            }
        }
    }

    private static (bool IsNode, SyntaxKind Kind, TextSpan Span) ItemContract(SyntaxNodeOrToken item)
        => (item.IsNode, item.Kind, item.Span);
}
