using Semanticus.Dax.Syntax;
using Xunit;
using static Semanticus.Dax.Tests.ParseHarness;

namespace Semanticus.Dax.Tests;

/// <summary>
/// Full coverage for the final query-grammar extensions: deep typed <c>WITH VISUAL SHAPE</c>
/// (<c>AXIS</c>/<c>GROUP</c>/<c>TOTAL</c>/<c>ORDER BY</c>/<c>BLANKS</c>/<c>DENSIFY</c>),
/// contextual <c>DEFINE MPARAMETER</c>, <c>DEFINE ENTITY</c>, query definition metadata
/// annotations (<c>FORMAT_STRING</c>, <c>DISPLAY_FOLDER</c>, <c>DESCRIPTION</c>, etc.),
/// binder resolution, visitor/rewriter coverage, and lossless round-trip.
/// </summary>
public sealed class CompleteQueryGrammarTests
{
    // ---- 1. Deep typed WITH VISUAL SHAPE ----

    [Fact]
    public void VisualShape_parses_typed_axes_groups_totals_order_by_blanks_and_densify()
    {
        const string source = """
            DEFINE
                VAR __DS0Core =
                    SUMMARIZECOLUMNS(
                        'Calendar'[Year],
                        'Calendar'[Month],
                        'Product'[Category],
                        "SumSales", SUM('Sales'[Amount])
                    )
            EVALUATE
                __DS0Core
            WITH VISUAL SHAPE
                AXIS 0
                    GROUP [Year], [Month]
                    TOTAL [Year]
                    ORDER BY [Year] ASC, [Month] DESC
                    BLANKS LAST
                AXIS 1
                    GROUP [Category]
                    ORDER BY [Category] ASC
                    BLANKS FIRST
                DENSIFY "IsGrandTotalRowTotal"
            ORDER BY
                [Year] ASC
            START AT
                2024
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

        var vs = eval.VisualShape!;
        Assert.Equal(SyntaxKind.VisualShapeClause, vs.Kind);
        Assert.Equal(2, vs.Axes.Count);

        var axis0 = vs.Axes[0];
        Assert.Equal(SyntaxKind.VisualAxisClause, axis0.Kind);
        Assert.Equal("0", axis0.AxisId.ToString());
        var grp0 = Assert.Single(axis0.Groups);
        Assert.Equal(SyntaxKind.VisualGroupClause, grp0.Kind);
        Assert.Equal(2, grp0.Items.Count);
        Assert.Equal("[Year]", grp0.Items[0].ToString());
        Assert.Equal("[Month]", grp0.Items[1].ToString());

        var tot0 = Assert.Single(axis0.Totals);
        Assert.Equal(SyntaxKind.VisualTotalClause, tot0.Kind);
        Assert.Single(tot0.Items);
        Assert.Equal("[Year]", tot0.Items[0].ToString());

        Assert.NotNull(axis0.OrderBy);
        Assert.Equal(2, axis0.OrderBy!.Items.Count);
        Assert.Equal("ASC", axis0.OrderBy.Items[0].DirectionToken.Text);
        Assert.Equal("DESC", axis0.OrderBy.Items[1].DirectionToken.Text);
        Assert.Equal("BLANKS", axis0.BlanksToken.Text);
        Assert.Equal("LAST", axis0.BlanksPositionToken.Text);

        var axis1 = vs.Axes[1];
        Assert.Equal("1", axis1.AxisId.ToString());
        Assert.Single(axis1.Groups);
        Assert.Empty(axis1.Totals);
        Assert.Equal("BLANKS", axis1.BlanksToken.Text);
        Assert.Equal("FIRST", axis1.BlanksPositionToken.Text);

        Assert.NotNull(vs.Densify);
        Assert.Equal(SyntaxKind.VisualDensifyClause, vs.Densify!.Kind);
        Assert.Equal("\"IsGrandTotalRowTotal\"", vs.Densify.ColumnName.ToString());
    }

    [Fact]
    public void VisualShape_top_level_and_error_recovery_stay_lossless()
    {
        const string validTopLevel = """
            WITH VISUAL SHAPE
                AXIS ROWS
                    GROUP 'Calendar'[Year], 'Calendar'[Month]
                    TOTAL 'Calendar'[Year]
                AXIS COLUMNS
                    GROUP 'Product'[Category]
                DENSIFY "IsDensified"
            EVALUATE
                SUMMARIZECOLUMNS('Calendar'[Year], 'Product'[Category], "Amt", SUM('Sales'[Amount]))
            """;

        var validTree = DaxSyntaxTree.ParseQuery(validTopLevel);
        Assert.Equal(validTopLevel, validTree.Root.ToFullString());
        AssertSpansTile(validTree.Root, validTopLevel);
        Assert.Empty(validTree.GetDiagnostics());
        Assert.Equal(2, validTree.GetQueryRoot().VisualShape!.Axes.Count);

        // Recovery cases: missing axis id, missing densify column, stray token
        foreach (var malformed in new[]
        {
            "WITH VISUAL SHAPE AXIS GROUP [Year] EVALUATE { 1 }",
            "WITH VISUAL SHAPE AXIS 0 GROUP [Year] DENSIFY EVALUATE { 1 }",
            "WITH VISUAL SHAPE ??? AXIS 0 GROUP [Year] EVALUATE { 1 }",
        })
        {
            var tree = DaxSyntaxTree.ParseQuery(malformed);
            Assert.Equal(malformed, tree.Root.ToFullString());
            AssertSpansTile(tree.Root, malformed);
            Assert.NotEmpty(tree.GetDiagnostics());
        }
    }

    [Theory]
    [InlineData("Demo.Increment")]
    [InlineData("Demo.Total")]
    [InlineData("Demo.TOTAL")]
    [InlineData("Demo.total")]
    [InlineData("Demo.Total.Increment")]
    [InlineData("Total.Increment")]
    public void Dotted_function_names_parse_the_same_in_definitions_and_calls(string name)
    {
        var source = $"DEFINE FUNCTION {name} = (x) => x + 1\nEVALUATE {{ {name}(2) }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);

        var definition = Assert.IsType<FunctionDefinitionSyntax>(Assert.Single(root.DefineSection!.Definitions));
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        var table = Assert.IsType<TableConstructorExpressionSyntax>(eval.Expression);
        var call = Assert.IsType<CallExpressionSyntax>(Assert.Single(table.Elements));
        foreach (var target in new[] { definition.Name, call.Name })
            Assert.Equal(name.Split('.'), Assert.IsType<DottedNameSyntax>(target).Segments.Select(s => s.Identifier.Text));
    }

    [Fact]
    public void Total_can_name_a_function_without_a_namespace()
    {
        const string source = "DEFINE FUNCTION Total = (x) => x + 1 EVALUATE { total(2) }";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, root.ToFullString());
        var definition = Assert.IsType<FunctionDefinitionSyntax>(Assert.Single(root.DefineSection!.Definitions));
        Assert.Equal("Total", Assert.IsType<IdentifierNameSyntax>(definition.Name).Identifier.Text);
        var call = Assert.Single(root.DescendantNodes().OfType<CallExpressionSyntax>());
        Assert.Equal("total", Assert.IsType<IdentifierNameSyntax>(call.Name).Identifier.Text);
    }

    [Theory]
    [InlineData("Total[Key]", SyntaxKind.QualifiedName)]
    [InlineData("Demo.Total(1)", SyntaxKind.CallExpression)]
    [InlineData("Total", SyntaxKind.IdentifierName)]
    [InlineData("Sales[Key]", SyntaxKind.QualifiedName)]
    public void Visual_order_by_accepts_total_expressions(string expression, SyntaxKind kind)
    {
        var source = $"EVALUATE {{1}} WITH VISUAL SHAPE AXIS 0 GROUP [X] ORDER BY {expression} ASC";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var item = Assert.Single(Assert.Single(eval.VisualShape!.Axes).OrderBy!.Items);
        Assert.Equal(kind, item.Expression.Kind);
        Assert.Equal(expression, item.Expression.ToString());
        Assert.Equal("ASC", item.DirectionToken.Text);
    }

    [Fact]
    public void Visual_densify_parses_a_final_total_expression()
    {
        const string source = "EVALUATE Total WITH VISUAL SHAPE AXIS 0 GROUP [A] DENSIFY Total[Col]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var column = eval.VisualShape!.Densify!.ColumnName;
        Assert.IsType<QualifiedNameSyntax>(column);
        Assert.Equal("Total[Col]", column.ToString());
    }

    [Theory]
    [InlineData("Total[Col]", SyntaxKind.QualifiedName)]
    [InlineData("Sales[A], Total[B]", SyntaxKind.QualifiedName)]
    [InlineData("Total(1)", SyntaxKind.CallExpression)]
    [InlineData("Total.X(1)", SyntaxKind.CallExpression)]
    [InlineData("Demo.Total(1)", SyntaxKind.CallExpression)]
    [InlineData("Demo.Total.X(1)", SyntaxKind.CallExpression)]
    public void Visual_items_distinguish_total_names_from_total_clauses(string items, SyntaxKind lastKind)
    {
        var source = $"EVALUATE {{1}} WITH VISUAL SHAPE AXIS 0 GROUP {items} TOTAL Total[IsTotal]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        var group = Assert.Single(axis.Groups);
        Assert.Equal(items, string.Join(", ", group.Items.Select(item => item.ToString())));
        Assert.Equal(lastKind, group.Items.Last().Kind);
        var total = Assert.IsType<QualifiedNameSyntax>(Assert.Single(Assert.Single(axis.Totals).Items));
        Assert.Equal("Total[IsTotal]", total.ToString());
    }

    [Theory]
    [InlineData("Total", SyntaxKind.IdentifierName)]
    [InlineData("Total + 1", SyntaxKind.BinaryExpression)]
    [InlineData("Total[Col]", SyntaxKind.QualifiedName)]
    public void Visual_group_allows_total_as_a_variable_and_return_value(string expression, SyntaxKind kind)
    {
        var source = $"EVALUATE {{ 1 }} WITH VISUAL SHAPE AXIS 0 GROUP VAR Total = 1 RETURN {expression}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        var variable = Assert.IsType<VariableExpressionSyntax>(Assert.Single(Assert.Single(axis.Groups).Items));
        Assert.Equal("Total", Assert.Single(variable.Declarations).Identifier.Text);
        Assert.Equal(kind, variable.Return.Expression.Kind);
        Assert.Equal(expression, variable.Return.Expression.ToString());
        Assert.Empty(axis.Totals);
    }

    [Theory]
    [InlineData("", "VAR a = 1 VAR b = Total VAR c = 2 RETURN a + b + c", 3)]
    [InlineData("DEFINE VAR Total = 1 ", "VAR x = Total VAR y = x RETURN y", 2)]
    public void Visual_total_initializer_does_not_split_consecutive_declarations(string prefix, string block, int count)
    {
        var source = $"{prefix}EVALUATE {{1}} WITH VISUAL SHAPE AXIS 0 GROUP {block} TOTAL [Flag]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        var variable = Assert.IsType<VariableExpressionSyntax>(Assert.Single(Assert.Single(axis.Groups).Items));
        Assert.Equal(count, variable.Declarations.Count);
        var initializer = Assert.IsType<IdentifierNameSyntax>(variable.Declarations[^2].Initializer);
        Assert.Equal("Total", initializer.Identifier.Text);
        Assert.Equal("[Flag]", Assert.Single(Assert.Single(axis.Totals).Items).ToString());
    }

    [Theory]
    [InlineData("[X], Total, [Y]", "TOTAL [Flag]", SyntaxKind.IdentifierName)]
    [InlineData("Total + 1", "TOTAL [Flag]", SyntaxKind.BinaryExpression)]
    [InlineData("Total", "ORDER BY [X]", SyntaxKind.IdentifierName)]
    [InlineData("Total", "TOTAL [Flag]", SyntaxKind.IdentifierName)]
    [InlineData("Total", "TOTAL Total[Flag]", SyntaxKind.IdentifierName)]
    [InlineData("Total", "BLANKS LAST", SyntaxKind.IdentifierName)]
    public void Visual_group_keeps_bare_total_in_the_item_list(string items, string following, SyntaxKind kind)
    {
        var source = $"DEFINE VAR Total = 1 EVALUATE {{1}} WITH VISUAL SHAPE AXIS 0 GROUP {items} {following}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        var group = Assert.Single(axis.Groups);
        Assert.Equal(items.Split(", "), group.Items.Select(item => item.ToString()));
        Assert.Equal(kind, Assert.Single(group.Items, item => item.Kind != SyntaxKind.BracketedName).Kind);
        if (following.StartsWith("TOTAL ", StringComparison.Ordinal))
            Assert.Equal(following["TOTAL ".Length..], Assert.Single(Assert.Single(axis.Totals).Items).ToString());
        else
            Assert.Empty(axis.Totals);
    }

    [Theory]
    [InlineData("'Sales'[Flag]", SyntaxKind.QualifiedName)]
    [InlineData("Sales[Flag]", SyntaxKind.QualifiedName)]
    [InlineData("Total[Flag]", SyntaxKind.QualifiedName)]
    [InlineData("VAR y = 2 RETURN y", SyntaxKind.VariableExpression)]
    public void Missing_return_preserves_the_visual_total_and_order_by(string item, SyntaxKind kind)
    {
        var source = $"EVALUATE {{1}} WITH VISUAL SHAPE AXIS 0 GROUP VAR x = 1 TOTAL {item} ORDER BY [X]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Equal(DaxParserDiagnosticCodes.ReturnExpected, Assert.Single(tree.GetDiagnostics()).Code);
        Assert.Equal(source, tree.Root.ToFullString());
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        var total = Assert.Single(Assert.Single(axis.Totals).Items);
        Assert.Equal(kind, total.Kind);
        Assert.Equal(item, total.ToString());
        Assert.Equal("[X]", Assert.Single(axis.OrderBy!.Items).Expression.ToString());
    }

    [Fact]
    public void Missing_group_item_does_not_consume_the_visual_total_clause()
    {
        const string source = "EVALUATE { 1 } WITH VISUAL SHAPE AXIS 0 GROUP TOTAL [Flag]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        Assert.Equal(SyntaxKind.MissingExpression, Assert.Single(Assert.Single(axis.Groups).Items).Kind);
        Assert.Equal("[Flag]", Assert.Single(Assert.Single(axis.Totals).Items).ToString());
        Assert.Equal(DaxParserDiagnosticCodes.ExpressionExpected, Assert.Single(tree.GetDiagnostics()).Code);
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Fact]
    public void Missing_dotted_segment_does_not_consume_the_visual_total_clause()
    {
        const string source = "EVALUATE { 1 } WITH VISUAL SHAPE AXIS 0 GROUP Demo. TOTAL [Flag]";
        var tree = DaxSyntaxTree.ParseQuery(source);
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(tree.GetQueryRoot().Statements));
        var axis = Assert.Single(eval.VisualShape!.Axes);
        Assert.Equal("[Flag]", Assert.Single(Assert.Single(axis.Totals).Items).ToString());
        Assert.Equal(1, CountOf(tree, DaxParserDiagnosticCodes.EmptyDottedSegment));
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Theory]
    [InlineData("LocalValue")]
    [InlineData("Total")]
    [InlineData("TOTAL")]
    [InlineData("total")]
    public void Variable_names_and_references_parse_in_queries_and_udf_bodies(string name)
    {
        var source = $"DEFINE VAR {name} = 2 EVALUATE {{ {name} }}";
        var query = DaxSyntaxTree.ParseQuery(source);
        var root = query.GetQueryRoot();
        Assert.Empty(query.GetDiagnostics());
        Assert.Equal(source, root.ToFullString());
        var definition = Assert.IsType<QueryVariableDefinitionSyntax>(Assert.Single(root.DefineSection!.Definitions));
        Assert.Equal(name, definition.Identifier.Text);
        var eval = Assert.IsType<EvaluateStatementSyntax>(Assert.Single(root.Statements));
        var table = Assert.IsType<TableConstructorExpressionSyntax>(eval.Expression);
        Assert.Equal(name, Assert.IsType<IdentifierNameSyntax>(Assert.Single(table.Elements)).Identifier.Text);

        var body = $"(x) => VAR {name} = x RETURN {name} + 1";
        var udf = DaxSyntaxTree.ParseUdfBody(body);
        Assert.Empty(udf.GetDiagnostics());
        Assert.Equal(body, udf.Root.ToFullString());
        var variable = Assert.IsType<VariableExpressionSyntax>(Lambda(udf).Body);
        Assert.Equal(name, Assert.Single(variable.Declarations).Identifier.Text);
        var sum = Assert.IsType<BinaryExpressionSyntax>(variable.Return.Expression);
        Assert.Equal(name, Assert.IsType<IdentifierNameSyntax>(sum.Left).Identifier.Text);
    }

    [Theory]
    [InlineData("Total", SyntaxKind.TotalKeyword)]
    [InlineData("Group", SyntaxKind.GroupKeyword)]
    public void External_parameter_references_accept_visual_keywords_after_at(string name, SyntaxKind kind)
    {
        var source = $"EVALUATE {{ @{name} }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var reference = Assert.Single(tree.Root.DescendantNodes().OfType<PrefixUnaryExpressionSyntax>());
        Assert.Equal(SyntaxKind.AtToken, reference.OperatorToken.Kind);
        Assert.Equal(kind, Assert.IsType<IdentifierNameSyntax>(reference.Operand).Identifier.Kind);
    }

    [Theory]
    [InlineData("@ Group")]
    [InlineData("@ Total")]
    public void Separated_at_sign_does_not_turn_a_keyword_into_an_external_parameter(string text)
    {
        var source = $"EVALUATE {{ {text} }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.NotEmpty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Theory]
    [InlineData("TABLE Total = { 2 }", SyntaxKind.TableDefinition)]
    [InlineData("MPARAMETER Total = 2", SyntaxKind.MParameterDefinition)]
    [InlineData("MEASURE Total[Foo] = 3", SyntaxKind.MeasureDefinition)]
    [InlineData("COLUMN Total[Foo] = 3", SyntaxKind.ColumnDefinition)]
    public void Total_can_name_a_query_table_or_parameter_and_qualify_definition_targets(string definition, SyntaxKind kind)
    {
        var source = $"DEFINE {definition} EVALUATE {{ 1 }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
        var target = Assert.Single(tree.GetQueryRoot().DefineSection!.Definitions);
        Assert.Equal(kind, target.Kind);
        Assert.Equal("Total", Assert.Single(target.DescendantNodes().OfType<IdentifierNameSyntax>()).Identifier.Text);
    }

    [Theory]
    [InlineData("MEASURE")]
    [InlineData("COLUMN")]
    public void Total_as_a_definition_qualifier_still_needs_a_bracketed_name(string keyword)
    {
        var source = $"DEFINE {keyword} Total = 3 EVALUATE {{ 1 }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.NotEmpty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Theory]
    [InlineData("Group")]
    [InlineData("GROUP")]
    [InlineData("group")]
    public void Group_is_not_a_dotted_function_segment(string name)
    {
        var source = $"DEFINE FUNCTION Demo.{name} = (x) => x + 1\nEVALUATE {{ Demo.{name}(2) }}";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Equal(2, CountOf(tree, DaxParserDiagnosticCodes.EmptyDottedSegment));
        Assert.Equal(source, tree.Root.ToFullString());
    }

    // ---- 2. DEFINE MPARAMETER ----

    [Fact]
    public void Define_MParameter_parses_literals_and_lists_and_resolves_at_and_bare_refs()
    {
        const string source = """
            DEFINE
                MPARAMETER YearParam = 2025
                MPARAMETER 'SelectedRegions' = { "North", "South" }
                mparameter MinAmount = 100 + 50
            EVALUATE
                FILTER(
                    'Sales',
                    'Sales'[Amount] >= @MinAmount && RELATED('Customer'[Region]) IN SelectedRegions && RELATED('Calendar'[Year]) = @YearParam
                )
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());

