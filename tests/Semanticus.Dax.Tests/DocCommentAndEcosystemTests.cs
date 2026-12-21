using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;

namespace Semanticus.Dax.Tests;

public sealed class DocCommentAndEcosystemTests
{
    [Fact]
    public void GetDocumentationComment_parses_daxlib_jsdoc_on_query_function_definition()
    {
        const string source = """
            DEFINE
                /// Computes net margin percentage safely.
                /// Returns BLANK when net sales is zero.
                /// @param {DECIMAL} sales - Total net sales.
                /// @param {DECIMAL} cost: Total cost of goods.
                /// @param fallback Value returned on zero sales.
                /// @returns {DECIMAL} Net margin ratio between 0 and 1.
                /// @author Contoso BI
                /// @example
                /// Contoso.Finance.MarginPct(100, 60, 0)
                FUNCTION Contoso.Finance.MarginPct = (
                    sales : DECIMAL VAL,
                    cost : DECIMAL VAL,
                    fallback : DOUBLE = 0
                ) => DIVIDE(sales - cost, sales, fallback)
            EVALUATE
                ROW("Margin", Contoso.Finance.MarginPct(100, 60, 0))
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());

        var query = Assert.IsType<QueryCompilationUnitSyntax>(tree.Root);
        var fn = Assert.IsType<FunctionDefinitionSyntax>(Assert.Single(query.DefineSection!.Definitions));
        var doc = fn.GetDocumentationComment();
        Assert.NotNull(doc);

        Assert.Equal("Computes net margin percentage safely.\nReturns BLANK when net sales is zero.", doc!.Summary);
        Assert.Equal(3, doc.Parameters.Count);

        Assert.Equal("sales", doc.Parameters[0].Name);
        Assert.Equal("DECIMAL", doc.Parameters[0].Type);
        Assert.Equal("Total net sales.", doc.Parameters[0].Description);

        Assert.Equal("cost", doc.Parameters[1].Name);
        Assert.Equal("DECIMAL", doc.Parameters[1].Type);
        Assert.Equal("Total cost of goods.", doc.Parameters[1].Description);

        Assert.Equal("fallback", doc.Parameters[2].Name);
        Assert.Null(doc.Parameters[2].Type);
        Assert.Equal("Value returned on zero sales.", doc.Parameters[2].Description);

        Assert.Equal("Net margin ratio between 0 and 1.", doc.Returns);
        Assert.Equal(6, doc.Tags.Count);
        Assert.Equal("author", doc.Tags[4].Name);
        Assert.Equal("Contoso BI", doc.Tags[4].Value);
        Assert.Equal("example", doc.Tags[5].Name);
        Assert.Equal("Contoso.Finance.MarginPct(100, 60, 0)", doc.Tags[5].Value);
        Assert.Equal(9, doc.RawLines.Count);
    }

    [Fact]
    public void GetDocumentationComment_parses_xml_style_doc_header_on_udf_body()
    {
        const string source =
            "/// <summary>\n/// Adds one to the input.\n/// </summary>\n/// <param name=\"x\">The input value.</param>\n/// <returns>Input plus one.</returns>\n(x) => x + 1";

        var tree = DaxSyntaxTree.ParseUdfBody(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());

        var doc = tree.Root.GetDocumentationComment();
        Assert.NotNull(doc);
        Assert.Equal("Adds one to the input.", doc!.Summary);
        var param = Assert.Single(doc.Parameters);
        Assert.Equal("x", param.Name);
        Assert.Null(param.Type);
        Assert.Equal("The input value.", param.Description);
        Assert.Equal("Input plus one.", doc.Returns);
    }

    [Fact]
    public void GetDocumentationComment_stops_at_blank_lines_and_non_doc_comments()
    {
        const string blankSeparated = """
            /// Detached banner comment.

            /// Attached summary.
            SUM('Sales'[Amount])
            """;

        var blankTree = DaxSyntaxTree.ParseExpression(blankSeparated);
        var blankDoc = blankTree.Root.GetDocumentationComment();
        Assert.NotNull(blankDoc);
        Assert.Equal("Attached summary.", blankDoc!.Summary);
        Assert.Single(blankDoc.RawLines);

        const string slashSeparated = """
            /// Detached banner.
            // Regular comment breaks attachment.
            SUM('Sales'[Amount])
            """;

        var slashTree = DaxSyntaxTree.ParseExpression(slashSeparated);
        Assert.Null(slashTree.Root.GetDocumentationComment());
    }

    [Fact]
    public void DaxDocComment_Parse_handles_raw_lines_and_null_guards()
    {
        var parsed = DaxDocComment.Parse([
            "/// Short summary.",
            "@param {INT64} n - Count",
            "@return Result value"
        ]);
        Assert.NotNull(parsed);
        Assert.Equal("Short summary.", parsed!.Summary);
        Assert.Equal("n", Assert.Single(parsed.Parameters).Name);
        Assert.Equal("INT64", parsed.Parameters[0].Type);
        Assert.Equal("Result value", parsed.Returns);

        Assert.Null(DaxDocComment.Parse(Array.Empty<string>()));
        Assert.Throws<ArgumentNullException>(() => DaxDocComment.Parse((SyntaxNode)null!));
        Assert.Throws<ArgumentNullException>(() => DaxDocComment.Parse((IEnumerable<string>)null!));
        Assert.Throws<ArgumentException>(() => DaxDocComment.Parse(new string[] { null! }));
    }

    [Theory]
    [InlineData("(amount : DECIMAL VAL, rate : DOUBLE = 0.1) => amount * (1 - rate)")]
    [InlineData("(expr : ANYVAL EXPR, dates : TABLE) => CALCULATE(expr, DATESYTD(dates))")]
    [InlineData("(value : NUMERIC VAL, fallback : ANYVAL = BLANK()) => IF(ISBLANK(value), fallback, value)")]
    [InlineData("(metric : SCALAR EXPR, periodCount : INT64 VAL) => VAR x = metric RETURN DIVIDE(x, periodCount)")]
    public void Ga_udf_bodies_parse_cleanly_with_lossless_roundtrip(string source)
    {
        var tree = DaxSyntaxTree.ParseUdfBody(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var unit = Assert.IsType<UdfBodyCompilationUnitSyntax>(tree.Root);
        Assert.NotNull(unit.Lambda.ParameterList);
    }

    [Theory]
    [InlineData("= RUNNINGSUM([Sales], ROWS)")]
    [InlineData("RUNNINGSUM([Sales], COLUMNS)")]
    [InlineData("= MOVINGAVERAGE([Sales], 3, TRUE, ROWS, FIRST)")]
    [InlineData("= PREVIOUS([Sales], 1, ROWS)")]
    [InlineData("= NEXT([Sales], 1, COLUMNS)")]
    [InlineData("= FIRST([Sales], ROWS)")]
    [InlineData("= LAST([Sales], COLUMNS)")]
    [InlineData("= COLLAPSE([Sales], ROWS)")]
    [InlineData("= EXPAND([Sales], ROWS)")]
    [InlineData("= IF(ISATLEVEL([Year]), [Sales], DIVIDE([Sales], COLLAPSE([Sales], ROWS)))")]
    [InlineData("= RUNNINGSUM([Sales], ROWS, RESET = HIGHESTPARENT)")]
    [InlineData("= RANGE(-2, 0, ROWS)")]
    public void Ga_visual_calculations_parse_cleanly_with_lossless_roundtrip(string source)
    {
        var tree = DaxSyntaxTree.ParseVisualCalculation(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.IsType<VisualCalculationCompilationUnitSyntax>(tree.Root);
    }

    [Fact]
    public void Struct_enumerators_match_indexers_and_support_reset_and_boxed_iteration()
    {
        const string source = """
            DEFINE
                MEASURE 'Sales'[A] = SUM('Sales'[Amount])
                MEASURE 'Sales'[B] = CALCULATE([A], 'Date'[Year] IN { 2025, 2026 })
            EVALUATE
                SUMMARIZECOLUMNS('Date'[Year], "A", [A], "B", [B])
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());

