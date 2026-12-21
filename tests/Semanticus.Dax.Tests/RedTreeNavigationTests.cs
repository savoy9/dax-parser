using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;
using Xunit;

namespace Semanticus.Dax.Tests;

public sealed class RedTreeNavigationTests
{
    [Fact]
    public void Ancestors_and_AncestorsAndSelf_walk_bottom_up_to_root()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)";
        var tree = DaxSyntaxTree.ParseExpression(source);
        var amount = tree.Root.DescendantNodes().OfType<BracketedNameSyntax>().First(b => b.Identifier.ValueText == "Amount");

        var ancestors = amount.Ancestors().ToArray();
        var ancestorsAndSelf = amount.AncestorsAndSelf().ToArray();

        Assert.Equal(ancestors.Length + 1, ancestorsAndSelf.Length);
        Assert.Same(amount, ancestorsAndSelf[0]);
        Assert.Same(tree.Root, ancestors[^1]);
        Assert.IsType<QualifiedNameSyntax>(ancestors[0]);
        Assert.Empty(tree.Root.Ancestors());
        Assert.Single(tree.Root.AncestorsAndSelf(), tree.Root);
    }

    [Fact]
    public void FirstAncestorOrSelf_finds_nearest_matching_node_or_null()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), FILTER('Sales', 'Sales'[Qty] > 0))";
        var tree = DaxSyntaxTree.ParseExpression(source);
        var qty = tree.Root.DescendantNodes().OfType<BracketedNameSyntax>().First(b => b.Identifier.ValueText == "Qty");

        var self = qty.FirstAncestorOrSelf<BracketedNameSyntax>();
        var innerCall = qty.FirstAncestorOrSelf<CallExpressionSyntax>();
        var outerCalculate = qty.FirstAncestorOrSelf<CallExpressionSyntax>(c => c.Name.ToString().Equals("CALCULATE", StringComparison.OrdinalIgnoreCase));
        var missingVar = qty.FirstAncestorOrSelf<VariableExpressionSyntax>();

        Assert.Same(qty, self);
        Assert.NotNull(innerCall);
        Assert.Equal("FILTER", innerCall!.Name.ToString());
        Assert.NotNull(outerCalculate);
        Assert.Equal("CALCULATE", outerCalculate!.Name.ToString());
        Assert.Null(missingVar);
    }

    [Theory]
    [InlineData("SUM('Sales'[Amount]) + 1", DaxSourceKind.Expression)]
    [InlineData("VAR x = 10 RETURN DIVIDE(x, 2, 0)", DaxSourceKind.Expression)]
    [InlineData("(x : INT64 VAL = 1) => x * 2", DaxSourceKind.UdfBody)]
    [InlineData("DEFINE MEASURE 'Sales'[M] = SUM('Sales'[Amount]) EVALUATE { [M] } ORDER BY [Value] ASC", DaxSourceKind.Query)]
    public void FindToken_covers_every_character_offset_and_eof(string source, DaxSourceKind kind)
    {
        var tree = DaxSyntaxTree.Parse(DaxSourceText.From(source), new DaxParseOptions { SourceKind = kind });

        for (var pos = 0; pos < source.Length; pos++)
        {
            var token = tree.Root.FindToken(pos);
            Assert.NotEqual(SyntaxKind.None, token.Kind);
            Assert.True(token.FullSpan.Contains(pos), $"FindToken({pos}) returned {token.Kind} with FullSpan {token.FullSpan}.");
        }

        var eof = tree.Root.FindToken(source.Length);
        Assert.Equal(SyntaxKind.EndOfFileToken, eof.Kind);
        Assert.Equal(new TextSpan(source.Length, 0), eof.Span);

        Assert.Throws<ArgumentOutOfRangeException>(() => tree.Root.FindToken(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.Root.FindToken(source.Length + 1));
    }

    [Fact]
    public void FindToken_descends_into_structured_trivia_only_when_requested()
    {
        const string source = "SUM('Sales'[Amount]) ) stray";
        var tree = DaxSyntaxTree.ParseExpression(source);
        var strayOffset = source.IndexOf("stray", StringComparison.Ordinal);

        var surfaceToken = tree.Root.FindToken(strayOffset, findInsideTrivia: false);
        var triviaToken = tree.Root.FindToken(strayOffset, findInsideTrivia: true);

        Assert.Equal(SyntaxKind.EndOfFileToken, surfaceToken.Kind);
        Assert.Equal(SyntaxKind.IdentifierToken, triviaToken.Kind);
        Assert.Equal("stray", triviaToken.Text);
        Assert.IsType<SkippedTokensSyntax>(triviaToken.Parent);
    }

    [Fact]
    public void FindToken_handles_empty_source()
    {
        var tree = DaxSyntaxTree.ParseExpression(string.Empty);
        var token = tree.Root.FindToken(0);

        Assert.Equal(SyntaxKind.EndOfFileToken, token.Kind);
        Assert.Equal(new TextSpan(0, 0), token.Span);
    }

    [Fact]
    public void FindNode_resolves_cursor_and_span_and_respects_tie_and_subtree_bounds()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)";
        var tree = DaxSyntaxTree.ParseExpression(source);

        var amountStart = source.IndexOf("[Amount]", StringComparison.Ordinal);
        var amountNode = tree.Root.FindNode(new TextSpan(amountStart + 1, 0), getInnermostNodeForTie: true);
        Assert.IsType<BracketedNameSyntax>(amountNode);
        Assert.Equal("Amount", ((BracketedNameSyntax)amountNode).Identifier.ValueText);

        var qualifiedStart = source.IndexOf("'Sales'[Amount]", StringComparison.Ordinal);
        var qualifiedSpan = new TextSpan(qualifiedStart, "'Sales'[Amount]".Length);
        var innerTie = tree.Root.FindNode(qualifiedSpan, getInnermostNodeForTie: true);
        var outerTie = tree.Root.FindNode(qualifiedSpan, getInnermostNodeForTie: false);
        Assert.IsType<QualifiedNameSyntax>(innerTie);
        Assert.IsType<ArgumentSyntax>(outerTie);

        // Subtree-scoped FindNode never climbs past the starting node.
        var sumCall = tree.Root.DescendantNodes().OfType<CallExpressionSyntax>().First(c => c.Name.ToString() == "SUM");
        var bounded = sumCall.FindNode(sumCall.FullSpan, getInnermostNodeForTie: false);
        Assert.Same(sumCall, bounded);

        // Out-of-bounds span throws ArgumentOutOfRangeException.
        Assert.Throws<ArgumentOutOfRangeException>(() => sumCall.FindNode(new TextSpan(0, 3)));
    }

    [Fact]
    public void Red_node_identity_is_cached_across_properties_lists_and_walks()
    {
        const string source = "CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)";
        var tree = DaxSyntaxTree.ParseExpression(source);
        var root = tree.GetExpressionRoot();
        var calc = (CallExpressionSyntax)root.Expression;

        // Direct slot identity across property, ChildNodes, ChildNodesAndTokens, and DescendantNodes.
        Assert.Same(calc, root.ChildNodes().Single());
        Assert.Same(calc, root.ChildNodesAndTokens().First(c => c.IsNode).AsNode());
        Assert.Same(calc, root.DescendantNodes().First());

        // Multi-element SeparatedSyntaxList caching identity.
        var arg0 = calc.ArgumentList.Arguments[0];
        var arg1 = calc.ArgumentList.Arguments[1];
        Assert.Same(arg0, calc.ArgumentList.Arguments[0]);
        Assert.Same(arg1, calc.ArgumentList.Arguments[1]);
        Assert.Same(arg0, calc.ArgumentList.ChildNodes().First());
        Assert.Same(arg1, calc.ArgumentList.ChildNodes().Last());

        // Single-element SeparatedSyntaxList caching identity (SUM('Sales'[Amount])).
        var sumCall = (CallExpressionSyntax)((ArgumentSyntax)arg0).Expression;
        var singleArg = sumCall.ArgumentList.Arguments[0];
        Assert.Same(singleArg, sumCall.ArgumentList.Arguments[0]);
        Assert.Same(singleArg, sumCall.ArgumentList.ChildNodes().Single());
    }

    [Fact]
    public void Inline_two_child_nodes_preserve_identity_across_all_access_paths()
    {
        // Shared green singleton on both sides of 1 + 1, accessing Right before Left.
        var addTree = DaxSyntaxTree.ParseExpression("1 + 1");
        var add = (BinaryExpressionSyntax)addTree.GetExpressionRoot().Expression;
        var right = add.Right;
        var left = add.Left;
        Assert.NotSame(left, right);
        Assert.Equal(0, left.Position);
        Assert.Equal(4, right.Position);
        Assert.Same(left, add.ChildNodes().First());
        Assert.Same(right, add.ChildNodes().Last());
        Assert.Same(left, add.GetFirstToken().Parent);
        Assert.Same(right, add.GetLastToken().Parent);
        Assert.Same(left, addTree.Root.FindToken(0).Parent);
        Assert.Same(right, addTree.Root.FindToken(4).Parent);

        // VariableExpressionSyntax with 1 VAR and 2 VARs, QualifiedNameSyntax, MembershipExpressionSyntax, CallExpressionSyntax.
        const string varSource = """
            VAR a = 'Sales'[Amount]
            VAR b = 'Date'[Year] IN { 2025, 2026 }
            RETURN CALCULATE(a, b)
            """;
        var varTree = DaxSyntaxTree.ParseExpression(varSource);
        var varExpr = (VariableExpressionSyntax)varTree.GetExpressionRoot().Expression;
        var ret = varExpr.Return;
        var decl0 = varExpr.Declarations[0];
        var decl1 = varExpr.Declarations[1];
        Assert.Same(ret, varExpr.Return);
        Assert.Same(decl0, varExpr.Declarations[0]);
        Assert.Same(decl1, varExpr.Declarations[1]);
        var varChildren = varExpr.ChildNodes().ToList();
        Assert.Equal(3, varChildren.Count);
        Assert.Same(decl0, varChildren[0]);
        Assert.Same(decl1, varChildren[1]);
        Assert.Same(ret, varChildren[2]);

        var qual = (QualifiedNameSyntax)decl0.Initializer;
        Assert.Same(qual.Qualifier, qual.ChildNodes().First());
        Assert.Same(qual.Name, qual.ChildNodes().Last());

        var membership = (MembershipExpressionSyntax)decl1.Initializer;
        Assert.Same(membership.Left, membership.ChildNodes().First());
        Assert.Same(membership.Right, membership.ChildNodes().Last());

        // Single-VAR VariableExpressionSyntax caches the single declaration inline with Return in its own slot.
        var singleVarTree = DaxSyntaxTree.ParseExpression("VAR x = 1 RETURN x");
        var singleVar = (VariableExpressionSyntax)singleVarTree.GetExpressionRoot().Expression;
        var singleDecl = singleVar.Declarations[0];
        var singleRet = singleVar.Return;
        Assert.Same(singleDecl, singleVar.ChildNodes().First());
        Assert.Same(singleRet, singleVar.ChildNodes().Last());

        // LambdaExpressionSyntax caches ParameterList and Body inline.
        var udfTree = DaxSyntaxTree.ParseUdfBody("(x : INT64, y : INT64) => x + y");
        var lambda = udfTree.GetUdfBodyRoot().Lambda;
        Assert.Same(lambda.ParameterList, lambda.ChildNodes().First());
        Assert.Same(lambda.Body, lambda.ChildNodes().Last());
    }

    [Fact]
    public void Inline_single_child_and_list_nodes_handle_zero_width_missing_children()
    {
        var missingAdd = DaxSyntaxTree.ParseExpression("1 + ");
        var bin = (BinaryExpressionSyntax)missingAdd.GetExpressionRoot().Expression;
        Assert.IsType<MissingExpressionSyntax>(bin.Right);
        Assert.Same(bin.Left, bin.ChildNodes().First());
        Assert.Same(bin.Right, bin.ChildNodes().Last());

        var missingParen = DaxSyntaxTree.ParseExpression("()");
        var paren = (ParenthesizedExpressionSyntax)missingParen.GetExpressionRoot().Expression;
        Assert.IsType<MissingExpressionSyntax>(paren.Expression);
        Assert.Same(paren.Expression, paren.ChildNodes().Single());

        var omittedArgs = DaxSyntaxTree.ParseExpression("F(, , )");
        var call = (CallExpressionSyntax)omittedArgs.GetExpressionRoot().Expression;
        var args = call.ArgumentList.Arguments;
        Assert.Equal(3, args.Count);
        var childArgs = call.ArgumentList.ChildNodes().ToList();
        for (var i = 0; i < 3; i++)
            Assert.Same(args[i], childArgs[i]);
    }

    [Fact]
    public void Inline_red_cache_is_thread_safe_under_concurrent_materialization()
    {
        const string source = """
            VAR x = CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)
            VAR y = (x + 1) * (-2)
            RETURN DIVIDE(x, y, 0)
            """;

        for (var round = 0; round < 10; round++)
        {
            var tree = DaxSyntaxTree.ParseExpression(source);
            var root = tree.GetExpressionRoot();
            var snapshots = new SyntaxNode[16][];

            Parallel.For(0, snapshots.Length, i =>
            {
                // Alternate traversal directions and access paths across threads.
                snapshots[i] = (i & 1) == 0
                    ? root.DescendantNodes().ToArray()
                    : root.DescendantNodes().Reverse().Reverse().ToArray();
            });

            var baseline = snapshots[0];
            for (var i = 1; i < snapshots.Length; i++)
            {
                Assert.Equal(baseline.Length, snapshots[i].Length);
                for (var j = 0; j < baseline.Length; j++)
                    Assert.Same(baseline[j], snapshots[i][j]);
            }
        }
    }

    [Fact]
    public void Red_node_identity_is_consistent_across_all_syntax_node_kinds()
    {
        var trees = new[]
        {
            DaxSyntaxTree.ParseExpression("VAR a = (1 + -2) RETURN CALCULATE(MyTeam.Fn('Sales'[Amount]), 'Date'[Year] IN { (1, 2), (3, 4) })"),
            DaxSyntaxTree.ParseQuery("""
                DEFINE
                    VAR Base = 10
                    MEASURE 'Sales'[Total] = SUM('Sales'[Amount])
                        FORMAT_STRING = "$#,0"
                    FUNCTION Demo.Add = (x : INT64 VAL = 1) => x + Base
                WITH VISUAL SHAPE
                    AXIS ROWS
                        GROUP 'Date'[Year]
                        TOTAL 'Date'[Year]
                        ORDER BY 'Date'[Year] ASC
                    DENSIFY "IsTotal"
                EVALUATE
                    SUMMARIZECOLUMNS('Date'[Year], "T", [Total])
                ORDER BY 'Date'[Year] DESC
                START AT 2025
                """),
            DaxSyntaxTree.ParseVisualCalculation("= RUNNINGSUM([Sales])"),
            DaxSyntaxTree.ParseUdfBody("(a : DECIMAL, b : DECIMAL = 0) => a + b"),
            DaxSyntaxTree.ParseFormulaDefinition("MEASURE 'Sales'[M] = 1 + 2")
        };

        foreach (var tree in trees)
        {
            foreach (var node in tree.Root.DescendantNodes().Prepend(tree.Root))
            {
                var viaChildNodes = node.ChildNodes().ToList();
                var viaChildNodesAndTokens = node.ChildNodesAndTokens()
                    .Where(c => c.IsNode)
                    .Select(c => c.AsNode()!)
                    .ToList();

                Assert.Equal(viaChildNodes.Count, viaChildNodesAndTokens.Count);
                for (var i = 0; i < viaChildNodes.Count; i++)
                    Assert.Same(viaChildNodes[i], viaChildNodesAndTokens[i]);
            }
        }
    }

    [Fact]
    public void Compact_separated_list_cache_and_zero_alloc_first_last_token_preserve_identity()
    {
        // Multi-argument separated list (4 items, 7 green slots) and trailing-comma single-item list.
        var tree = DaxSyntaxTree.ParseExpression("SWITCH(TRUE(), [A], 1, [B])");
        var call = (CallExpressionSyntax)tree.GetExpressionRoot().Expression;
        var args = call.ArgumentList.Arguments;
        Assert.Equal(4, args.Count);

        var firstArg = args[0];
        var lastArg = args[3];
        Assert.Same(firstArg, call.ArgumentList.ChildNodes().First());
        Assert.Same(lastArg, call.ArgumentList.ChildNodes().Last());

        // Zero-allocation GetFirstToken / GetLastToken preserve cached red parents through lists.
        Assert.Same(call.Name, call.GetFirstToken().Parent);
        Assert.Same(call.ArgumentList, call.GetLastToken().Parent);
        Assert.Same(((ArgumentSyntax)lastArg).Expression, lastArg.GetLastToken().Parent);

        // Trailing-comma argument list F(1,) parses as [ArgumentSyntax(1), ',', OmittedArgumentSyntax()] and preserves identity.
        var trailingComma = DaxSyntaxTree.ParseExpression("F(1,)");
        var trailingCall = (CallExpressionSyntax)trailingComma.GetExpressionRoot().Expression;
        Assert.Equal(2, trailingCall.ArgumentList.Arguments.Count);
        var arg0 = trailingCall.ArgumentList.Arguments[0];
        var arg1 = trailingCall.ArgumentList.Arguments[1];
        Assert.IsType<ArgumentSyntax>(arg0);
        Assert.IsType<OmittedArgumentSyntax>(arg1);
        Assert.Same(arg0, trailingCall.ArgumentList.ChildNodes().First());
        Assert.Same(arg1, trailingCall.ArgumentList.ChildNodes().Last());
    }

    [Fact]
    public void Descendant_tokens_fast_leaf_shortcut_matches_observed_walk_and_handles_early_break()
    {
        const string source = "VAR x = 1 + F(, [A]) + (2) RETURN MyTeam.Fn('Sales'[Amount], )";
        var tree = DaxSyntaxTree.ParseExpression(source);
        var root = tree.GetExpressionRoot();

        // Fast path (no observer) matches observed path token-for-token, including Parent identity.
        var fastTokens = root.DescendantTokens().ToArray();
        var observedCount = 0;
        SyntaxNode.DescendantTokenVisitObserver.Value = _ => observedCount++;
        SyntaxToken[] observedTokens;
        try
        {
            observedTokens = root.DescendantTokens().ToArray();
        }
        finally
        {
            SyntaxNode.DescendantTokenVisitObserver.Value = null;
        }

        Assert.True(observedCount > fastTokens.Length);
        Assert.Equal(observedTokens.Length, fastTokens.Length);
        for (var i = 0; i < fastTokens.Length; i++)
        {
            Assert.Equal(observedTokens[i].Kind, fastTokens[i].Kind);
            Assert.Equal(observedTokens[i].Span, fastTokens[i].Span);
            Assert.Same(observedTokens[i].Parent, fastTokens[i].Parent);
        }

        // Early break on both DescendantNodes and DescendantTokens returns pooled frames cleanly.
        var firstTwoNodes = root.DescendantNodes().Take(2).ToArray();
        var firstTwoTokens = root.DescendantTokens().Take(2).ToArray();
        Assert.Equal(2, firstTwoNodes.Length);
        Assert.Equal(2, firstTwoTokens.Length);
        Assert.Equal(fastTokens.Length, root.DescendantTokens().Count());
    }

    [Fact]
    public void Typed_inline_slots_on_parameter_visual_shape_and_formula_definition_preserve_identity()
    {
        // ParameterSyntax with both optional slots present, and with only one / neither present.
        var udf = DaxSyntaxTree.ParseUdfBody("(a : INT64 = 1, b : DECIMAL, c) => a + b + c");
        var parameters = udf.GetUdfBodyRoot().Lambda.ParameterList.Parameters;
        Assert.Equal(3, parameters.Count);

        Assert.Same(parameters[0].TypeClause, parameters[0].ChildNodes().First());
        Assert.Same(parameters[0].Default, parameters[0].ChildNodes().Last());
        Assert.Same(parameters[1].TypeClause, parameters[1].ChildNodes().Single());
        Assert.Null(parameters[1].Default);
        Assert.Null(parameters[2].TypeClause);
        Assert.Null(parameters[2].Default);
        Assert.Empty(parameters[2].ChildNodes());

        // VisualShapeClauseSyntax with Axes + Densify.
        var query = DaxSyntaxTree.ParseQuery("""
            EVALUATE ROW("X", 1)
            WITH VISUAL SHAPE
                AXIS 0
                    GROUP 'Date'[Year]
                DENSIFY "IsTotal"
            """);
        var eval = (EvaluateStatementSyntax)query.GetQueryRoot().Statements[0];
        var shape = eval.VisualShape!;
        var axis0 = shape.Axes[0];
        var densify = shape.Densify!;
        Assert.Same(axis0, shape.ChildNodes().First());
        Assert.Same(densify, shape.ChildNodes().Last());
        Assert.Same(axis0, shape.Axes[0]);
        Assert.Same(densify, shape.Densify);

        // FormulaDefinitionCompilationUnitSyntax with and without TargetName.
        var namedFormula = DaxSyntaxTree.ParseFormulaDefinition("MEASURE 'Sales'[Total] = SUM('Sales'[Amount])");
        var namedRoot = namedFormula.GetFormulaDefinitionRoot();
        Assert.Same(namedRoot.TargetName, namedRoot.ChildNodes().First());
        Assert.Same(namedRoot.Expression, namedRoot.ChildNodes().Last());

        var anonFormula = DaxSyntaxTree.ParseFormulaDefinition("= 1 + 2");
        var anonRoot = anonFormula.GetFormulaDefinitionRoot();
        Assert.Null(anonRoot.TargetName);
        Assert.Same(anonRoot.Expression, anonRoot.ChildNodes().Single());
    }

    [Fact]
    public void Inline_typed_slots_on_all_query_and_root_nodes_preserve_cached_red_identity()
    {
        const string source = """
            DEFINE
                MEASURE 'Sales'[Total] = SUM('Sales'[Amount])
                    FORMAT_STRING = "$#,0"
                COLUMN 'Sales'[DoubleAmount] = 'Sales'[Amount] * 2
                    DISPLAY_FOLDER = "Calc"
                TABLE 'Summary' = SUMMARIZE('Sales', 'Date'[Year])
                    DESCRIPTION = "Summary table"
                FUNCTION Demo.Scale = (x : DECIMAL VAL = 1) => x * 10
                    DESCRIPTION = "Scales input"
                MPARAMETER 'RegionParam' = "AU"
                    DESCRIPTION = "Region filter"
                ENTITY 'Sales' = { (1) }
                    DESCRIPTION = "Entity override"
            WITH VISUAL SHAPE
                AXIS ROWS
                    GROUP 'Date'[Year]
                    TOTAL 'Date'[Year]
                    ORDER BY 'Date'[Year] ASC
                    BLANKS FIRST
                DENSIFY "IsTotal"
            EVALUATE
                SUMMARIZECOLUMNS('Date'[Year], "Total", [Total])
            WITH VISUAL SHAPE
                AXIS COLUMNS
                    GROUP 'Date'[Year]
                DENSIFY "IsTotal"
            ORDER BY 'Date'[Year] DESC
            START AT 2025
            EVALUATE
                ROW("Simple", 1)
            """;

        var tree = DaxSyntaxTree.ParseQuery(source);
        Assert.Empty(tree.GetDiagnostics());
        Assert.Equal(source, tree.Root.ToFullString());

        var root = tree.GetQueryRoot();
        var rootChildren = root.ChildNodes().ToArray();
        Assert.Equal(4, rootChildren.Length);
        Assert.Same(root.DefineSection, rootChildren[0]);
        Assert.Same(root.VisualShape, rootChildren[1]);
        Assert.Same(root.Statements[0], rootChildren[2]);
        Assert.Same(root.Statements[1], rootChildren[3]);

        // All 6 annotated QueryDefinitionSyntax subclasses cache Name, Expression/Lambda, and Annotations inline.
        var defs = root.DefineSection!.Definitions;
        Assert.Equal(6, defs.Count);

        var measure = Assert.IsType<MeasureDefinitionSyntax>(defs[0]);
        Assert.Same(measure.Name, measure.ChildNodes().ElementAt(0));
        Assert.Same(measure.Expression, measure.ChildNodes().ElementAt(1));
        Assert.Same(measure.Annotations[0], measure.ChildNodes().ElementAt(2));

        var column = Assert.IsType<ColumnDefinitionSyntax>(defs[1]);
        Assert.Same(column.Name, column.ChildNodes().ElementAt(0));
        Assert.Same(column.Expression, column.ChildNodes().ElementAt(1));
        Assert.Same(column.Annotations[0], column.ChildNodes().ElementAt(2));

        var table = Assert.IsType<TableDefinitionSyntax>(defs[2]);
        Assert.Same(table.Name, table.ChildNodes().ElementAt(0));
        Assert.Same(table.Expression, table.ChildNodes().ElementAt(1));
        Assert.Same(table.Annotations[0], table.ChildNodes().ElementAt(2));

        var func = Assert.IsType<FunctionDefinitionSyntax>(defs[3]);
        Assert.Same(func.Name, func.ChildNodes().ElementAt(0));
        Assert.Same(func.Lambda, func.ChildNodes().ElementAt(1));
        Assert.Same(func.Annotations[0], func.ChildNodes().ElementAt(2));

        var mparam = Assert.IsType<MParameterDefinitionSyntax>(defs[4]);
        Assert.Same(mparam.Name, mparam.ChildNodes().ElementAt(0));
        Assert.Same(mparam.Expression, mparam.ChildNodes().ElementAt(1));
        Assert.Same(mparam.Annotations[0], mparam.ChildNodes().ElementAt(2));

        var entity = Assert.IsType<EntityDefinitionSyntax>(defs[5]);
        Assert.Same(entity.Name, entity.ChildNodes().ElementAt(0));
        Assert.Same(entity.Expression, entity.ChildNodes().ElementAt(1));
        Assert.Same(entity.Annotations[0], entity.ChildNodes().ElementAt(2));

        // VisualAxisClauseSyntax with AxisId, 2 Clauses, and OrderBy.
        var axis = root.VisualShape!.Axes[0];
        var axisChildren = axis.ChildNodes().ToArray();
        Assert.Equal(4, axisChildren.Length);
        Assert.Same(axis.AxisId, axisChildren[0]);
        Assert.Same(axis.Clauses[0], axisChildren[1]);
        Assert.Same(axis.Clauses[1], axisChildren[2]);
        Assert.Same(axis.OrderBy, axisChildren[3]);

        // EvaluateStatementSyntax with all optional clauses present and with all optional clauses absent.
        var fullEval = Assert.IsType<EvaluateStatementSyntax>(root.Statements[0]);
        var fullEvalChildren = fullEval.ChildNodes().ToArray();
        Assert.Equal(4, fullEvalChildren.Length);
        Assert.Same(fullEval.Expression, fullEvalChildren[0]);
        Assert.Same(fullEval.VisualShape, fullEvalChildren[1]);
        Assert.Same(fullEval.OrderBy, fullEvalChildren[2]);
        Assert.Same(fullEval.StartAt, fullEvalChildren[3]);

        var simpleEval = Assert.IsType<EvaluateStatementSyntax>(root.Statements[1]);
        Assert.Same(simpleEval.Expression, simpleEval.ChildNodes().Single());
        Assert.Null(simpleEval.VisualShape);
        Assert.Null(simpleEval.OrderBy);
        Assert.Null(simpleEval.StartAt);

        // QueryCompilationUnitSyntax with no DefineSection and no VisualShape.
        var bareQuery = DaxSyntaxTree.ParseQuery("EVALUATE { 1 }").GetQueryRoot();
        Assert.Null(bareQuery.DefineSection);
        Assert.Null(bareQuery.VisualShape);
        Assert.Same(bareQuery.Statements[0], bareQuery.ChildNodes().Single());
    }
}
