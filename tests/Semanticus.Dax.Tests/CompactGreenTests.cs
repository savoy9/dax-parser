using Semanticus.Dax.Syntax;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class CompactGreenTests
{
    [Theory]
    [InlineData("VAR x = 1 RETURN x", "VAR", "1", "RETURN")]
    [InlineData("var x = 01 return x", "var", "01", "return")]
    [InlineData("SUM('Sales'[Amount]) + 0", "SUM", "0", "+")]
    [InlineData("sum('Sales'[Amount]) + 100", "sum", "100", "+")]
    public void Interning_and_singletons_preserve_exact_source_casing_and_round_trip(
        string source,
        string firstExpected,
        string middleExpected,
        string otherExpected)
    {
        var tree = Parse(source);
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());

        var texts = tree.Root.DescendantTokens().Where(t => t.FullSpan.Length > 0).Select(t => t.Text).ToArray();
        Assert.Equal(firstExpected, texts[0]);
        Assert.Contains(middleExpected, texts);
        Assert.Contains(otherExpected, texts);
    }

    [Fact]
    public void Compact_token_trivia_layouts_preserve_spans_and_diagnostics()
    {
        var diag = new DaxDiagnostic("DAXP9999", DaxDiagnosticSeverity.Warning, "test", new TextSpan(0, 1));
        var space = new[] { new GreenTrivia(SyntaxKind.WhitespaceTrivia, " ") };
        var indent = new[] { new GreenTrivia(SyntaxKind.WhitespaceTrivia, "    ") };

        var bare = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc");
        var trailingOnly = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc", trailingTrivia: space);
        var leadingAndTrailing = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc", leadingTrivia: indent, trailingTrivia: space);

        Assert.Equal(0, bare.LeadingTriviaWidth);
        Assert.Equal(0, bare.TrailingTriviaWidth);
        Assert.Equal(3, bare.FullWidth);

        Assert.Equal(0, trailingOnly.LeadingTriviaWidth);
        Assert.Equal(1, trailingOnly.TrailingTriviaWidth);
        Assert.Equal(4, trailingOnly.FullWidth);

        Assert.Equal(4, leadingAndTrailing.LeadingTriviaWidth);
        Assert.Equal(1, leadingAndTrailing.TrailingTriviaWidth);
        Assert.Equal(8, leadingAndTrailing.FullWidth);

        foreach (var tok in new[] { bare, trailingOnly, leadingAndTrailing })
        {
            var withDiag = (GreenToken)tok.WithAdditionalDiagnostics(diag);
            Assert.True(withDiag.ContainsDiagnostics);
            Assert.Equal(tok.FullWidth, withDiag.FullWidth);
            Assert.Equal(tok.LeadingTriviaWidth, withDiag.LeadingTriviaWidth);
            Assert.Equal(tok.TrailingTriviaWidth, withDiag.TrailingTriviaWidth);
            Assert.Equal(tok.ToFullString(), withDiag.ToFullString());
        }
    }

    [Fact]
    public void Compact_green_node_and_list_arities_preserve_slots_and_diagnostics()
    {
        var diag = new DaxDiagnostic("DAXP9998", DaxDiagnosticSeverity.Warning, "node-diag", new TextSpan(0, 1));
        var t1 = GreenToken.Create(SyntaxKind.IdentifierToken, "a", "a");
        var t2 = GreenToken.Create(SyntaxKind.IdentifierToken, "b", "b");
        var t3 = GreenToken.Create(SyntaxKind.IdentifierToken, "c", "c");
        var t4 = GreenToken.Create(SyntaxKind.IdentifierToken, "d", "d");

        var nodes = new[]
        {
            GreenSyntaxNode.Create(SyntaxKind.MissingExpression),
            GreenSyntaxNode.Create(SyntaxKind.IdentifierName, t1),
            GreenSyntaxNode.Create(SyntaxKind.QualifiedName, t1, t2),
            GreenSyntaxNode.Create(SyntaxKind.BinaryExpression, t1, t2, t3),
            GreenSyntaxNode.Create(SyntaxKind.VariableDeclaration, new GreenNode?[] { t1, t2, t3, t4 })
        };

        for (var i = 0; i < nodes.Length; i++)
        {
            Assert.Equal(i, nodes[i].SlotCount);
            Assert.Equal(i, nodes[i].FullWidth);
            var withDiag = (GreenSyntaxNode)nodes[i].WithAdditionalDiagnostics(diag);
            Assert.True(withDiag.ContainsDiagnostics);
            Assert.Equal(i, withDiag.SlotCount);
            Assert.Equal(nodes[i].ToFullString(), withDiag.ToFullString());
        }

        var lists = new[]
        {
            GreenSyntaxList.Empty,
            GreenSyntaxList.Create(t1),
            GreenSyntaxList.Create(t1, t2),
            GreenSyntaxList.Create(t1, t2, t3),
            GreenSyntaxList.Create(new GreenNode?[] { t1, t2, t3, t4 })
        };

        for (var i = 0; i < lists.Length; i++)
        {
            Assert.True(lists[i].IsList);
            Assert.Equal(i, lists[i].SlotCount);
            Assert.Equal(i, lists[i].FullWidth);
            var withDiag = (GreenSyntaxList)lists[i].WithAdditionalDiagnostics(diag);
            Assert.True(withDiag.ContainsDiagnostics);
            Assert.Equal(i, withDiag.SlotCount);
            Assert.Equal(lists[i].ToFullString(), withDiag.ToFullString());
        }
    }
}
