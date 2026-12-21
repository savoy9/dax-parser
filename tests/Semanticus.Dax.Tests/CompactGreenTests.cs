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

    [Fact]
    public void Pooled_parser_resets_cleanly_after_errors_cancellation_and_concurrent_parses()
    {
        // Trigger error recovery, then cancellation, then clean query & expression parses on the same thread.
        var broken = Parse("SUM('Sales'[Amount] + + )");
        Assert.NotEmpty(broken.GetDiagnostics());

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            DaxSyntaxTree.ParseExpression("1 + 2 + 3", cancellationToken: cts.Token));

        var cleanQuery = DaxSyntaxTree.ParseQuery("DEFINE MEASURE 'Sales'[M] = BLANK() EVALUATE { 'Sales'[M] }");
        Assert.Empty(cleanQuery.GetDiagnostics());
        Assert.Equal("DEFINE MEASURE 'Sales'[M] = BLANK() EVALUATE { 'Sales'[M] }", cleanQuery.Root.ToFullString());

        // Unicode whitespace and line endings still round-trip cleanly alongside ASCII fast paths.
        const string unicodeDax = "VAR\u00A0x\u2003=\u30001\u2028RETURN\u0085x + TRUE()";
        var unicodeTree = Parse(unicodeDax);
        Assert.Empty(unicodeTree.GetDiagnostics());
        Assert.Equal(unicodeDax, unicodeTree.Root.ToFullString());

        // Parallel threads exercise ThreadStatic parser pool isolation.
        var results = new string[32];
        Parallel.For(0, results.Length, i =>
        {
            var src = i % 2 == 0
                ? $"VAR n = {i} RETURN DIVIDE(n, BLANK())"
                : $"DEFINE MEASURE 'T'[M{i}] = SUM('T'[C]) EVALUATE {{ 'T'[M{i}] }}";
            var kind = i % 2 == 0 ? DaxSourceKind.Expression : DaxSourceKind.Query;
            var tree = DaxSyntaxTree.Parse(DaxSourceText.From(src), new DaxParseOptions { SourceKind = kind });
            Assert.Empty(tree.GetDiagnostics());
            results[i] = tree.Root.ToFullString();
        });

        for (var i = 0; i < results.Length; i++)
        {
            var expected = i % 2 == 0
                ? $"VAR n = {i} RETURN DIVIDE(n, BLANK())"
                : $"DEFINE MEASURE 'T'[M{i}] = SUM('T'[C]) EVALUATE {{ 'T'[M{i}] }}";
            Assert.Equal(expected, results[i]);
        }
    }

    [Fact]
    public void Diagnostic_side_table_does_not_leak_own_diagnostics_to_parents_and_preserves_trivia_diagnostics()
    {
        var tree = Parse("1 + /* unterminated");
        var root = tree.GetExpressionRoot();
        var rootDiags = tree.GetDiagnostics();
        Assert.NotEmpty(rootDiags);

        // Root has ContainsDiagnostics propagated, but zero own diagnostics in the side table.
        Assert.True(root.ContainsDiagnostics);
        Assert.Null(root.Green.Diagnostics);

        // Attaching an extra diagnostic to a token that already owns trivia diagnostics preserves both.
        var tokWithBadTrivia = tree.Root.DescendantTokens().First(t => t.ContainsDiagnostics);
        var extra = new DaxDiagnostic("DAXP9997", DaxDiagnosticSeverity.Warning, "extra", new TextSpan(0, 1));
        var augmented = (GreenToken)tokWithBadTrivia.Green!.WithAdditionalDiagnostics(extra);
        Assert.True(augmented.ContainsDiagnostics);
        Assert.NotNull(augmented.Diagnostics);
        Assert.Contains(augmented.Diagnostics!, d => d.Code == "DAXP9997");
        Assert.True(augmented.LeadingTrivia.Any(t => t.ContainsDiagnostics) || augmented.TrailingTrivia.Any(t => t.ContainsDiagnostics));
    }

    [Fact]
    public void Zero_enumerator_descendant_walks_reuse_materialized_nodes_and_traverse_structured_trivia()
    {
        var tree = Parse("SUM('Sales'[Amount]) + ) skipped");
        var root = tree.GetExpressionRoot();
        var binary = (BinaryExpressionSyntax)root.Expression;
        var materializedLeft = binary.Left;

        // Materialized direct child is reused by DescendantNodes without allocating a duplicate red wrapper.
        var walkedLeft = root.DescendantNodes().OfType<CallExpressionSyntax>().First();
        Assert.Same(materializedLeft, walkedLeft);

        var surfaceTokens = root.DescendantTokens(descendIntoStructuredTrivia: false).Select(t => t.Text).ToArray();
        var allTokens = root.DescendantTokens(descendIntoStructuredTrivia: true).Select(t => t.Text).ToArray();
        Assert.DoesNotContain("skipped", surfaceTokens);
        Assert.Contains("skipped", allTokens);

        var allTrivia = root.DescendantTrivia(descendIntoStructuredTrivia: true).ToArray();
        Assert.Contains(allTrivia, t => t.Kind == SyntaxKind.SkippedTokensTrivia);
    }

    [Fact]
    public void Per_parse_local_token_cache_deduplicates_within_parse_and_clears_across_parses()
    {
        const string source = """
            VAR CurrentSales = CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)
            VAR PriorSales = CALCULATE(SUM('Sales'[Amount]), SAMEPERIODLASTYEAR('Date'[Date]))
            RETURN DIVIDE(CurrentSales - PriorSales, PriorSales)
            """;

        var firstTree = Parse(source);
        Assert.Empty(firstTree.GetDiagnostics());
        Assert.Equal(source, firstTree.Root.ToFullString());

        var salesTokens = firstTree.Root.DescendantTokens().Where(t => t.Text == "'Sales'").ToArray();
        Assert.Equal(2, salesTokens.Length);
        Assert.Same(salesTokens[0].Green, salesTokens[1].Green);
        Assert.Equal("Sales", salesTokens[0].ValueText);

        // Cache is cleared in finally after each parse, so separate parses do not retain references across calls.
        var secondTree = Parse(source);
        var secondSales = secondTree.Root.DescendantTokens().First(t => t.Text == "'Sales'");
        Assert.NotSame(salesTokens[0].Green, secondSales.Green);
        Assert.Equal("Sales", secondSales.ValueText);
    }

    [Fact]
    public void Decoded_and_non_decoded_green_tokens_preserve_value_text_across_trivia_and_diagnostic_updates()
    {
        var tree = Parse("DIVIDE(SUM('My ''Sales'''[Gross [Margin]]]), 100, \"N/A\")");
        Assert.Empty(tree.GetDiagnostics());

        var quoted = tree.Root.DescendantTokens().First(t => t.Kind == SyntaxKind.QuotedIdentifierToken);
        var bracketed = tree.Root.DescendantTokens().First(t => t.Kind == SyntaxKind.BracketedIdentifierToken);
        var str = tree.Root.DescendantTokens().First(t => t.Kind == SyntaxKind.StringLiteralToken);
        var num = tree.Root.DescendantTokens().First(t => t.Kind == SyntaxKind.IntegerLiteralToken);

        Assert.Equal("My 'Sales'", quoted.ValueText);
        Assert.Equal("Gross [Margin]", bracketed.ValueText);
        Assert.Equal("N/A", str.ValueText);
        Assert.Equal("100", num.ValueText);

        // WithTrivia and WithAdditionalDiagnostics keep ValueText intact for both decoded and non-decoded tokens.
        var quotedWithSpace = quoted.WithLeadingTrivia(SyntaxTrivia.Whitespace(" "));
        Assert.Equal("My 'Sales'", quotedWithSpace.ValueText);

        var diag = new DaxDiagnostic("DAXP9996", DaxDiagnosticSeverity.Warning, "note", new TextSpan(0, 1));
        var quotedDiag = (GreenToken)quoted.Green!.WithAdditionalDiagnostics(diag);
        Assert.Equal("My 'Sales'", quotedDiag.ValueText);
        Assert.NotNull(quotedDiag.Diagnostics);

        var numDiag = (GreenToken)num.Green!.WithAdditionalDiagnostics(diag);
        Assert.Equal("100", numDiag.ValueText);
        Assert.NotNull(numDiag.Diagnostics);
    }

    [Fact]
    public void Inline_four_and_five_slot_green_nodes_and_lists_roundtrip_cleanly()
    {
        const string query = """
            DEFINE
                VAR Factor = 2
                MEASURE 'Sales'[Adj] = DIVIDE(SUM('Sales'[Amount]), Factor, 0)
                    FORMAT_STRING = "#,0.00"
            EVALUATE
                ROW("Adj", [Adj])
            ORDER BY [Adj] ASC
            """;

        var tree = DaxSyntaxTree.ParseQuery(query);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(query, tree.Root.ToFullString());

        var root = tree.GetQueryRoot();
        Assert.Equal(4, root.Green.SlotCount);
        Assert.Equal(2, root.DefineSection!.Definitions.Count);
        var measure = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[1]);
        Assert.Equal(5, measure.Green.SlotCount);

        var divide = root.GetFunctionCalls("DIVIDE").Single();
        Assert.Equal(3, divide.ArgumentList.Arguments.Count);
        Assert.Equal(5, divide.ArgumentList.Arguments.Green.SlotCount);
    }

    [Fact]
    public void Per_parse_green_node_cache_shares_subtrees_preserves_targeted_replacement_and_clears_between_parses()
    {
        const string source = "DIVIDE(SUM('Sales'[Amount]) - SUM('Sales'[Amount]), SUM('Sales'[Amount]), 0)";
        var firstTree = Parse(source);
        Assert.Empty(firstTree.GetDiagnostics());
        Assert.Equal(source, firstTree.Root.ToFullString());

        var sumCalls = firstTree.Root.GetFunctionCalls("SUM").ToArray();
        Assert.Equal(3, sumCalls.Length);
        // Calls 0 and 2 have identical trailing trivia? Call 0 has trailing space before '-'; calls 1 and 2 are both bare before ','.
        Assert.Same(sumCalls[1].Green, sumCalls[2].Green);
        Assert.NotEqual(sumCalls[1].Position, sumCalls[2].Position);
        Assert.True(sumCalls[1].IsEquivalentTo(sumCalls[2]));

        // Replacing ONLY the second shared call leaves the third shared call untouched.
        var replacement = DaxSyntaxTree.ParseExpression("42").GetExpressionRoot().Expression;
        var updated = firstTree.Root.ReplaceNode(sumCalls[1], replacement);
        Assert.Equal("DIVIDE(SUM('Sales'[Amount]) - 42, SUM('Sales'[Amount]), 0)", updated.ToFullString());

        // Separate parses clear GreenNodeCache so non-singleton subtrees are not retained across calls,
        // while static built-in leaf singletons (SUM, 0) are reused cleanly.
        var secondTree = Parse(source);
        var secondSums = secondTree.Root.GetFunctionCalls("SUM").ToArray();
        Assert.NotSame(sumCalls[1].Green, secondSums[1].Green);
        Assert.Same(sumCalls[1].Name.Green, secondSums[1].Name.Green);
    }

    [Fact]
    public void Leading_only_trivia_tokens_and_trivia_aware_per_parse_cache_deduplicate_variants_cleanly()
    {
        const string source = """
            SWITCH(
                TRUE(),
                'Sales'[Amount] > 0, 'Sales'[Amount],
                'Sales'[Amount]
            )
            """;

        var tree = Parse(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());

        // Leading-only indented 'Sales' appears twice with 4-space leading trivia and once bare;
        // both indented occurrences share the exact same GreenToken (with leading-only trivia)
        // and all three share the exact same string instance.
        var salesTokens = tree.Root.DescendantTokens().Where(t => t.Text == "'Sales'").ToArray();
        Assert.Equal(3, salesTokens.Length);
        Assert.Same(salesTokens[0].Green, salesTokens[2].Green);
        Assert.NotSame(salesTokens[0].Green, salesTokens[1].Green);
        Assert.Same(salesTokens[0].Text, salesTokens[1].Text);
        Assert.Equal("Sales", salesTokens[0].ValueText);
        Assert.True(salesTokens[0].HasLeadingTrivia);
        Assert.False(salesTokens[0].HasTrailingTrivia);
        Assert.Equal(4, salesTokens[0].Green!.LeadingTriviaWidth);
        Assert.Equal(0, salesTokens[0].Green!.TrailingTriviaWidth);

        // WithAdditionalDiagnostics preserves leading trivia and ValueText on leading-only decoded and non-decoded tokens.
        var diag = new DaxDiagnostic("DAXP9995", DaxDiagnosticSeverity.Warning, "note", new TextSpan(0, 1));
        var salesWithDiag = (GreenToken)salesTokens[0].Green!.WithAdditionalDiagnostics(diag);
        Assert.Equal("Sales", salesWithDiag.ValueText);
        Assert.Equal(4, salesWithDiag.LeadingTriviaWidth);
        Assert.Equal(0, salesWithDiag.TrailingTriviaWidth);

        var trueTok = tree.Root.DescendantTokens().First(t => t.Text == "TRUE");
        Assert.True(trueTok.HasLeadingTrivia);
        Assert.False(trueTok.HasTrailingTrivia);
        var trueWithDiag = (GreenToken)trueTok.Green!.WithAdditionalDiagnostics(diag);
        Assert.Equal("TRUE", trueWithDiag.ValueText);
        Assert.Equal(4, trueWithDiag.LeadingTriviaWidth);
    }

    [Fact]
    public void On_demand_green_token_decoding_handles_with_text_and_custom_value_text_overrides()
    {
        var tree = Parse("'Sales'[Amount]");
        var qual = (QualifiedNameSyntax)tree.GetExpressionRoot().Expression;
        var quotedTok = ((QuotedNameSyntax)qual.Qualifier).Identifier;
        var bracketedTok = qual.Name.Identifier;

        // WithText without explicit valueText decodes delimited DAX names on demand.
        var renamedQuoted = quotedTok.WithText("'My ''Orders'''");
        Assert.Equal("My 'Orders'", renamedQuoted.ValueText);

        var renamedBracketed = bracketedTok.WithText("[Gross [Margin]]]");
        Assert.Equal("Gross [Margin]", renamedBracketed.ValueText);

        // Explicit custom valueText override survives trivia and diagnostic updates.
        var custom = quotedTok.WithText("'Raw'", "CustomOverride");
        Assert.Equal("CustomOverride", custom.ValueText);

        var customWithTrivia = custom.WithLeadingTrivia(SyntaxTrivia.Whitespace("  "));
        Assert.Equal("CustomOverride", customWithTrivia.ValueText);
        Assert.Equal("  'Raw'", customWithTrivia.ToFullString());

        var diag = new DaxDiagnostic("DAXP9994", DaxDiagnosticSeverity.Warning, "note", new TextSpan(0, 1));
        var customWithDiag = (GreenToken)customWithTrivia.Green!.WithAdditionalDiagnostics(diag);
        Assert.Equal("CustomOverride", customWithDiag.ValueText);
        Assert.NotNull(customWithDiag.Diagnostics);
    }

    [Fact]
    public void Green_token_with_trivia_computes_leading_and_trailing_widths_for_single_multi_and_custom_lists()
    {
        var singleLeading = new[] { new GreenTrivia(SyntaxKind.WhitespaceTrivia, "    ") };
        var singleTrailing = new[] { new GreenTrivia(SyntaxKind.WhitespaceTrivia, " ") };
        var multiLeading = new[]
        {
            new GreenTrivia(SyntaxKind.WhitespaceTrivia, "  "),
            new GreenTrivia(SyntaxKind.SlashSlashCommentTrivia, "// note"),
            new GreenTrivia(SyntaxKind.EndOfLineTrivia, "\n"),
            new GreenTrivia(SyntaxKind.WhitespaceTrivia, "    ")
        };
        var multiTrailing = new[]
        {
            new GreenTrivia(SyntaxKind.WhitespaceTrivia, " "),
            new GreenTrivia(SyntaxKind.EndOfLineTrivia, "\n")
        };
        var listLeading = new List<GreenTrivia>(multiLeading);

        var singleTok = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc", leadingTrivia: singleLeading, trailingTrivia: singleTrailing);
        var multiTok = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc", leadingTrivia: multiLeading, trailingTrivia: multiTrailing);
        var listTok = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "abc", leadingTrivia: listLeading, trailingTrivia: singleTrailing);
        var customNoLeading = GreenToken.Create(SyntaxKind.IdentifierToken, "abc", "Custom", leadingTrivia: null, trailingTrivia: singleTrailing);

        Assert.Equal(4, singleTok.LeadingTriviaWidth);
        Assert.Equal(1, singleTok.TrailingTriviaWidth);
        Assert.Equal(8, singleTok.FullWidth);

        Assert.Equal(14, multiTok.LeadingTriviaWidth);
        Assert.Equal(2, multiTok.TrailingTriviaWidth);
        Assert.Equal(19, multiTok.FullWidth);

        Assert.Equal(14, listTok.LeadingTriviaWidth);
        Assert.Equal(1, listTok.TrailingTriviaWidth);
        Assert.Equal(18, listTok.FullWidth);

        Assert.Equal(0, customNoLeading.LeadingTriviaWidth);
        Assert.Equal(1, customNoLeading.TrailingTriviaWidth);
        Assert.Equal(4, customNoLeading.FullWidth);
        Assert.Equal("Custom", customNoLeading.ValueText);

        var diag = new DaxDiagnostic("DAXP9993", DaxDiagnosticSeverity.Warning, "width-check", new TextSpan(0, 1));
        foreach (var tok in new[] { singleTok, multiTok, listTok, customNoLeading })
        {
            var withDiag = (GreenToken)tok.WithAdditionalDiagnostics(diag);
            Assert.Equal(tok.LeadingTriviaWidth, withDiag.LeadingTriviaWidth);
            Assert.Equal(tok.TrailingTriviaWidth, withDiag.TrailingTriviaWidth);
            Assert.Equal(tok.FullWidth, withDiag.FullWidth);
            Assert.Equal(tok.ToFullString(), withDiag.ToFullString());
        }
    }
}
