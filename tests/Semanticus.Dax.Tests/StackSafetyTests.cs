using Semanticus.Dax.Syntax;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public sealed class StackSafetyTests
{
    [Fact]
    public void Walker_preserves_exact_structured_trivia_order_and_survives_deep_chain()
    {
        const int terms = 10_000;
        var source = Repeat("1 + ", terms - 1) + "1 ) tail";
        var tree = DaxSyntaxTree.ParseExpression(source);

        var walker = new StructuredOrderWalker();
        walker.Visit(tree.Root);

        Assert.Equal(terms, walker.LiteralCount);
        Assert.Equal(1, walker.SkippedNodeCount);
        Assert.Equal("1", walker.FirstTokenText);
        Assert.Equal("tail", walker.LastNonEmptyTokenText);
    }

    [Fact]
    public void Rewriter_identity_and_mutation_survive_deep_binary_chain()
    {
        const int terms = 10_000;
        var source = "2 + " + Repeat("1 + ", terms - 2) + "3";
        var tree = DaxSyntaxTree.ParseExpression(source);

        var identity = new IdentityDeepRewriter();
        var same = identity.Visit(tree.Root);
        Assert.Same(tree.Root, same);

        var mutator = new ReplaceLiteralRewriter("3", "99");
        var rewritten = mutator.Visit(tree.Root);
        Assert.NotNull(rewritten);
        Assert.NotSame(tree.Root, rewritten);
        var expected = "2 + " + Repeat("1 + ", terms - 2) + "99";
        Assert.Equal(expected, rewritten!.ToFullString());
    }

    [Fact]
    public void Visit_override_sees_nested_binary_nodes_and_operands_in_order()
    {
        var expression = DaxSyntaxTree.ParseExpression("1+2+3").GetExpressionRoot().Expression;
        var rewriter = new RecordingRewriter();

        Assert.Same(expression, rewriter.Visit(expression));
        Assert.Equal(new[] { "1+2+3", "1+2", "1", "2", "3" }, rewriter.Visited);
    }

    [Fact]
    public void Binary_override_can_replace_a_nested_expression_before_its_parent_returns()
    {
        var expression = DaxSyntaxTree.ParseExpression("1+2+3+4").GetExpressionRoot().Expression;
        var rewriter = new BinaryRewriter();

        Assert.Equal("2+3+4", rewriter.Visit(expression)!.ToFullString());
        Assert.Equal(new[] { "1+2+3+4", "1+2+3", "1+2" }, rewriter.Visited);
    }

    [Fact]
    public void Generic_visitor_throws_catchable_InsufficientExecutionStackException_on_extreme_recursion()
    {
        const int terms = 10_000;
        var source = Repeat("1 + ", terms - 1) + "1";
        var tree = DaxSyntaxTree.ParseExpression(source);

        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                var visitor = new RecursiveGenericCounter();
                visitor.Visit(tree.Root);
            }
            catch (Exception ex)
            {
                caught = ex;
            }
        }, maxStackSize: 256 * 1024);

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Bounded-stack worker thread did not finish in time.");
        Assert.IsType<InsufficientExecutionStackException>(caught);
    }

    [Theory]
    [InlineData("'Sales''Data'", "Sales'Data")]
    [InlineData("[Amount]]Net]", "Amount]Net")]
    [InlineData("\"Hello \"\"World\"\"\"", "Hello \"World\"")]
    [InlineData("dt\"2026-12-17\"", "2026-12-17")]
    [InlineData("\"unterminated", "unterminated")]
    [InlineData("'unterminated", "unterminated")]
    [InlineData("[unterminated", "unterminated")]
    public void Lazy_ValueText_decodes_terminated_and_unterminated_tokens_accurately(string source, string expectedValueText)
    {
        var tree = DaxSyntaxTree.ParseExpression(source);
        var token = tree.Root.GetFirstToken();

        Assert.Equal(expectedValueText, token.ValueText);
        Assert.Equal(expectedValueText, token.ValueText); // cached second read matches
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Fact]
    public void Rewriter_can_opt_out_of_binary_spine_flattening_and_rewrites_separated_lists()
    {
        // Build a 40-term chain (> threshold 32) and verify FlattenBinarySpine => false visits every inner binary node.
        var terms = string.Join(" + ", Enumerable.Repeat("1", 40));
        var tree = DaxSyntaxTree.ParseExpression(terms);
        var counter = new CountingBinaryRewriter();
        var rewritten = counter.Visit(tree.Root)!;
        Assert.Same(tree.Root, rewritten);
        Assert.Equal(39, counter.BinaryVisits);

        // Verify lazy SeparatedSyntaxList VisitList handles item removal cleanly.
        var callTree = DaxSyntaxTree.ParseExpression("F(1, 2, 3)");
        var dropTwo = new DropLiteralArgumentRewriter("2");
        var dropped = dropTwo.Visit(callTree.Root)!;
        Assert.Equal("F(1, 3)", dropped.ToFullString());
    }

    private sealed class CountingBinaryRewriter : DaxSyntaxRewriter
    {
        public int BinaryVisits;
        protected override bool FlattenBinarySpine => false;
        public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
        {
            BinaryVisits++;
            return base.VisitBinaryExpression(node);
        }
    }

    private sealed class DropLiteralArgumentRewriter(string literalText) : DaxSyntaxRewriter
    {
        public override SyntaxNode? VisitArgument(ArgumentSyntax node)
            => node.Expression is LiteralExpressionSyntax lit && lit.Token.Text == literalText
                ? null
                : base.VisitArgument(node);
    }

    private sealed class StructuredOrderWalker : DaxSyntaxWalker
    {
        public StructuredOrderWalker() : base(SyntaxWalkerDepth.StructuredTrivia) { }

        public int LiteralCount { get; private set; }
        public int SkippedNodeCount { get; private set; }
        public string? FirstTokenText { get; private set; }
        public string? LastNonEmptyTokenText { get; private set; }

        public override void VisitLiteralExpression(LiteralExpressionSyntax node)
        {
            LiteralCount++;
            base.VisitLiteralExpression(node);
        }

        public override void VisitSkippedTokens(SkippedTokensSyntax node)
        {
            SkippedNodeCount++;
            base.VisitSkippedTokens(node);
        }

        public override void VisitToken(SyntaxToken token)
        {
            if (token.Text.Length > 0)
            {
                FirstTokenText ??= token.Text;
                LastNonEmptyTokenText = token.Text;
            }
            base.VisitToken(token);
        }
    }

    private sealed class IdentityDeepRewriter : DaxSyntaxRewriter { }

    private sealed class RecordingRewriter : DaxSyntaxRewriter
    {
        public List<string> Visited { get; } = new();

        public override SyntaxNode? Visit(SyntaxNode? node)
        {
            if (node is not null) Visited.Add(node.ToFullString());
            return base.Visit(node);
        }
    }

    private sealed class BinaryRewriter : DaxSyntaxRewriter
    {
        public List<string> Visited { get; } = new();

        public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
        {
            Visited.Add(node.ToFullString());
            return node.Left is LiteralExpressionSyntax ? node.Right : base.VisitBinaryExpression(node);
        }
    }

    private sealed class ReplaceLiteralRewriter(string from, string to) : DaxSyntaxRewriter
    {
        public override SyntaxNode? VisitLiteralExpression(LiteralExpressionSyntax node)
        {
            if (node.Token.Text == from)
            {
                var replacement = (LiteralExpressionSyntax)DaxSyntaxTree.ParseExpression(to).GetExpressionRoot().Expression;
                var tok = replacement.Token
                    .WithLeadingTrivia(node.Token.LeadingTrivia)
                    .WithTrailingTrivia(node.Token.TrailingTrivia);
                return node.WithToken(tok);
            }
            return base.VisitLiteralExpression(node);
        }
    }

    private sealed class RecursiveGenericCounter : DaxSyntaxVisitor<int>
    {
        protected override int DefaultVisit(SyntaxNode node)
        {
            var sum = 1;
            foreach (var child in node.ChildNodes())
                sum += Visit(child);
            return sum;
        }
    }
}
