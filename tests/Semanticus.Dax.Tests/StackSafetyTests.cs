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
    public void Generic_visitor_throws_catchable_InsufficientExecutionStackException_on_extreme_recursion()
    {
        const int terms = 40_000;
        var source = Repeat("1 + ", terms - 1) + "1";
        var tree = DaxSyntaxTree.ParseExpression(source);

        var visitor = new RecursiveGenericCounter();
        Assert.Throws<InsufficientExecutionStackException>(() => visitor.Visit(tree.Root));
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
