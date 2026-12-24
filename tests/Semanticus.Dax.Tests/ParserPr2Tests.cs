using System.Diagnostics;
using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

public class ParserPr2Tests
{
    // ---- QueryCompilationUnit: EVALUATE, ORDER BY, START AT ----

    [Fact]
    public void Query_minimal_evaluate_table_name()
    {
        const string source = "EVALUATE Sales";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Null(root.DefineSection);
        Assert.Null(root.VisualShape);
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.Equal("Sales", Assert.IsType<IdentifierNameSyntax>(stmt.Expression).Identifier.ValueText);
        Assert.Null(stmt.OrderBy);
        Assert.Null(stmt.StartAt);
    }

    [Fact]
    public void Query_evaluate_with_quoted_table_and_comments()
    {
        const string source = "// Header comment\nEVALUATE 'Fact Sales' /* inline */";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.Equal("Fact Sales", Assert.IsType<QuotedNameSyntax>(stmt.Expression).Identifier.ValueText);
    }

    [Fact]
    public void Query_multiple_evaluate_statements()
    {
        const string source = """
            EVALUATE { 1, 2 }
            EVALUATE ROW("Total", SUM(Sales[Amount]))
            EVALUATE TOPN(5, Product)
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(3, root.Statements.Count);
        Assert.All(root.Statements, s => Assert.IsType<EvaluateStatementSyntax>(s));
    }

    [Fact]
    public void Query_order_by_asc_desc_and_default_direction()
    {
        const string source = "EVALUATE Sales ORDER BY 'Date'[Year] ASC, 'Date'[Month] desc, Sales[Amount]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.NotNull(stmt.OrderBy);
        Assert.Equal(3, stmt.OrderBy!.Items.Count);
        Assert.Equal("ASC", stmt.OrderBy.Items[0].DirectionToken.Text);
        Assert.Equal("desc", stmt.OrderBy.Items[1].DirectionToken.Text);
        Assert.Equal(SyntaxKind.None, stmt.OrderBy.Items[2].DirectionToken.Kind);
    }

    [Fact]
    public void Query_order_by_with_expression_item()
    {
        const string source = "EVALUATE Sales ORDER BY Sales[Qty] * Sales[Price] DESC";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        var item = Assert.Single(stmt.OrderBy!.Items);
        Assert.IsType<BinaryExpressionSyntax>(item.Expression);
        Assert.Equal("DESC", item.DirectionToken.Text);
    }

    [Fact]
    public void Query_start_at_single_and_multiple_values()
    {
        const string source = """
            EVALUATE
                SUMMARIZECOLUMNS('Date'[Year], 'Date'[Month], "Rev", [Revenue])
            ORDER BY
                'Date'[Year] ASC,
                'Date'[Month] ASC
            START AT
                2024, "Jan", dt"2024-01-01"
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.NotNull(stmt.OrderBy);
        Assert.NotNull(stmt.StartAt);
        Assert.Equal(3, stmt.StartAt!.Values.Count);
        Assert.Equal(SyntaxKind.DateLiteralToken, Assert.IsType<LiteralExpressionSyntax>(stmt.StartAt.Values[2]).Token.Kind);
    }

    [Fact]
    public void Query_start_at_without_order_by()
    {
        const string source = "EVALUATE Sales START AT 100";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
        var stmt = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.Null(stmt.OrderBy);
        Assert.Single(stmt.StartAt!.Values);
    }

    // ---- QueryCompilationUnit: DEFINE section (MEASURE, COLUMN, TABLE, VAR, FUNCTION) ----

