using Semanticus.Dax.Syntax;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class LinterPrimitivesTests
{
    [Fact]
    public void NameSyntax_decoded_ValueText_and_QualifiedName_parts_handle_escaping_and_dots()
    {
        var quoted = (QualifiedNameSyntax)Parse("'Bob''s Sales'[Margin [AUD]]]").GetExpressionRoot().Expression;
        Assert.Equal("Bob's Sales", ((QuotedNameSyntax)quoted.Qualifier).ValueText);
        Assert.Equal("Margin [AUD]", quoted.Name.ValueText);
        Assert.Equal("Bob's Sales", quoted.QualifierName);
        Assert.Equal("Margin [AUD]", quoted.ObjectName);

        var bare = (QualifiedNameSyntax)Parse("Sales[Amount]").GetExpressionRoot().Expression;
        Assert.Equal("Sales", ((IdentifierNameSyntax)bare.Qualifier).ValueText);
        Assert.Equal("Sales", bare.QualifierName);
        Assert.Equal("Amount", bare.ObjectName);

        var dotted2 = (CallExpressionSyntax)Parse("Demo.Total(2)").GetExpressionRoot().Expression;
        Assert.Equal("Demo.Total", ((DottedNameSyntax)dotted2.Name).ValueText);
        Assert.Equal("Demo.Total", dotted2.FunctionName);

        var dotted3 = (CallExpressionSyntax)Parse("INFO . VIEW . MEASURES()").GetExpressionRoot().Expression;
        Assert.Equal("INFO.VIEW.MEASURES", ((DottedNameSyntax)dotted3.Name).ValueText);
        Assert.Equal("INFO.VIEW.MEASURES", dotted3.FunctionName);
    }

    [Fact]
    public void GetFunctionCalls_lists_and_filters_calls_case_insensitively()
    {
        var tree = Parse("IFERROR(DIVIDE(SUM('Sales'[Amount]), Demo.Total(1)), BLANK())");

        var all = tree.Root.GetFunctionCalls().Select(c => c.FunctionName).ToArray();
        Assert.Equal(new[] { "IFERROR", "DIVIDE", "SUM", "Demo.Total", "BLANK" }, all);

        var ifError = tree.Root.GetFunctionCalls("iferror").ToArray();
        Assert.Single(ifError);
        Assert.Equal("IFERROR", ifError[0].FunctionName);

        var udf = tree.Root.GetFunctionCalls("demo.total").ToArray();
        Assert.Single(udf);
        Assert.Equal("Demo.Total", udf[0].FunctionName);

        Assert.Empty(tree.Root.GetFunctionCalls("CALCULATE"));
    }

    [Fact]
    public void Reference_extractors_exclude_definition_targets_and_separate_qualified_vs_unqualified()
    {
        var query = DaxSyntaxTree.ParseQuery("""
            DEFINE
                MEASURE 'Sales'[Net Margin] = DIVIDE([Net Sales] - SUM('Sales'[Cost]), [Net Sales])
                COLUMN 'Sales'[Unit Price] = DIVIDE('Sales'[Amount], Sales[Qty])
            EVALUATE
                SUMMARIZE('Sales', 'Date'[Year], "Margin", [Net Margin])
            """);

        var qualified = query.Root.GetQualifiedReferences()
            .Select(q => (q.QualifierName, q.ObjectName))
            .ToArray();
        Assert.Equal(
            new[]
            {
                ("Sales", "Cost"),
                ("Sales", "Amount"),
                ("Sales", "Qty"),
                ("Date", "Year")
            },
            qualified);

        var unqualified = query.Root.GetUnqualifiedBracketedReferences()
            .Select(b => b.ValueText)
            .ToArray();
        Assert.Equal(new[] { "Net Sales", "Net Sales", "Net Margin" }, unqualified);

        // FormulaDefinition root excludes its own TargetName too.
        var formula = DaxSyntaxTree.ParseFormulaDefinition("MEASURE 'Sales'[Total] = [Base] + SUM('Sales'[Amount])");
        Assert.Equal(new[] { ("Sales", "Amount") }, formula.Root.GetQualifiedReferences().Select(q => (q.QualifierName, q.ObjectName)).ToArray());
        Assert.Equal(new[] { "Base" }, formula.Root.GetUnqualifiedBracketedReferences().Select(b => b.ValueText).ToArray());

        var bareMeasure = DaxSyntaxTree.ParseFormulaDefinition("MEASURE [Total] = [Base] + 1");
        Assert.Equal(new[] { "Base" }, bareMeasure.Root.GetUnqualifiedBracketedReferences().Select(b => b.ValueText).ToArray());
    }

    [Fact]
    public void GetDeclaredVariables_collects_query_and_local_vars_in_source_order()
    {
        var query = DaxSyntaxTree.ParseQuery("""
            DEFINE
                VAR Cutoff = 2026
                MEASURE 'Sales'[Recent] =
                    VAR Base = SUM('Sales'[Amount])
                    VAR Total = Base * 2
                    RETURN Total
            EVALUATE { 'Sales'[Recent] }
            """);

        var names = query.Root.GetDeclaredVariables().Select(t => t.ValueText).ToArray();
        Assert.Equal(new[] { "Cutoff", "Base", "Total" }, names);
    }

    [Fact]
    public void GetComments_and_WithoutComments_handle_all_comment_styles_and_noop()
    {
        var clean = Parse("SUM('Sales'[Amount]) + 1").GetExpressionRoot();
        Assert.Empty(clean.GetComments());
        Assert.Same(clean, clean.WithoutComments());

        const string commented = """
            /// Doc header
            VAR x = /* inline */ 1 -- sql tail
            // slash line
            RETURN x + 2 /* tail */
            """;
        var root = Parse(commented).GetExpressionRoot();

        var comments = root.GetComments().Select(t => (t.Kind, t.Text)).ToArray();
        Assert.Equal(
            new[]
            {
                (SyntaxKind.DocumentationCommentTrivia, "/// Doc header"),
                (SyntaxKind.DelimitedCommentTrivia, "/* inline */"),
                (SyntaxKind.DashDashCommentTrivia, "-- sql tail"),
                (SyntaxKind.SlashSlashCommentTrivia, "// slash line"),
                (SyntaxKind.DelimitedCommentTrivia, "/* tail */")
            },
            comments);

        ExpressionCompilationUnitSyntax stripped = root.WithoutComments();
        Assert.Empty(stripped.GetComments());
        Assert.DoesNotContain("///", stripped.ToFullString(), StringComparison.Ordinal);
        Assert.DoesNotContain("/*", stripped.ToFullString(), StringComparison.Ordinal);
        Assert.DoesNotContain("--", stripped.ToFullString(), StringComparison.Ordinal);
        Assert.DoesNotContain("//", stripped.ToFullString(), StringComparison.Ordinal);

        // Re-parsing comment-stripped source still produces valid DAX with identical non-trivia tokens.
        var reparsed = Parse(stripped.ToFullString());
        Assert.Empty(reparsed.GetDiagnostics());
        Assert.Equal(
            root.DescendantTokens().Where(t => t.FullSpan.Length > 0).Select(t => t.Text).ToArray(),
            reparsed.Root.DescendantTokens().Where(t => t.FullSpan.Length > 0).Select(t => t.Text).ToArray());
    }

    [Fact]
    public void Linter_extension_methods_throw_on_null_root()
    {
        SyntaxNode nullNode = null!;
        Assert.Throws<ArgumentNullException>(() => nullNode.GetComments());
        Assert.Throws<ArgumentNullException>(() => nullNode.WithoutComments());
        Assert.Throws<ArgumentNullException>(() => nullNode.GetFunctionCalls());
        Assert.Throws<ArgumentNullException>(() => nullNode.GetQualifiedReferences());
        Assert.Throws<ArgumentNullException>(() => nullNode.GetUnqualifiedBracketedReferences());
        Assert.Throws<ArgumentNullException>(() => nullNode.GetDeclaredVariables());
    }
}