        var query = Assert.IsType<QueryCompilationUnitSyntax>(tree.Root);
        var defs = query.DefineSection!.Definitions;

        // SyntaxList<T> struct enumerator + Reset + IEnumerable<T>
        var listFromForEach = new List<SyntaxNode>();
        foreach (var d in defs) listFromForEach.Add(d);
        Assert.Equal(defs.Count, listFromForEach.Count);
        for (var i = 0; i < defs.Count; i++)
            Assert.Equal(defs[i].FullSpan, listFromForEach[i].FullSpan);

        var listEnum = defs.GetEnumerator();
        Assert.True(listEnum.MoveNext());
        var firstSpan = listEnum.Current.FullSpan;
        listEnum.Reset();
        Assert.True(listEnum.MoveNext());
        Assert.Equal(firstSpan, listEnum.Current.FullSpan);
        Assert.Equal(defs.Count, ((IEnumerable<QueryDefinitionSyntax>)defs).Count());

        // SeparatedSyntaxList<T> struct enumerator + Reset + IEnumerable<T>
        var call = tree.Root.GetFunctionCalls("SUMMARIZECOLUMNS").Single();
        var args = call.ArgumentList.Arguments;
        var argsFromForEach = new List<BaseArgumentSyntax>();
        foreach (var a in args) argsFromForEach.Add(a);
        Assert.Equal(args.Count, argsFromForEach.Count);
        for (var i = 0; i < args.Count; i++)
            Assert.Equal(args[i].FullSpan, argsFromForEach[i].FullSpan);

        var sepEnum = args.GetEnumerator();
        Assert.True(sepEnum.MoveNext());
        var firstArgSpan = sepEnum.Current.FullSpan;
        sepEnum.Reset();
        Assert.True(sepEnum.MoveNext());
        Assert.Equal(firstArgSpan, sepEnum.Current.FullSpan);
        Assert.Equal(args.Count, ((IEnumerable<BaseArgumentSyntax>)args).Count());