        Assert.Equal(3, root.DefineSection!.Definitions.Count);
        var p0 = Assert.IsType<MParameterDefinitionSyntax>(root.DefineSection.Definitions[0]);
        var p1 = Assert.IsType<MParameterDefinitionSyntax>(root.DefineSection.Definitions[1]);
        var p2 = Assert.IsType<MParameterDefinitionSyntax>(root.DefineSection.Definitions[2]);

        Assert.Equal(SyntaxKind.MParameterDefinition, p0.Kind);
        Assert.Equal("YearParam", p0.Name.ToString());
        Assert.Equal("'SelectedRegions'", p1.Name.ToString());
        Assert.IsType<TableConstructorExpressionSyntax>(p1.Expression);
        Assert.Equal("mparameter", p2.MParameterKeyword.Text);
    }

    // ---- 3. DEFINE ENTITY ----

    [Fact]
    public void Total_is_not_an_entity_target()
    {
        const string source = "DEFINE ENTITY Total = { 1 } EVALUATE { 1 }";
        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Contains(tree.GetDiagnostics(), d => d.Code == DaxParserDiagnosticCodes.DefinitionNameExpected);
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Fact]
    public void Define_Entity_parses_property_blocks_and_expressions_and_binds_cleanly()
    {
        const string source = """
            DEFINE
                ENTITY 'DynamicSales' = {
                    Source = "Sales",
                    DefaultAmount = 100
                }
                ENTITY FilteredSales = FILTER('Sales', 'Sales'[Amount] > 0)
            EVALUATE
                FilteredSales
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());

        Assert.Equal(2, root.DefineSection!.Definitions.Count);
        var e0 = Assert.IsType<EntityDefinitionSyntax>(root.DefineSection.Definitions[0]);
        var e1 = Assert.IsType<EntityDefinitionSyntax>(root.DefineSection.Definitions[1]);

        Assert.Equal(SyntaxKind.EntityDefinition, e0.Kind);
        Assert.Equal("'DynamicSales'", e0.Name.ToString());
        Assert.IsType<TableConstructorExpressionSyntax>(e0.Expression);
        Assert.Equal("FilteredSales", e1.Name.ToString());
        Assert.IsType<CallExpressionSyntax>(e1.Expression);
    }

    // ---- 4. Query definition metadata annotations ----

    [Fact]
    public void Define_annotations_parse_and_bind_on_measure_column_table_and_function()
    {
        const string source = """
            DEFINE
                MEASURE 'Sales'[Rev] = SUM('Sales'[Amount])
                    FORMAT_STRING = "$#,0.00"
                    DISPLAY_FOLDER = "Finance\Revenue"
                    DESCRIPTION = "Total revenue"
                    VISIBLE = TRUE()
                    DETAIL_ROWS_DEFINITION = TOPN(10, 'Sales')
                    KPI_STATUS_EXPRESSION = IF([Rev] > 100, 1, -1)
                    KPI_TREND_EXPRESSION = 1
                    KPI_TARGET_EXPRESSION = 1000
                    KPI_TARGET_FORMAT_STRING = "$#,0"
                COLUMN 'Sales'[UnitCost] = 'Sales'[Amount] * 0.5
                    FORMAT_STRING = "$#,0.00"
                    DESCRIPTION = "Estimated unit cost"
                TABLE TopSales = TOPN(5, 'Sales')
                    DESCRIPTION = "Top five sales rows"
                FUNCTION DoubleIt = (x : DOUBLE) => x * 2
                    DESCRIPTION = "Doubles a value"
            EVALUATE
                { [Rev], DoubleIt(10) }
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        var root = tree.GetQueryRoot();

        Assert.Equal(source, root.ToFullString());
        AssertSpansTile(root, source);
        Assert.Empty(tree.GetDiagnostics());

        var defs = root.DefineSection!.Definitions;
        Assert.Equal(4, defs.Count);

        var meas = Assert.IsType<MeasureDefinitionSyntax>(defs[0]);
        Assert.Equal(9, meas.Annotations.Count);
        Assert.Equal(SyntaxKind.DefinitionAnnotation, meas.Annotations[0].Kind);
        Assert.Equal("FORMAT_STRING", meas.Annotations[0].NameToken.Text);
        Assert.Equal("\"$#,0.00\"", meas.Annotations[0].Value.ToString());
        Assert.Equal("KPI_TARGET_FORMAT_STRING", meas.Annotations[8].NameToken.Text);

        var col = Assert.IsType<ColumnDefinitionSyntax>(defs[1]);
        Assert.Equal(2, col.Annotations.Count);

        var tbl = Assert.IsType<TableDefinitionSyntax>(defs[2]);
        Assert.Single(tbl.Annotations);

        var fn = Assert.IsType<FunctionDefinitionSyntax>(defs[3]);
        Assert.Single(fn.Annotations);
    }

    // ---- 5. Contextual keywords stay valid as ordinary identifiers ----

    [Fact]
    public void Contextual_keywords_remain_valid_identifiers_in_expressions()
    {
        const string expr = "VAR MPARAMETER = 10 VAR ENTITY = 20 VAR FORMAT_STRING = 30 VAR BLANKS = 40 RETURN MPARAMETER + ENTITY + FORMAT_STRING + BLANKS";
        var tree = DaxSyntaxTree.ParseExpression(expr);

        Assert.Equal(expr, tree.Root.ToFullString());
        Assert.Empty(tree.GetDiagnostics());
    }

    // ---- 6. Visitor, generic visitor, and rewriter round-trip on all 7 new syntax kinds ----

    [Fact]
    public void Visitors_and_rewriter_cover_every_new_query_and_visual_shape_kind()
    {
        const string source = """
            DEFINE
                MEASURE 'Sales'[M] = SUM('Sales'[Amount])
                    FORMAT_STRING = "$#,0.00"
                MPARAMETER P = 2025
                ENTITY E = { 1, 2 }
            EVALUATE
                E
            WITH VISUAL SHAPE
                AXIS 0
                    GROUP [Year]
                    TOTAL [Year]
                    ORDER BY [Year] ASC
                    BLANKS LAST
                DENSIFY "IsGrandTotalRowTotal"
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());

        var voidVisitor = new NewKindsVisitor();
        voidVisitor.Visit(tree.Root);

        var expectedKinds = new[]
        {
            SyntaxKind.MParameterDefinition,
            SyntaxKind.EntityDefinition,
            SyntaxKind.DefinitionAnnotation,
            SyntaxKind.VisualShapeClause,
            SyntaxKind.VisualAxisClause,
            SyntaxKind.VisualGroupClause,
            SyntaxKind.VisualTotalClause,
            SyntaxKind.VisualDensifyClause,
        };
        foreach (var kind in expectedKinds)
            Assert.Contains(kind, voidVisitor.Seen);

        var genericVisitor = new GenericNewKindsVisitor();
        var visitedCount = genericVisitor.Visit(tree.Root);
        Assert.True(visitedCount >= expectedKinds.Length);
        foreach (var kind in expectedKinds)
            Assert.Contains(kind, genericVisitor.Seen);

        // Identity rewriter returns the exact same root instance
        var identity = new IdentityRewriter();
        var same = identity.Visit(tree.Root);
        Assert.Same(tree.Root, same);

        // Mutating rewriter preserves siblings and round-trips cleanly
        var mutator = new RenameFormatAnnotationRewriter("$#,0.00", "0.0%");
        var rewritten = mutator.Visit(tree.Root)!;
        Assert.Contains("FORMAT_STRING = \"0.0%\"", rewritten.ToFullString());
        Assert.Contains("MPARAMETER P = 2025", rewritten.ToFullString());
        Assert.Contains("DENSIFY \"IsGrandTotalRowTotal\"", rewritten.ToFullString());
    }

    // ---- Helpers ----

    private sealed class NewKindsVisitor : DaxSyntaxVisitor
    {
        public HashSet<SyntaxKind> Seen { get; } = new();

        public override void VisitMParameterDefinition(MParameterDefinitionSyntax node) { Seen.Add(node.Kind); base.VisitMParameterDefinition(node); }
        public override void VisitEntityDefinition(EntityDefinitionSyntax node) { Seen.Add(node.Kind); base.VisitEntityDefinition(node); }
        public override void VisitDefinitionAnnotation(DefinitionAnnotationSyntax node) { Seen.Add(node.Kind); base.VisitDefinitionAnnotation(node); }
        public override void VisitVisualShapeClause(VisualShapeClauseSyntax node) { Seen.Add(node.Kind); base.VisitVisualShapeClause(node); }
        public override void VisitVisualAxisClause(VisualAxisClauseSyntax node) { Seen.Add(node.Kind); base.VisitVisualAxisClause(node); }
        public override void VisitVisualGroupClause(VisualGroupClauseSyntax node) { Seen.Add(node.Kind); base.VisitVisualGroupClause(node); }
        public override void VisitVisualTotalClause(VisualTotalClauseSyntax node) { Seen.Add(node.Kind); base.VisitVisualTotalClause(node); }
        public override void VisitVisualDensifyClause(VisualDensifyClauseSyntax node) { Seen.Add(node.Kind); base.VisitVisualDensifyClause(node); }
    }

    private sealed class GenericNewKindsVisitor : DaxSyntaxVisitor<int>
    {
        public HashSet<SyntaxKind> Seen { get; } = new();

        protected override int DefaultVisit(SyntaxNode node)
        {
            var sum = 0;
            foreach (var child in node.ChildNodes()) sum += Visit(child);
            return sum;
        }

        private int Record(SyntaxNode node)
        {
            Seen.Add(node.Kind);
            return 1 + DefaultVisit(node);
        }

        public override int VisitMParameterDefinition(MParameterDefinitionSyntax node) => Record(node);
        public override int VisitEntityDefinition(EntityDefinitionSyntax node) => Record(node);
        public override int VisitDefinitionAnnotation(DefinitionAnnotationSyntax node) => Record(node);
        public override int VisitVisualShapeClause(VisualShapeClauseSyntax node) => Record(node);
        public override int VisitVisualAxisClause(VisualAxisClauseSyntax node) => Record(node);
        public override int VisitVisualGroupClause(VisualGroupClauseSyntax node) => Record(node);
        public override int VisitVisualTotalClause(VisualTotalClauseSyntax node) => Record(node);
        public override int VisitVisualDensifyClause(VisualDensifyClauseSyntax node) => Record(node);
    }

    private sealed class IdentityRewriter : DaxSyntaxRewriter { }

    private sealed class RenameFormatAnnotationRewriter(string fromLiteral, string toLiteral) : DaxSyntaxRewriter
    {
        public override SyntaxNode? VisitLiteralExpression(LiteralExpressionSyntax node)
        {
            if (node.Token.Kind == SyntaxKind.StringLiteralToken && node.Token.ValueText == fromLiteral)
            {
                var replacement = (LiteralExpressionSyntax)DaxSyntaxTree.ParseExpression($"\"{toLiteral}\"").GetExpressionRoot().Expression;
                var tok = replacement.Token
                    .WithLeadingTrivia(node.Token.LeadingTrivia)
                    .WithTrailingTrivia(node.Token.TrailingTrivia);
                return node.WithToken(tok);
            }
            return base.VisitLiteralExpression(node);
        }
    }
}