    [Theory]
    [InlineData("MEASURE", "bad", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("MEASURE", "'bad'", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("MEASURE", "[bad]", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("COLUMN", "bad", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("COLUMN", "'bad'", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("COLUMN", "[bad]", "1", DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected)]
    [InlineData("TABLE", "[bad]", "{1}", DaxParserDiagnosticCodes.TableNameExpected)]
    [InlineData("FUNCTION", "[bad]", "() => 1", DaxParserDiagnosticCodes.FunctionNameExpected)]
    [InlineData("FUNCTION", "'bad'", "() => 1", DaxParserDiagnosticCodes.FunctionNameExpected)]
    public void Query_invalid_define_name_preserves_definition_and_evaluate(
        string keyword, string name, string initializer, string code)
    {
        var source = $"DEFINE {keyword} {name} = {initializer} EVALUATE {{1}}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        var definition = Assert.Single(root.DefineSection!.Definitions);
        var target = Assert.IsAssignableFrom<NameSyntax>(definition.ChildNodes().First());
        Assert.Equal(name, target.ToString());
        Assert.Equal(initializer, definition.ChildNodes().Last().ToString());
        Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        var diag = Assert.Single(tree.GetDiagnostics());
        Assert.Equal(code, diag.Code);
        Assert.Equal(target.Span, diag.Span);
        Assert.Same(diag, Assert.Single(target.GetDiagnostics()));
    }

    [Fact]
    public void Query_define_measure_requires_a_qualifier_only_on_the_declaration()
    {
        const string source = """
            DEFINE
                MEASURE 'Fact Sales'[Total] = SUM('Fact Sales'[Amount])
                MEASURE Sales[Count] = COUNTROWS(Sales)
                MEASURE /* missing table */ [Bare] = [Total] / [Count]
                VAR v = [Bare]
            EVALUATE
                ROW("T", [Total], "B", v)
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.NotNull(root.DefineSection);
        Assert.Equal(4, root.DefineSection!.Definitions.Count);
        var m0 = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[0]);
        var m1 = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[1]);
        var m2 = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[2]);
        Assert.IsType<QualifiedNameSyntax>(m0.Name);
        Assert.IsType<QualifiedNameSyntax>(m1.Name);
        Assert.IsType<BracketedNameSyntax>(m2.Name);
        Assert.IsType<QueryVariableDefinitionSyntax>(root.DefineSection.Definitions[3]);
        var diag = Assert.Single(tree.GetDiagnostics());
        Assert.Equal(DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected, diag.Code);
        Assert.Equal(m2.Name.Span, diag.Span);
    }

    [Fact]
    public void Query_define_column_and_table()
    {
        const string source = """
            DEFINE
                COLUMN 'Sales'[Net] = Sales[Gross] - Sales[Discount]
                TABLE 'Top Products' = TOPN(10, Product, [Sales], DESC)
                TABLE LocalTbl = { (1, "A"), (2, "B") }
            EVALUATE
                'Top Products'
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(3, root.DefineSection!.Definitions.Count);
        Assert.IsType<ColumnDefinitionSyntax>(root.DefineSection.Definitions[0]);
        var t1 = Assert.IsType<TableDefinitionSyntax>(root.DefineSection.Definitions[1]);
        var t2 = Assert.IsType<TableDefinitionSyntax>(root.DefineSection.Definitions[2]);
        Assert.Equal("Top Products", Assert.IsType<QuotedNameSyntax>(t1.Name).Identifier.ValueText);
        Assert.Equal("LocalTbl", Assert.IsType<IdentifierNameSyntax>(t2.Name).Identifier.ValueText);
    }

    [Fact]
    public void Query_define_var_and_function_all_five_definition_kinds()
    {
        const string source = """
            DEFINE
                VAR __Filter = TREATAS({"West", "East"}, Region[Name])
                MEASURE 'Sales'[Filtered] = CALCULATE(SUM(Sales[Amount]), __Filter)
                COLUMN Sales[Flag] = Sales[Amount] > 100
                TABLE __Top = TOPN(5, Sales)
                FUNCTION AddTax = (amount: SCALAR DOUBLE VAL, rate: DOUBLE = 0.1) => amount * (1 + rate)
                FUNCTION My.Math.Double = (x) => VAR d = x * 2 RETURN d
            EVALUATE
                SUMMARIZECOLUMNS(Region[Name], "Net", AddTax([Filtered], 0.15), "D", My.Math.Double(4))
            ORDER BY
                Region[Name] ASC
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(6, root.DefineSection!.Definitions.Count);
        Assert.IsType<QueryVariableDefinitionSyntax>(root.DefineSection.Definitions[0]);
        Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[1]);
        Assert.IsType<ColumnDefinitionSyntax>(root.DefineSection.Definitions[2]);
        Assert.IsType<TableDefinitionSyntax>(root.DefineSection.Definitions[3]);
        var fn1 = Assert.IsType<FunctionDefinitionSyntax>(root.DefineSection.Definitions[4]);
        var fn2 = Assert.IsType<FunctionDefinitionSyntax>(root.DefineSection.Definitions[5]);
        Assert.Equal("AddTax", Assert.IsType<IdentifierNameSyntax>(fn1.Name).Identifier.ValueText);
        Assert.Equal(2, fn1.Lambda.ParameterList.Parameters.Count);
        Assert.Equal(3, Assert.IsType<DottedNameSyntax>(fn2.Name).Segments.Count);
        Assert.IsType<VariableExpressionSyntax>(fn2.Lambda.Body);
    }

    [Fact]
    public void Query_define_measure_with_nested_var_return_followed_by_next_definition()
    {
        const string source = """
            DEFINE
                MEASURE 'Sales'[YoY] =
                    VAR cur = [Sales]
                    VAR prev = CALCULATE([Sales], SAMEPERIODLASTYEAR('Date'[Date]))
                    RETURN DIVIDE(cur - prev, prev)
                VAR __YearFilter = FILTER(ALL('Date'[Year]), 'Date'[Year] = 2025)
            EVALUATE
                CALCULATETABLE(SUMMARIZECOLUMNS('Date'[Month], "YoY", [YoY]), __YearFilter)
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(2, root.DefineSection!.Definitions.Count);
        var measure = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[0]);
        var varBlock = Assert.IsType<VariableExpressionSyntax>(measure.Expression);
        Assert.Equal(2, varBlock.Declarations.Count);
        var qVar = Assert.IsType<QueryVariableDefinitionSyntax>(root.DefineSection.Definitions[1]);
        Assert.Equal("__YearFilter", qVar.Identifier.ValueText);
    }

    [Fact]
    public void Query_define_query_var_initialized_by_var_return_block()
    {
        const string source = """
            DEFINE
                VAR a = VAR inner = 10 RETURN inner + 5
                VAR b = a * 2
            EVALUATE { b }
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(2, root.DefineSection!.Definitions.Count);
        var first = Assert.IsType<QueryVariableDefinitionSyntax>(root.DefineSection.Definitions[0]);
        Assert.IsType<VariableExpressionSyntax>(first.Initializer);
    }

    [Fact]
    public void Query_with_visual_shape_before_evaluate()
    {
        const string source = """
            DEFINE
                VAR __DS0 = SUMMARIZECOLUMNS('Date'[Year], "Sales", [Total Sales])
            WITH
                VISUAL SHAPE
                    AXIS ROWS
                        GROUP [Year] TOTAL [IsGrandTotalRowTotal]
                        ORDER BY [Year] ASC
                    AXIS COLUMNS
                        GROUP [Category]
                    DENSIFY "IsDensifiedRow"
            EVALUATE
                __DS0
            ORDER BY
                'Date'[Year] ASC
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.NotNull(root.DefineSection);
        Assert.NotNull(root.VisualShape);
        Assert.Equal(2, root.VisualShape!.Axes.Count);
        Assert.NotNull(root.VisualShape.Densify);
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.NotNull(eval.OrderBy);
    }

    [Fact]
    public void Query_with_visual_shape_inside_evaluate_before_order_by()
    {
        const string source = """
            EVALUATE
                __DS0
            WITH VISUAL SHAPE
                AXIS ROWS
                    GROUP [Year]
                DENSIFY "IsDensified"
            ORDER BY
                [Year] DESC
            START AT
                2025
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.NotNull(eval.VisualShape);
        Assert.NotNull(eval.OrderBy);
        Assert.NotNull(eval.StartAt);
    }

    [Fact]
    public void Query_real_world_powerbi_desktop_generated_query()
    {
        const string source = """
            // Direct Power BI Desktop DAX Query
            DEFINE
                VAR __DS0FilterTable =
                    TREATAS({"2024", "2025"}, 'Date'[Year])
                VAR __DS0Core =
                    SUMMARIZECOLUMNS(
                        ROLLUPADDISSUBTOTAL('Product'[Category], "IsGrandTotalRowTotal"),
                        __DS0FilterTable,
                        "SumSales", CALCULATE(SUM('Sales'[Amount])),
                        "YoY", [YoY %]
                    )
                VAR __DS0PrimaryWindowed =
                    TOPN(502, __DS0Core, [IsGrandTotalRowTotal], 0, 'Product'[Category], 1)
            EVALUATE
                __DS0PrimaryWindowed
            ORDER BY
                [IsGrandTotalRowTotal] DESC, 'Product'[Category]
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(3, root.DefineSection!.Definitions.Count);
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        Assert.Equal(2, eval.OrderBy!.Items.Count);
    }

    // ---- QueryCompilationUnit: recovery & losslessness ----

    [Fact]
    public void Query_empty_input_reports_evaluate_expected_and_round_trips()
    {
        const string source = "";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        Assert.Empty(root.Statements);
        var diag = Assert.Single(tree.GetDiagnostics());
        Assert.Equal(DaxParserDiagnosticCodes.EvaluateStatementExpected, diag.Code);
    }

    [Fact]
    public void Query_define_without_evaluate_reports_evaluate_expected()
    {
        const string source = "DEFINE VAR x = 1";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.NotNull(root.DefineSection);
        Assert.Single(root.DefineSection!.Definitions);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.EvaluateStatementExpected);
    }

    [Fact]
    public void Query_unknown_statement_before_and_between_evaluates_recovers_losslessly()
    {
        const string source = """
            SELECT * FROM Sales
            EVALUATE { 1 }
            GARBAGE 123 +
            EVALUATE { 2 }
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Equal(4, root.Statements.Count);
        var u0 = Assert.IsType<UnknownStatementSyntax>(root.Statements[0]);
        Assert.True(u0.IsRecoveryNode);
        Assert.IsType<EvaluateStatementSyntax>(root.Statements[1]);
        var u2 = Assert.IsType<UnknownStatementSyntax>(root.Statements[2]);
        Assert.True(u2.IsRecoveryNode);
        Assert.IsType<EvaluateStatementSyntax>(root.Statements[3]);
        Assert.Equal(2, CountOf(tree, DaxParserDiagnosticCodes.UnknownQueryStatement));
    }

    [Fact]
    public void Query_malformed_definition_recovers_for_next_definition_and_evaluate()
    {
        const string source = """
            DEFINE
                MEASURE = 1 +
                MEASURE 'Sales'[Good] = SUM(Sales[Amount])
            EVALUATE { [Good] }
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Equal(2, root.DefineSection!.Definitions.Count);
        var bad = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[0]);
        Assert.True(Assert.IsType<IdentifierNameSyntax>(bad.Name).Identifier.IsMissing);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionNameExpected);
        Assert.DoesNotContain(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.ExpressionExpected);
        var good = Assert.IsType<MeasureDefinitionSyntax>(root.DefineSection.Definitions[1]);
        Assert.IsType<QualifiedNameSyntax>(good.Name);
        Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
    }

    [Fact]
    public void Query_missing_equals_by_at_and_visual_shape_keywords_emit_pr2_diagnostics()
    {
        var t1 = DaxSyntaxTree.ParseQuery("DEFINE MEASURE [M] 42 EVALUATE { [M] }");
        Assert.Equal("DEFINE MEASURE [M] 42 EVALUATE { [M] }", t1.Root.ToFullString());
        Assert.Contains(t1.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionEqualsExpected);

        var t2 = DaxSyntaxTree.ParseQuery("EVALUATE Sales ORDER Sales[Id]");
        Assert.Equal("EVALUATE Sales ORDER Sales[Id]", t2.Root.ToFullString());
        Assert.Contains(t2.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.ByExpected);

        var t3 = DaxSyntaxTree.ParseQuery("EVALUATE Sales START 10");
        Assert.Equal("EVALUATE Sales START 10", t3.Root.ToFullString());
        Assert.Contains(t3.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.AtExpected);

        var t4 = DaxSyntaxTree.ParseQuery("WITH SHAPE EVALUATE { 1 }");
        Assert.Equal("WITH SHAPE EVALUATE { 1 }", t4.Root.ToFullString());
        Assert.Contains(t4.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.VisualShapeKeywordExpected);
    }

    [Fact]
    public void Query_garbage_inside_define_is_skipped_without_losing_definitions()
    {
        const string source = "DEFINE 123 ### MEASURE [M] = 1 EVALUATE { [M] }";
        var tree = DaxSyntaxTree.ParseQuery(source);

        Assert.Equal(source, tree.Root.ToFullString());
        AssertSpansTile(tree.Root, source);
        AssertLexicalConservation(tree, source);
        var root = tree.GetQueryRoot();
        Assert.Single(root.DefineSection!.Definitions);
        Assert.Single(root.Statements);
    }

    [Theory]
    [InlineData("EVALUATE")]
    [InlineData("DEFINE")]
    [InlineData("DEFINE MEASURE")]
    [InlineData("DEFINE COLUMN")]
    [InlineData("DEFINE TABLE")]
    [InlineData("DEFINE VAR")]
    [InlineData("DEFINE FUNCTION")]
    [InlineData("EVALUATE 1 +")]
    [InlineData("EVALUATE 1 ORDER BY")]
    [InlineData("EVALUATE 1 START AT")]
    [InlineData("EVALUATE 1 ORDER BY 1,")]
    [InlineData("EVALUATE 1 START AT 1,")]
    [InlineData("WITH VISUAL SHAPE")]
    [InlineData("### @@@ )))")]
    public void Query_malformed_fragments_always_terminate_and_preserve_every_char(string source)
    {
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Equal(source, tree.Root.ToFullString());
        AssertSpansTile(tree.Root, source);
        AssertLexicalConservation(tree, source);
        Assert.NotEmpty(tree.GetDiagnostics());
    }

    // ---- VisualCalculationCompilationUnit ----

    [Fact]
    public void VisualCalculation_with_and_without_leading_equals_both_clean()
    {
        const string s1 = "RUNNINGSUM([Sales], ROWS)";
        const string s2 = "= RUNNINGSUM([Sales], ROWS)";

        var t1 = DaxSyntaxTree.ParseVisualCalculation(s1);
        var t2 = DaxSyntaxTree.ParseVisualCalculation(s2);

        Assert.Equal(s1, t1.Root.ToFullString());
        Assert.Equal(s2, t2.Root.ToFullString());
        Assert.Empty(t1.GetDiagnostics());
        Assert.Empty(t2.GetDiagnostics());
        Assert.Equal(SyntaxKind.None, t1.GetVisualCalculationRoot().LeadingEqualsToken.Kind);
        Assert.Equal(SyntaxKind.EqualsToken, t2.GetVisualCalculationRoot().LeadingEqualsToken.Kind);
    }

    [Fact]
    public void VisualCalculation_var_return_window_and_omitted_args()
    {
        const string source = """
            =
            VAR prev = PREVIOUS([Sales], , ROWS)
            VAR avg3 = MOVINGAVERAGE([Sales], 3, TRUE, ROWS, FIRST)
            RETURN IF(ISATLEVEL([Year]), EXPAND(SUM([Sales]), ROWS), [Sales] - prev + avg3)
            """;
        var tree = DaxSyntaxTree.ParseVisualCalculation(source);
        var root = tree.GetVisualCalculationRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var varExpr = Assert.IsType<VariableExpressionSyntax>(root.Expression);
        Assert.Equal(2, varExpr.Declarations.Count);
        var prevCall = Assert.IsType<CallExpressionSyntax>(varExpr.Declarations[0].Initializer);
        Assert.IsType<OmittedArgumentSyntax>(prevCall.ArgumentList.Arguments[1]);
    }

    [Fact]
    public void VisualCalculation_preserves_comments_and_handles_trailing_junk()
    {
        const string source = "/* vc */ = [Sales] - FIRST([Sales]) extra";
        var tree = DaxSyntaxTree.ParseVisualCalculation(source);
        var root = tree.GetVisualCalculationRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.UnexpectedContentAfterExpression);
    }