        // SyntaxTriviaList struct enumerator + Reset + IEnumerable<T>
        var firstToken = tree.Root.GetFirstToken();
        var triviaList = firstToken.TrailingTrivia;
        var triviaFromForEach = new List<SyntaxTrivia>();
        foreach (var tr in triviaList) triviaFromForEach.Add(tr);
        Assert.Equal(triviaList.Count, triviaFromForEach.Count);
        for (var i = 0; i < triviaList.Count; i++)
            Assert.Equal(triviaList[i].FullSpan, triviaFromForEach[i].FullSpan);

        var triviaEnum = triviaList.GetEnumerator();
        if (triviaList.Count > 0)
        {
            Assert.True(triviaEnum.MoveNext());
            var firstTriviaSpan = triviaEnum.Current.FullSpan;
            triviaEnum.Reset();
            Assert.True(triviaEnum.MoveNext());
            Assert.Equal(firstTriviaSpan, triviaEnum.Current.FullSpan);
        }
        Assert.Equal(triviaList.Count, ((IEnumerable<SyntaxTrivia>)triviaList).Count());

        // Empty list enumerators
        SyntaxList<QueryDefinitionSyntax> emptyList = default;
        Assert.False(emptyList.GetEnumerator().MoveNext());
        SeparatedSyntaxList<ArgumentSyntax> emptySep = default;
        Assert.False(emptySep.GetEnumerator().MoveNext());
        SyntaxTokenList emptyTokens = default;
        Assert.False(emptyTokens.GetEnumerator().MoveNext());
        SyntaxTriviaList emptyTrivia = default;
        Assert.False(emptyTrivia.GetEnumerator().MoveNext());
    }

    [Fact]
    public void Fast_descendant_walks_handle_early_break_and_predicates_cleanly()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026, 'Product'[Active] = TRUE())";
        var tree = DaxSyntaxTree.ParseExpression(source);

        // Early break must safely return pooled walk buffers without leaking or corrupting subsequent walks.
        for (var i = 0; i < 64; i++)
        {
            var firstCall = tree.Root.DescendantNodes().First(n => n is CallExpressionSyntax);
            Assert.Equal("CALCULATE", ((CallExpressionSyntax)firstCall).FunctionName);

            var firstTok = tree.Root.DescendantTokens().First(t => t.Kind == SyntaxKind.IdentifierToken);
            Assert.Equal("CALCULATE", firstTok.Text);

            var firstItem = tree.Root.DescendantNodesAndTokens().First();
            Assert.True(firstItem.IsNode || firstItem.IsToken);
        }

        // Predicate pruning skips subtrees under CallExpressionSyntax("SUM")
        var pruned = tree.Root
            .DescendantNodes(n => n is not CallExpressionSyntax c || !c.FunctionName.Equals("SUM", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Contains(pruned, n => n is CallExpressionSyntax c && c.FunctionName == "SUM");
        Assert.DoesNotContain(pruned, n => n is QualifiedNameSyntax q && q.ObjectName == "Amount");
        Assert.Contains(pruned, n => n is QualifiedNameSyntax q && q.ObjectName == "Year");
    }

    [Theory]
    [InlineData("WINDOW(-2, REL, 0, REL, SUMMARIZE(ALLSELECTED('Sales'), 'Date'[Year], 'Date'[Month]), ORDERBY('Date'[Year], ASC, 'Date'[Month], ASC), KEEP, PARTITIONBY('Date'[Year]), MATCHBY('Date'[Month]))")]
    [InlineData("OFFSET(-1, ALLSELECTED('Date'[Year]), ORDERBY('Date'[Year], ASC), DEFAULT, PARTITIONBY('Product'[Category]))")]
    [InlineData("INDEX(1, ALLSELECTED('Customer'[Name]), ORDERBY([Total Sales], DESC), BLANKS, PARTITIONBY('Customer'[Region]))")]
    [InlineData("RANK(DENSE, ALLSELECTED('Product'[Name]), ORDERBY([Total Sales], DESC), LAST, PARTITIONBY('Product'[Category]))")]
    [InlineData("ROWNUMBER(ALLSELECTED('Sales'[OrderId]), ORDERBY('Sales'[Amount], DESC))")]
    public void Modern_fabric_window_functions_parse_cleanly_with_lossless_roundtrip(string source)
    {
        var tree = DaxSyntaxTree.ParseExpression(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.IsType<CallExpressionSyntax>(tree.GetExpressionRoot().Expression);
    }

    [Theory]
    [InlineData("EVALUATE INFO.VIEW.MEASURES()")]
    [InlineData("EVALUATE FILTER(INFO.VIEW.TABLES(), [IsHidden] = FALSE())")]
    [InlineData("EVALUATE SELECTCOLUMNS(INFO.VIEW.COLUMNS(), \"Table\", [Table], \"Column\", [Name]) ORDER BY [Table] ASC")]
    [InlineData("EVALUATE INFO.VIEW.RELATIONSHIPS()")]
    public void Info_view_dmv_queries_parse_cleanly_with_lossless_roundtrip(string source)
    {
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var root = tree.GetQueryRoot();
        Assert.Single(root.Statements);
        Assert.Contains(root.GetFunctionCalls(), c => c.FunctionName.StartsWith("INFO.VIEW.", StringComparison.OrdinalIgnoreCase));
    }
}
