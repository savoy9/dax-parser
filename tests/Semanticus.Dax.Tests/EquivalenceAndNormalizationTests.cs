using Semanticus.Dax.Syntax;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class EquivalenceAndNormalizationTests
{
    [Fact]
    public void IsEquivalentTo_ignores_trivia_by_default_and_checks_trivia_when_requested()
    {
        var compact = Parse("VAR x=SUM('Sales'[Amount]) RETURN DIVIDE(x,100)").Root;
        var formatted = Parse("""
            // Compute scaled sales
            VAR x = SUM( 'Sales'[Amount] )
            RETURN
                DIVIDE( x, 100 ) -- end
            """).Root;
        var different = Parse("VAR x = SUM('Sales'[Amount]) RETURN DIVIDE(x, 200)").Root;
        var sameCompact = Parse("VAR x=SUM('Sales'[Amount]) RETURN DIVIDE(x,100)").Root;

        Assert.True(compact.IsEquivalentTo(compact));
        Assert.True(compact.IsEquivalentTo(formatted, ignoreTrivia: true));
        Assert.False(compact.IsEquivalentTo(formatted, ignoreTrivia: false));
        Assert.True(compact.IsEquivalentTo(sameCompact, ignoreTrivia: false));
        Assert.False(compact.IsEquivalentTo(different, ignoreTrivia: true));
        Assert.False(compact.IsEquivalentTo(null));
    }

    [Fact]
    public void IsEquivalentTo_distinguishes_missing_tokens_and_structured_trivia()
    {
        var valid = Parse("SUM('Sales'[Amount])").Root;
        var missingClose = Parse("SUM('Sales'[Amount]").Root;
        Assert.False(valid.IsEquivalentTo(missingClose));

        var skippedA = Parse("1 + ) foo").Root;
        var skippedB = Parse("1 + ) bar").Root;
        var skippedA2 = Parse("1 + ) foo").Root;
        Assert.True(skippedA.IsEquivalentTo(skippedA2, ignoreTrivia: false));
        Assert.False(skippedA.IsEquivalentTo(skippedB, ignoreTrivia: false));
    }

    [Fact]
    public void SyntaxToken_IsEquivalentTo_handles_default_and_trivia_flag()
    {
        SyntaxToken empty = default;
        var tokA = Parse("  SUM(1)").Root.GetFirstToken();
        var tokB = Parse("SUM(1)").Root.GetFirstToken();
        var tokC = Parse("COUNT(1)").Root.GetFirstToken();

        Assert.True(empty.IsEquivalentTo(default));
        Assert.False(empty.IsEquivalentTo(tokA));
        Assert.False(tokA.IsEquivalentTo(empty));

        Assert.True(tokA.IsEquivalentTo(tokB, ignoreTrivia: true));
        Assert.False(tokA.IsEquivalentTo(tokB, ignoreTrivia: false));
        Assert.False(tokA.IsEquivalentTo(tokC, ignoreTrivia: true));
    }

    [Fact]
    public void WithTriviaFrom_preserves_surrounding_comments_and_spacing_on_replace()
    {
        const string source = """
            VAR a =
                // keep this comment
                SUM('Sales'[Amount])
            RETURN a
            """;
        var root = Parse(source).GetExpressionRoot();
        var varExpr = (VariableExpressionSyntax)root.Expression;
        var oldCall = varExpr.Declarations[0].Initializer;
        var newCall = Parse("AVERAGE('Sales'[Amount])").GetExpressionRoot().Expression;

        var updated = root.ReplaceNode(oldCall, newCall.WithTriviaFrom(oldCall));
        Assert.Equal(source.Replace("SUM", "AVERAGE", StringComparison.Ordinal), updated.ToFullString());

        // Single-token node copy (first == last).
        var singleRoot = Parse("/* lead */ 1 /* trail */").GetExpressionRoot();
        var oldLit = singleRoot.Expression;
        var newLit = Parse("42").GetExpressionRoot().Expression;
        Assert.Equal("/* lead */ 42 /* trail */", newLit.WithTriviaFrom(oldLit).ToFullString());

        // Zero-width node is a safe no-op.
        var missing = Parse("1 +").GetExpressionRoot().DescendantNodes().OfType<MissingExpressionSyntax>().First();
        Assert.Same(missing, missing.WithTriviaFrom(oldLit));

        Assert.Throws<ArgumentNullException>(() => ((SyntaxNode)null!).WithTriviaFrom(oldLit));
        Assert.Throws<ArgumentNullException>(() => newLit.WithTriviaFrom(null!));
    }

    [Fact]
    public void WithoutTrivia_strips_outer_trivia_and_returns_same_when_already_clean()
    {
        var clean = Parse("SUM(1, 2)").GetExpressionRoot().Expression;
        Assert.Same(clean, clean.WithoutTrivia());

        var single = Parse("  42  ").GetExpressionRoot().Expression;
        Assert.Equal("42", single.WithoutTrivia().ToFullString());

        var leadingOnly = Parse("  SUM(1, 2)").GetExpressionRoot().Expression;
        Assert.Equal("SUM(1, 2)", leadingOnly.WithoutTrivia().ToFullString());

        var trailingOnly = Parse("SUM(1, 2)  ").GetExpressionRoot().Expression;
        Assert.Equal("SUM(1, 2)", trailingOnly.WithoutTrivia().ToFullString());

        var both = Parse("  SUM(1, 2)  ").GetExpressionRoot().Expression;
        Assert.Equal("SUM(1, 2)", both.WithoutTrivia().ToFullString());

        Assert.Throws<ArgumentNullException>(() => ((SyntaxNode)null!).WithoutTrivia());
    }

    [Fact]
    public void NormalizeLineEndings_converts_mixed_endings_and_returns_same_when_normalized()
    {
        var mixed = Parse("VAR a = 1\r\nVAR b = 2\rRETURN\u2028a + b").GetExpressionRoot();

        ExpressionCompilationUnitSyntax lf = mixed.NormalizeLineEndings("\n");
        Assert.Equal("VAR a = 1\nVAR b = 2\nRETURN\na + b", lf.ToFullString());
        Assert.True(lf.IsEquivalentTo(mixed, ignoreTrivia: true));
        Assert.Same(lf, lf.NormalizeLineEndings("\n"));

        ExpressionCompilationUnitSyntax crlf = lf.NormalizeLineEndings("\r\n");
        Assert.Equal("VAR a = 1\r\nVAR b = 2\r\nRETURN\r\na + b", crlf.ToFullString());
        Assert.Same(crlf, crlf.NormalizeLineEndings("\r\n"));

        Assert.Throws<ArgumentNullException>(() => ((SyntaxNode)null!).NormalizeLineEndings());
        Assert.Throws<ArgumentException>(() => lf.NormalizeLineEndings("not-eol"));
    }

    [Fact]
    public void IsEquivalentTo_handles_deep_chain_in_process()
    {
        const int terms = 2_000;
        var a = Parse(Repeat("1 + ", terms - 1) + "1").Root;
        var b = Parse(Repeat("1+ ", terms - 1) + "1").Root;
        var c = Parse(Repeat("1 + ", terms - 1) + "2").Root;

        Assert.True(a.IsEquivalentTo(b, ignoreTrivia: true));
        Assert.False(a.IsEquivalentTo(b, ignoreTrivia: false));
        Assert.False(a.IsEquivalentTo(c, ignoreTrivia: true));
    }
}