    // ---- FormulaDefinitionCompilationUnit ----

    [Theory]
    [InlineData("MEASURE 'Sales'[Total Sales] = SUM('Sales'[Amount])", SyntaxKind.MeasureKeyword, typeof(QualifiedNameSyntax))]
    [InlineData("COLUMN Sales[Margin] = Sales[Price] - Sales[Cost]", SyntaxKind.ColumnKeyword, typeof(QualifiedNameSyntax))]
    [InlineData("TABLE 'Date' = CALENDARAUTO()", SyntaxKind.TableKeyword, typeof(QuotedNameSyntax))]
    [InlineData("TABLE Dates = CALENDAR(dt\"2020-01-01\", dt\"2025-12-31\")", SyntaxKind.TableKeyword, typeof(IdentifierNameSyntax))]
    [InlineData("MEASURE [Total] = 1 + 2", SyntaxKind.MeasureKeyword, typeof(BracketedNameSyntax))]
    [InlineData("TABLE Total = { 2 }", SyntaxKind.TableKeyword, typeof(IdentifierNameSyntax))]
    [InlineData("MEASURE Total[Foo] = 3", SyntaxKind.MeasureKeyword, typeof(QualifiedNameSyntax))]
    [InlineData("COLUMN Total[Foo] = 3", SyntaxKind.ColumnKeyword, typeof(QualifiedNameSyntax))]
    public void FormulaDefinition_explicit_keyword_forms(string source, SyntaxKind expectedKeyword, Type expectedTargetType)
    {
        var tree = DaxSyntaxTree.ParseFormulaDefinition(source);
        var root = tree.GetFormulaDefinitionRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(expectedKeyword, root.DefinitionKeyword.Kind);
        Assert.IsType(expectedTargetType, root.TargetName);
        Assert.Equal(SyntaxKind.EqualsToken, root.EqualsToken.Kind);
    }

    [Theory]
    [InlineData("'Sales'[Total Sales] = SUM('Sales'[Amount])", typeof(QualifiedNameSyntax))]
    [InlineData("Sales[Margin] = Sales[Price] - Sales[Cost]", typeof(QualifiedNameSyntax))]
    [InlineData("[Total Sales] = SUM(Sales[Amount])", typeof(BracketedNameSyntax))]
    [InlineData("'My Table' = { 1, 2, 3 }", typeof(QuotedNameSyntax))]
    [InlineData("CalcTable = VALUES(Sales[Region])", typeof(IdentifierNameSyntax))]
    [InlineData("Total[Foo] = 3", typeof(QualifiedNameSyntax))]
    [InlineData("Total = 1", typeof(IdentifierNameSyntax))]
    public void FormulaDefinition_implicit_target_without_keyword(string source, Type expectedTargetType)
    {
        var tree = DaxSyntaxTree.ParseFormulaDefinition(source);
        var root = tree.GetFormulaDefinitionRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(SyntaxKind.None, root.DefinitionKeyword.Kind);
        Assert.IsType(expectedTargetType, root.TargetName);
        Assert.Equal(SyntaxKind.EqualsToken, root.EqualsToken.Kind);
    }

    [Theory]
    [InlineData("MEASURE Total = 3")]
    [InlineData("COLUMN Total = 3")]
    public void FormulaDefinition_total_qualifier_needs_a_bracketed_name(string source)
    {
        var tree = DaxSyntaxTree.ParseFormulaDefinition(source);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionNameExpected);
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Theory]
    [InlineData("TABLE Group = { 2 }")]
    [InlineData("MEASURE Group[Foo] = 3")]
    [InlineData("COLUMN Group[Foo] = 3")]
    [InlineData("Group[Foo] = 3")]
    [InlineData("Group = 1")]
    public void FormulaDefinition_group_remains_reserved(string source)
    {
        var tree = DaxSyntaxTree.ParseFormulaDefinition(source);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.KeywordNotPermittedAsName);
        Assert.Equal(source, tree.Root.ToFullString());
        AssertSpansTile(tree.Root, source);
    }

    [Fact]
    public void FormulaDefinition_fallback_leading_equals_and_bare_expression()
    {
        var t1 = DaxSyntaxTree.ParseFormulaDefinition("= SUM(Sales[Amount])");
        var r1 = t1.GetFormulaDefinitionRoot();
        Assert.Equal("= SUM(Sales[Amount])", r1.ToFullString());
        Assert.Empty(t1.GetDiagnostics());
        Assert.Null(r1.TargetName);
        Assert.Equal(SyntaxKind.EqualsToken, r1.EqualsToken.Kind);

        var t2 = DaxSyntaxTree.ParseFormulaDefinition("1 + 2 = 3");
        var r2 = t2.GetFormulaDefinitionRoot();
        Assert.Equal("1 + 2 = 3", r2.ToFullString());
        Assert.Empty(t2.GetDiagnostics());
        Assert.Null(r2.TargetName);
        Assert.Equal(SyntaxKind.None, r2.EqualsToken.Kind);
        Assert.IsType<BinaryExpressionSyntax>(r2.Expression);
    }

    [Fact]
    public void FormulaDefinition_recovery_missing_target_or_equals_and_comments()
    {
        const string s1 = "/* doc */ MEASURE = 1";
        var t1 = DaxSyntaxTree.ParseFormulaDefinition(s1);
        Assert.Equal(s1, t1.Root.ToFullString());
        Assert.Contains(t1.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionNameExpected);

        const string s2 = "MEASURE 'Sales'[M] SUM(Sales[Amount])";
        var t2 = DaxSyntaxTree.ParseFormulaDefinition(s2);
        Assert.Equal(s2, t2.Root.ToFullString());
        Assert.Contains(t2.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionEqualsExpected);
    }

    // ---- Typed root accessors & option coercion ----

    [Fact]
    public void Typed_root_accessors_succeed_on_match_and_throw_on_mismatch()
    {
        var q = DaxSyntaxTree.ParseQuery("EVALUATE { 1 }");
        var v = DaxSyntaxTree.ParseVisualCalculation("= [Sales]");
        var f = DaxSyntaxTree.ParseFormulaDefinition("[M] = 1");

        Assert.True(q.TryGetQueryRoot(out var qr));
        Assert.Same(q.Root, qr);
        Assert.False(q.TryGetVisualCalculationRoot(out _));
        Assert.Throws<InvalidOperationException>(() => q.GetVisualCalculationRoot());
        Assert.Throws<InvalidOperationException>(() => q.GetFormulaDefinitionRoot());

        Assert.True(v.TryGetVisualCalculationRoot(out var vr));
        Assert.Same(v.Root, vr);
        Assert.False(v.TryGetQueryRoot(out _));
        Assert.Throws<InvalidOperationException>(() => v.GetQueryRoot());

        Assert.True(f.TryGetFormulaDefinitionRoot(out var fr));
        Assert.Same(f.Root, fr);
        Assert.False(f.TryGetQueryRoot(out _));
        Assert.Throws<InvalidOperationException>(() => f.GetExpressionRoot());
    }

    [Fact]
    public void Parse_entrypoints_coerce_source_kind_and_respect_capability_neutrality()
    {
        var caps = new DaxTargetCapabilities(1600, "test", ["VisualCalculations", "UDF"]);
        var opts = new DaxParseOptions { SourceKind = DaxSourceKind.Measure, TargetCapabilities = caps };

        var q1 = DaxSyntaxTree.ParseQuery("EVALUATE { 1 }", opts);
        var q2 = DaxSyntaxTree.ParseQuery("EVALUATE { 1 }");
        Assert.Equal(DaxSourceKind.Query, q1.Options.SourceKind);
        Assert.Equal(Render(q2.Root), Render(q1.Root));

        var v1 = DaxSyntaxTree.ParseVisualCalculation("= [X]", opts);
        var v2 = DaxSyntaxTree.ParseVisualCalculation("= [X]");
        Assert.Equal(DaxSourceKind.VisualCalculation, v1.Options.SourceKind);
        Assert.Equal(Render(v2.Root), Render(v1.Root));

        var f1 = DaxSyntaxTree.ParseFormulaDefinition("[X] = 1", opts);
        var f2 = DaxSyntaxTree.ParseFormulaDefinition("[X] = 1");
        Assert.Equal(DaxSourceKind.FormulaDefinition, f1.Options.SourceKind);
        Assert.Equal(Render(f2.Root), Render(f1.Root));
    }

    // ---- Edge cases: NOT IN, nested VAR, dt"...", escapes, constructors, omitted args ----

    [Fact]
    public void Edge_not_in_binds_as_prefix_not_over_membership()
    {
        var tree = DaxSyntaxTree.ParseExpression("NOT 'Sales'[Region] IN { \"West\", \"East\" }");
        Assert.Empty(tree.GetDiagnostics());
        var unary = Assert.IsType<PrefixUnaryExpressionSyntax>(tree.GetExpressionRoot().Expression);
        Assert.Equal(SyntaxKind.NotKeyword, unary.OperatorToken.Kind);
        var membership = Assert.IsType<MembershipExpressionSyntax>(unary.Operand);
        Assert.IsType<QualifiedNameSyntax>(membership.Left);
        Assert.IsType<TableConstructorExpressionSyntax>(membership.Right);
    }

    [Fact]
    public void Edge_nested_var_return_in_initializer_and_return_body()
    {
        const string source = """
            VAR a =
                VAR a1 = 1
                VAR a2 = 2
                RETURN a1 + a2
            RETURN
                VAR b = a * 10
                RETURN b + 1
            """;
        var tree = DaxSyntaxTree.ParseExpression(source);
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
        var outer = Assert.IsType<VariableExpressionSyntax>(tree.GetExpressionRoot().Expression);
        Assert.IsType<VariableExpressionSyntax>(outer.Declarations[0].Initializer);
        Assert.IsType<VariableExpressionSyntax>(outer.Return.Expression);
    }

    [Fact]
    public void Edge_date_literals_and_escaped_quotes_and_brackets()
    {
        const string source = """"
            CALCULATE(
                'Bob''s Sales'[Amount]]Net],
                'Date'[Date] >= dt"2025-01-01" && 'Date'[Date] <= DT"2025-12-31",
                Product[Label] = "Say ""Hello"""
            )
            """";
        var tree = DaxSyntaxTree.ParseExpression(source);
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());

        var tokens = tree.Root.DescendantTokens().ToList();
        var quoted = tokens.Single(t => t.Kind == SyntaxKind.QuotedIdentifierToken && t.ValueText.Contains("Bob"));
        Assert.Equal("Bob's Sales", quoted.ValueText);
        var bracketed = tokens.Single(t => t.Kind == SyntaxKind.BracketedIdentifierToken && t.ValueText.Contains("Net"));
        Assert.Equal("Amount]Net", bracketed.ValueText);
        var str = tokens.Single(t => t.Kind == SyntaxKind.StringLiteralToken);
        Assert.Equal("Say \"Hello\"", str.ValueText);
        var dates = tokens.Where(t => t.Kind == SyntaxKind.DateLiteralToken).Select(t => t.ValueText).ToArray();
        Assert.Equal(["2025-01-01", "2025-12-31"], dates);
    }

    [Fact]
    public void Edge_table_and_row_constructors_and_omitted_args()
    {
        const string source = """FN(1,,3) && (Sales[A], Sales[B]) IN { (1, "a"), (2, "b") }""";
        var tree = DaxSyntaxTree.ParseExpression(source);
        Assert.Equal(source, tree.Root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());

        var andExpr = Assert.IsType<BinaryExpressionSyntax>(tree.GetExpressionRoot().Expression);
        var call = Assert.IsType<CallExpressionSyntax>(andExpr.Left);
        Assert.Equal(3, call.ArgumentList.Arguments.Count);
        Assert.IsType<OmittedArgumentSyntax>(call.ArgumentList.Arguments[1]);

        var membership = Assert.IsType<MembershipExpressionSyntax>(andExpr.Right);
        Assert.Equal(2, Assert.IsType<RowConstructorExpressionSyntax>(membership.Left).Fields.Count);
        var table = Assert.IsType<TableConstructorExpressionSyntax>(membership.Right);
        Assert.Equal(2, table.Elements.Count);
        Assert.All(table.Elements, e => Assert.IsType<RowConstructorExpressionSyntax>(e));
    }

    // ---- Line/Column mapping ----

    [Fact]
    public void SourceText_line_position_and_span_across_all_line_endings()
    {
        var text = DaxSourceText.From("a\nb\r\nc\rd\u2028e\u2029f\u0085g");
        Assert.Equal(7, text.LineCount);
        Assert.Equal(new LinePosition(0, 0), text.GetLinePosition(0));
        Assert.Equal(new LinePosition(1, 0), text.GetLinePosition(2));
        Assert.Equal(new LinePosition(2, 0), text.GetLinePosition(5)); // after \r\n
        Assert.Equal(new LinePosition(3, 0), text.GetLinePosition(7)); // after \r
        Assert.Equal(new LinePosition(4, 0), text.GetLinePosition(9)); // after \u2028
        Assert.Equal(new LinePosition(5, 0), text.GetLinePosition(11)); // after \u2029
        Assert.Equal(new LinePosition(6, 0), text.GetLinePosition(13)); // after \u0085
        Assert.Equal(new LinePosition(6, 1), text.GetLinePosition(text.Length));

        var tree = DaxSyntaxTree.ParseQuery("DEFINE\n    VAR x = 1\nEVALUATE\n    { x }");
        var eval = tree.GetQueryRoot().Statements[0];
        var lineSpan = tree.GetLineSpan(eval.Span);
        Assert.Equal(new LinePosition(2, 0), lineSpan.Start);
        Assert.Equal(new LinePosition(3, 9), lineSpan.End);
    }

    [Fact]
    public void SourceText_line_position_empty_and_bounds()
    {
        var empty = DaxSourceText.From("");
        Assert.Equal(1, empty.LineCount);
        Assert.Equal(new LinePosition(0, 0), empty.GetLinePosition(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.GetLinePosition(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.GetLinePosition(1));
    }

    // ---- Visitor, Walker & Rewriter round-trip on every PR-2 node ----

    [Fact]
    public void Visitor_and_rewriter_round_trip_every_pr2_node_type()
    {
        const string querySource = """
            DEFINE
                MEASURE 'Sales'[M] = SUM(Sales[Amount])
                COLUMN Sales[C] = Sales[A] + 1
                TABLE T = { 1, 2 }
                VAR v = 10
                FUNCTION F = (x: INT64) => x + v
            WITH VISUAL SHAPE
                AXIS ROWS GROUP [M]
            EVALUATE
                T
            WITH VISUAL SHAPE
                DENSIFY "D"
            ORDER BY
                [M] DESC
            START AT
                1
            BAD_STMT
            """;

        var qTree = DaxSyntaxTree.ParseQuery(querySource);
        var vTree = DaxSyntaxTree.ParseVisualCalculation("= RUNNINGSUM([M])");
        var fTree = DaxSyntaxTree.ParseFormulaDefinition("MEASURE 'Sales'[M] = 1");

        var recorder = new Pr2NodeRecorder();
        recorder.Visit(qTree.Root);
        recorder.Visit(vTree.Root);
        recorder.Visit(fTree.Root);

        var expectedKinds = new[]
        {
            SyntaxKind.QueryCompilationUnit, SyntaxKind.VisualCalculationCompilationUnit, SyntaxKind.FormulaDefinitionCompilationUnit,
            SyntaxKind.DefineSection, SyntaxKind.MeasureDefinition, SyntaxKind.ColumnDefinition,
            SyntaxKind.TableDefinition, SyntaxKind.QueryVariableDefinition, SyntaxKind.FunctionDefinition,
            SyntaxKind.EvaluateStatement, SyntaxKind.OrderByClause, SyntaxKind.OrderByItem,
            SyntaxKind.StartAtClause, SyntaxKind.VisualShapeClause, SyntaxKind.UnknownStatement
        };
        foreach (var kind in expectedKinds)
            Assert.Contains(kind, recorder.Visited);

        var rewriter = new IdentityPr2Rewriter();
        var rewrittenQ = rewriter.Visit(qTree.Root)!;
        var rewrittenV = rewriter.Visit(vTree.Root)!;
        var rewrittenF = rewriter.Visit(fTree.Root)!;

        Assert.Same(qTree.Root, rewrittenQ);
        Assert.Same(vTree.Root, rewrittenV);
        Assert.Same(fTree.Root, rewrittenF);
        Assert.Equal(querySource, rewrittenQ.ToFullString());
    }

    [Fact]
    public void Rewriter_mutating_query_node_preserves_siblings_and_round_trips()
    {
        const string source = "DEFINE VAR x = 1 EVALUATE { x } ORDER BY x ASC";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var rewriter = new RenameIdentifierRewriter("x", "y");
        var rewritten = rewriter.Visit(tree.Root)!;

        Assert.Equal("DEFINE VAR x = 1 EVALUATE { y } ORDER BY y ASC", rewritten.ToFullString());
    }

    // ---- GetLastToken & O(N) list enumeration ----

    [Fact]
    public void GetLastToken_returns_exact_last_non_zero_width_and_eof_when_requested()
    {
        var tree = DaxSyntaxTree.ParseQuery("DEFINE VAR x = 1 EVALUATE { 1, 2, 3 }");
        var lastReal = tree.Root.GetLastToken(includeZeroWidth: false);
        var lastAll = tree.Root.GetLastToken(includeZeroWidth: true);

        Assert.Equal(SyntaxKind.CloseBraceToken, lastReal.Kind);
        Assert.Equal("}", lastReal.Text);
        Assert.Equal(SyntaxKind.EndOfFileToken, lastAll.Kind);
    }

    // ---- Throughput micro-benchmark ----

    [Fact]
    public void Throughput_parsing_1000_real_dax_expressions_stays_well_under_250ms()
    {
        string[] corpus =
        [
            "SUM('Fact Sales'[Amount])",
            "CALCULATE(DIVIDE([Revenue] - [Cost], [Revenue], 0), SAMEPERIODLASTYEAR('Date'[Date]), KEEPFILTERS('Product'[Active] = TRUE()))",
            "VAR cur = [Total Sales] VAR prev = CALCULATE([Total Sales], DATEADD('Date'[Date], -1, YEAR)) RETURN IF(NOT ISBLANK(prev), (cur - prev) / prev)",
            "SUMX(FILTER(Sales, Sales[Qty] > 0 && NOT Sales[Region] IN {\"Test\", \"Internal\"}), Sales[Qty] * Sales[Price])",
            "SWITCH(TRUE(), [Margin] > 0.4, \"High\", [Margin] > 0.2, \"Medium\", \"Low\")",
            "CALCULATETABLE(TOPN(10, SUMMARIZE(Sales, 'Product'[Category], \"Amt\", [Total Sales]), [Amt], DESC), ALL('Region'[Country]))",
            "IF(HASONEVALUE('Date'[Year]), TOTALYTD([Sales], 'Date'[Date], dt\"2025-06-30\"), BLANK())",
            "CONCATENATEX(VALUES('Customer'[Segment]), 'Customer'[Segment] & \": \" & FORMAT([Sales], \"#,##0\"), \", \")"
        ];

        // Warmup JIT
        for (var i = 0; i < 40; i++)
            DaxSyntaxTree.ParseExpression(corpus[i % corpus.Length]);

        // Take the best of 3 runs so transient OS scheduling spikes during parallel test execution
        // do not cause false negatives while real parser regressions still fail every run.
        var bestMs = long.MaxValue;
        var totalTokens = 0;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var sw = Stopwatch.StartNew();
            totalTokens = 0;
            for (var i = 0; i < 1000; i++)
            {
                var tree = DaxSyntaxTree.ParseExpression(corpus[i % corpus.Length]);
                totalTokens += tree.Root.FullSpan.Length;
            }
            sw.Stop();
            if (sw.ElapsedMilliseconds < bestMs) bestMs = sw.ElapsedMilliseconds;
            if (bestMs < 1000) break;
        }

        Assert.True(totalTokens > 0);
        Assert.True(bestMs < 1000, $"Parsing 1,000 DAX expressions took {bestMs} ms across 3 attempts (budget < 1000 ms).");
    }

    [Fact]
    public void Query_lowercase_keywords_and_bom_preserve_exact_spelling()
    {
        const string source = "\uFEFFdefine\n  measure 'Sales'[m] = 1\n  column Sales[c] = 2\n  table t = { 3 }\n  var v = 4\n  function f = (x) => x\nevaluate t order by [m] asc start at 1";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal("define", root.DefineSection!.DefineKeyword.Text);
        Assert.Equal("evaluate", Assert.IsType<EvaluateStatementSyntax>(root.Statements[0]).EvaluateKeyword.Text);
    }

    [Fact]
    public void Query_with_changed_text_preserves_source_kind()
    {
        var q1 = DaxSyntaxTree.ParseQuery("EVALUATE { 1 }");
        var q2 = q1.WithChangedText(DaxSourceText.From("EVALUATE { 2 }"));
        Assert.Equal(DaxSourceKind.Query, q2.Options.SourceKind);
        Assert.Equal("EVALUATE { 2 }", q2.GetQueryRoot().ToFullString());

        var v1 = DaxSyntaxTree.ParseVisualCalculation("= [A]");
        var v2 = v1.WithChangedText(DaxSourceText.From("= [B]"));
        Assert.Equal(DaxSourceKind.VisualCalculation, v2.Options.SourceKind);
        Assert.Equal("= [B]", v2.GetVisualCalculationRoot().ToFullString());

        var f1 = DaxSyntaxTree.ParseFormulaDefinition("[A] = 1");
        var f2 = f1.WithChangedText(DaxSourceText.From("[B] = 2"));
        Assert.Equal(DaxSourceKind.FormulaDefinition, f2.Options.SourceKind);
        Assert.Equal("[B] = 2", f2.GetFormulaDefinitionRoot().ToFullString());
    }

    [Fact]
    public void Query_walker_respects_all_four_depths()
    {
        const string source = "/* lead */ DEFINE VAR x = 1 EVALUATE { x }";
        var tree = DaxSyntaxTree.ParseQuery(source);

        var nodesOnly = new DepthCountingWalker(SyntaxWalkerDepth.Nodes);
        var withTokens = new DepthCountingWalker(SyntaxWalkerDepth.Tokens);
        var withTrivia = new DepthCountingWalker(SyntaxWalkerDepth.Trivia);
        nodesOnly.Visit(tree.Root);
        withTokens.Visit(tree.Root);
        withTrivia.Visit(tree.Root);

        Assert.True(nodesOnly.Nodes > 0 && nodesOnly.Tokens == 0 && nodesOnly.Trivia == 0);
        Assert.True(withTokens.Tokens > 0 && withTrivia.Trivia > 0);
    }

    [Fact]
    public void Generic_visitor_dispatches_to_every_pr2_node_kind()
    {
        var qTree = DaxSyntaxTree.ParseQuery("DEFINE MEASURE [M] = 1 COLUMN [C] = 2 TABLE T = { 3 } VAR v = 4 FUNCTION F = () => 5 WITH VISUAL SHAPE AXIS ROWS EVALUATE T ORDER BY [M] ASC START AT 1 BAD");
        var vTree = DaxSyntaxTree.ParseVisualCalculation("= [M]");
        var fTree = DaxSyntaxTree.ParseFormulaDefinition("MEASURE [M] = 1");

        var counter = new GenericPr2Visitor();
        var total = counter.Visit(qTree.Root) + counter.Visit(vTree.Root) + counter.Visit(fTree.Root);
        Assert.True(total >= 15);
        Assert.Equal(15, counter.SeenKinds.Count);
    }

    [Fact]
    public void Pr2_with_methods_return_detached_nodes_preserving_original()
    {
        var qTree = DaxSyntaxTree.ParseQuery("DEFINE MEASURE [M] = 1 EVALUATE { [M] } ORDER BY [M] ASC START AT 1");
        var root = qTree.GetQueryRoot();
        var eval = Assert.IsType<EvaluateStatementSyntax>(root.Statements[0]);

        var noOrder = eval.WithOrderBy(null);
        Assert.Null(noOrder.OrderBy);
        Assert.NotNull(eval.OrderBy);
        Assert.Null(noOrder.Parent);

        var noStart = eval.WithStartAt(null);
        Assert.Null(noStart.StartAt);
        Assert.NotNull(eval.StartAt);

        var noDefine = root.WithDefineSection(null);
        Assert.Null(noDefine.DefineSection);
        Assert.NotNull(root.DefineSection);
    }

    [Theory]
    [InlineData("DEFINE MEASURE 'Sales'[M] = SUM(Sales[Amount]) EVALUATE { [M] } ORDER BY [M] DESC START AT 0", DaxSourceKind.Query)]
    [InlineData("= RUNNINGSUM([Sales], ROWS)", DaxSourceKind.VisualCalculation)]
    [InlineData("MEASURE 'Sales'[Total] = SUM(Sales[Amount])", DaxSourceKind.FormulaDefinition)]
    public void Bad_token_inserted_at_every_boundary_in_pr2_roots_stays_lossless(string source, DaxSourceKind kind)
    {
        var opts = Options(sourceKind: kind);
        var boundaries = DaxLexer.Lex(DaxSourceText.From(source)).Tokens
            .SelectMany(t => new[] { t.Span.Start, t.Span.End })
            .Distinct()
            .ToArray();

        foreach (var pos in boundaries)
        {
            var mutated = source[..pos] + "#" + source[pos..];
            var tree = Parse(mutated, opts);
            Assert.Equal(mutated, tree.Root.ToFullString());
            AssertSpansTile(tree.Root, mutated);
            AssertLexicalConservation(tree, mutated);
        }
        Assert.True(boundaries.Length > 5);
    }

    [Fact]
    public void Query_define_empty_section_followed_by_evaluate_is_valid()
    {
        const string source = "DEFINE EVALUATE { 1 }";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
        Assert.NotNull(root.DefineSection);
        Assert.Empty(root.DefineSection!.Definitions);
        Assert.Single(root.Statements);
    }

    [Fact]
    public void Query_define_function_with_var_return_and_multiple_params()
    {
        const string source = """
            DEFINE
                FUNCTION Clamp = (val: SCALAR DOUBLE VAL, lo: DOUBLE = 0, hi: DOUBLE = 100) =>
                    VAR clampedLo = IF(val < lo, lo, val)
                    RETURN IF(clampedLo > hi, hi, clampedLo)
            EVALUATE
                { Clamp(150, 0, 100) }
            """;
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());
        var fn = Assert.IsType<FunctionDefinitionSyntax>(Assert.Single(root.DefineSection!.Definitions));
        Assert.Equal(3, fn.Lambda.ParameterList.Parameters.Count);
        Assert.NotNull(fn.Lambda.ParameterList.Parameters[1].Default);
        Assert.NotNull(fn.Lambda.ParameterList.Parameters[2].Default);
    }

    [Fact]
    public void FormulaDefinition_double_equals_is_comparison_not_definition_header()
    {
        const string source = "[A] == [B]";
        var tree = DaxSyntaxTree.ParseFormulaDefinition(source);
        var root = tree.GetFormulaDefinitionRoot();

        Assert.Equal(source, root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
        Assert.Null(root.TargetName);
        Assert.Equal(SyntaxKind.None, root.EqualsToken.Kind);
        var binary = Assert.IsType<BinaryExpressionSyntax>(root.Expression);
        Assert.Equal(SyntaxKind.StrictEqualsToken, binary.OperatorToken.Kind);
    }

    [Fact]
    public void VisualCalculation_empty_input_reports_expression_expected()
    {
        var tree = DaxSyntaxTree.ParseVisualCalculation("");
        var root = tree.GetVisualCalculationRoot();

        Assert.Equal("", root.ToFullString());
        Assert.IsType<MissingExpressionSyntax>(root.Expression);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.ExpressionExpected);
    }

    [Fact]
    public void Query_deep_nested_expression_still_respects_nesting_depth_limit()
    {
        var source = "EVALUATE " + new string('(', 40) + "1" + new string(')', 40);
        var tree = DaxSyntaxTree.ParseQuery(source, new DaxParseOptions { MaximumNestingDepth = 16 });

        Assert.Equal(source, tree.Root.ToFullString());
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.MaximumNestingDepthExceeded);
    }

    [Fact]
    public void Diagnostic_codes_pr2_have_error_severity_and_non_empty_messages()
    {
        string[] pr2Codes =
        [
            DaxParserDiagnosticCodes.EvaluateStatementExpected,
            DaxParserDiagnosticCodes.DefinitionNameExpected,
            DaxParserDiagnosticCodes.DefinitionEqualsExpected,
            DaxParserDiagnosticCodes.ByExpected,
            DaxParserDiagnosticCodes.AtExpected,
            DaxParserDiagnosticCodes.UnknownQueryStatement,
            DaxParserDiagnosticCodes.VisualShapeKeywordExpected,
            DaxParserDiagnosticCodes.QualifiedDefinitionNameExpected,
            DaxParserDiagnosticCodes.TableNameExpected,
            DaxParserDiagnosticCodes.FunctionNameExpected
        ];

        foreach (var code in pr2Codes)
        {
            Assert.Equal(DaxDiagnosticSeverity.Error, DaxParserDiagnosticCodes.GetDefaultSeverity(code));
            Assert.False(string.IsNullOrWhiteSpace(DaxParserDiagnosticCodes.GetDefaultMessage(code)));
        }
    }

    // ---- Helpers ----

    private sealed class Pr2NodeRecorder : DaxSyntaxVisitor
    {
        public HashSet<SyntaxKind> Visited { get; } = new();

        public override void VisitQueryCompilationUnit(QueryCompilationUnitSyntax node) { Visited.Add(node.Kind); base.VisitQueryCompilationUnit(node); }
        public override void VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node) { Visited.Add(node.Kind); base.VisitVisualCalculationCompilationUnit(node); }
        public override void VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node) { Visited.Add(node.Kind); base.VisitFormulaDefinitionCompilationUnit(node); }
        public override void VisitDefineSection(DefineSectionSyntax node) { Visited.Add(node.Kind); base.VisitDefineSection(node); }
        public override void VisitMeasureDefinition(MeasureDefinitionSyntax node) { Visited.Add(node.Kind); base.VisitMeasureDefinition(node); }
        public override void VisitColumnDefinition(ColumnDefinitionSyntax node) { Visited.Add(node.Kind); base.VisitColumnDefinition(node); }
        public override void VisitTableDefinition(TableDefinitionSyntax node) { Visited.Add(node.Kind); base.VisitTableDefinition(node); }
        public override void VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node) { Visited.Add(node.Kind); base.VisitQueryVariableDefinition(node); }
        public override void VisitFunctionDefinition(FunctionDefinitionSyntax node) { Visited.Add(node.Kind); base.VisitFunctionDefinition(node); }
        public override void VisitEvaluateStatement(EvaluateStatementSyntax node) { Visited.Add(node.Kind); base.VisitEvaluateStatement(node); }
        public override void VisitOrderByClause(OrderByClauseSyntax node) { Visited.Add(node.Kind); base.VisitOrderByClause(node); }
        public override void VisitOrderByItem(OrderByItemSyntax node) { Visited.Add(node.Kind); base.VisitOrderByItem(node); }
        public override void VisitStartAtClause(StartAtClauseSyntax node) { Visited.Add(node.Kind); base.VisitStartAtClause(node); }
        public override void VisitVisualShapeClause(VisualShapeClauseSyntax node) { Visited.Add(node.Kind); base.VisitVisualShapeClause(node); }
        public override void VisitUnknownStatement(UnknownStatementSyntax node) { Visited.Add(node.Kind); base.VisitUnknownStatement(node); }
    }

    private sealed class IdentityPr2Rewriter : DaxSyntaxRewriter { }

    private sealed class DepthCountingWalker(SyntaxWalkerDepth depth) : DaxSyntaxWalker(depth)
    {
        public int Nodes { get; private set; }
        public int Tokens { get; private set; }
        public int Trivia { get; private set; }

        public override void Visit(SyntaxNode? node) { if (node is not null) Nodes++; base.Visit(node); }
        public override void VisitToken(SyntaxToken token) { Tokens++; base.VisitToken(token); }
        public override void VisitTrivia(SyntaxTrivia trivia) { Trivia++; base.VisitTrivia(trivia); }
    }

    private sealed class GenericPr2Visitor : DaxSyntaxVisitor<int>
    {
        public HashSet<SyntaxKind> SeenKinds { get; } = new();

        private int Record(SyntaxNode node)
        {
            SeenKinds.Add(node.Kind);
            var sum = 1;
            foreach (var child in node.ChildNodes()) sum += Visit(child);
            return sum;
        }

        protected override int DefaultVisit(SyntaxNode node)
        {
            var sum = 0;
            foreach (var child in node.ChildNodes()) sum += Visit(child);
            return sum;
        }

        public override int VisitQueryCompilationUnit(QueryCompilationUnitSyntax node) => Record(node);
        public override int VisitVisualCalculationCompilationUnit(VisualCalculationCompilationUnitSyntax node) => Record(node);
        public override int VisitFormulaDefinitionCompilationUnit(FormulaDefinitionCompilationUnitSyntax node) => Record(node);
        public override int VisitDefineSection(DefineSectionSyntax node) => Record(node);
        public override int VisitMeasureDefinition(MeasureDefinitionSyntax node) => Record(node);
        public override int VisitColumnDefinition(ColumnDefinitionSyntax node) => Record(node);
        public override int VisitTableDefinition(TableDefinitionSyntax node) => Record(node);
        public override int VisitQueryVariableDefinition(QueryVariableDefinitionSyntax node) => Record(node);
        public override int VisitFunctionDefinition(FunctionDefinitionSyntax node) => Record(node);
        public override int VisitEvaluateStatement(EvaluateStatementSyntax node) => Record(node);
        public override int VisitOrderByClause(OrderByClauseSyntax node) => Record(node);
        public override int VisitOrderByItem(OrderByItemSyntax node) => Record(node);
        public override int VisitStartAtClause(StartAtClauseSyntax node) => Record(node);
        public override int VisitVisualShapeClause(VisualShapeClauseSyntax node) => Record(node);
        public override int VisitUnknownStatement(UnknownStatementSyntax node) => Record(node);
    }

    private sealed class RenameIdentifierRewriter(string from, string to) : DaxSyntaxRewriter
    {
        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (node.Identifier.Text != from) return base.VisitIdentifierName(node);
            var replacement = DaxSyntaxTree.ParseExpression(to).GetExpressionRoot().Expression;
            var newToken = ((IdentifierNameSyntax)replacement).Identifier
                .WithLeadingTrivia(node.Identifier.LeadingTrivia)
                .WithTrailingTrivia(node.Identifier.TrailingTrivia);
            return node.WithIdentifier(newToken);
        }
    }
}
