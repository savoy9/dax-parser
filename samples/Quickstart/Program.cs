using System.Diagnostics;
using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;

// Quickstart and micro-benchmark for DAX Parser.
// Usage:
//   dotnet run --project samples/Quickstart                (runs 2-minute quickstart example)
//   dotnet run --project samples/Quickstart -- --bench     (runs round-trip + throughput benchmark)

if (args.Length > 0 && args[0] == "--bench")
{
    return RunBenchmark();
}

const string dax = """
    // Gross margin % with safe divide
    VAR NetSales = SUM('Sales'[Amount])
    VAR TotalCost = SUM('Sales'[Cost])
    RETURN
        DIVIDE(NetSales - TotalCost, NetSales, BLANK())
    """;

var tree = DaxSyntaxTree.ParseExpression(dax);
var diagnostics = tree.GetDiagnostics();
var roundTripped = tree.Root.ToFullString();

Console.WriteLine($"Parsed {tree.Root.DescendantTokens().Count()} tokens with {diagnostics.Count} diagnostics.");
Console.WriteLine($"Lossless round-trip: {string.Equals(dax, roundTripped, StringComparison.Ordinal)}");

var functions = tree.Root
    .DescendantNodes()
    .OfType<CallExpressionSyntax>()
    .Select(c => c.Name.ToString().Trim())
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

Console.WriteLine($"Functions called: {string.Join(", ", functions)}");

return diagnostics.Count == 0 && string.Equals(dax, roundTripped, StringComparison.Ordinal) ? 0 : 1;

static int RunBenchmark()
{
    var samples = new (DaxSourceKind Kind, string Source)[]
    {
        (DaxSourceKind.Expression, "SUM('Sales'[Amount])"),
        (DaxSourceKind.Expression, """
            VAR CurrentSales = CALCULATE(SUM('Sales'[Amount]), 'Date'[Year] = 2026)
            VAR PriorSales = CALCULATE(SUM('Sales'[Amount]), SAMEPERIODLASTYEAR('Date'[Date]))
            RETURN DIVIDE(CurrentSales - PriorSales, PriorSales)
            """),
        (DaxSourceKind.Expression, """
            SWITCH(
                TRUE(),
                [Margin %] >= 0.4, "High",
                [Margin %] >= 0.2, "Medium",
                "Low"
            )
            """),
        (DaxSourceKind.Expression, """
            CALCULATETABLE(
                ADDCOLUMNS(
                    SUMMARIZE('Sales', 'Product'[Category], 'Customer'[Region]),
                    "Total", SUM('Sales'[Amount]),
                    "Share", DIVIDE(SUM('Sales'[Amount]), CALCULATE(SUM('Sales'[Amount]), ALL('Product')))
                ),
                'Date'[Year] IN { 2025, 2026 }
            )
            """),
        (DaxSourceKind.UdfBody, "(amount : DECIMAL VAL, rate : DOUBLE = 0.1) => amount * (1 - rate)"),
        (DaxSourceKind.Query, """
            DEFINE
                MPARAMETER TargetYear = 2026
                MEASURE 'Sales'[Total Sales] = SUM('Sales'[Amount])
                    FORMAT_STRING = "$#,0.00"
                    DESCRIPTION = "Total sales amount"
            EVALUATE
                SUMMARIZECOLUMNS(
                    'Date'[Year],
                    'Product'[Category],
                    "Sales", [Total Sales]
                )
            WITH VISUAL SHAPE
                AXIS 0
                    GROUP 'Date'[Year]
                    TOTAL 'Date'[Year]
                    ORDER BY 'Date'[Year] ASC
                    BLANKS LAST
                DENSIFY "IsTotal"
            ORDER BY 'Date'[Year] ASC
            """),
    };

    // Warm up JIT
    foreach (var (kind, src) in samples)
    {
        var t = DaxSyntaxTree.Parse(DaxSourceText.From(src), new DaxParseOptions { SourceKind = kind });
        if (!string.Equals(src, t.Root.ToFullString(), StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Round-trip mismatch during warmup.");
            return 2;
        }
        if (t.GetDiagnostics().Count > 0)
        {
            Console.Error.WriteLine($"Unexpected diagnostics during warmup: {t.GetDiagnostics()[0].Message}");
            return 2;
        }
    }

    const int iterations = 2_000;
    var totalParses = iterations * samples.Length;
    var allocBefore = GC.GetAllocatedBytesForCurrentThread();
    var sw = Stopwatch.StartNew();
    long totalChars = 0;

    for (var i = 0; i < iterations; i++)
    {
        foreach (var (kind, src) in samples)
        {
            var t = DaxSyntaxTree.Parse(DaxSourceText.From(src), new DaxParseOptions { SourceKind = kind });
            if (!string.Equals(src, t.Root.ToFullString(), StringComparison.Ordinal))
                return 2;
            totalChars += t.Root.Span.Length;
        }
    }

    sw.Stop();
    var allocBytes = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
    var allocPerParse = allocBytes / totalParses;
    var elapsedMs = Math.Max(sw.Elapsed.TotalMilliseconds, 0.001);
    var parsesPerSec = totalParses / (elapsedMs / 1000.0);
    var usPerParse = (elapsedMs * 1000.0) / totalParses;

    // Warm up full AST + token + list + trivia traversal.
    foreach (var (kind, src) in samples)
    {
        var warmTree = DaxSyntaxTree.Parse(DaxSourceText.From(src), new DaxParseOptions { SourceKind = kind });
        WalkTree(warmTree.Root);
    }

    // Pre-parse cold trees so traversal measures pure red-tree walk allocations (not parsing).
    const int walkIterations = 400;
    var walkTrees = new DaxSyntaxTree[walkIterations * samples.Length];
    var idx = 0;
    for (var i = 0; i < walkIterations; i++)
    {
        foreach (var (kind, src) in samples)
            walkTrees[idx++] = DaxSyntaxTree.Parse(DaxSourceText.From(src), new DaxParseOptions { SourceKind = kind });
    }

    var walkAllocBefore = GC.GetAllocatedBytesForCurrentThread();
    var walkSw = Stopwatch.StartNew();
    long walkCheckSum = 0;
    for (var i = 0; i < walkTrees.Length; i++)
        walkCheckSum += WalkTree(walkTrees[i].Root);
    walkSw.Stop();

    var walkAllocBytes = GC.GetAllocatedBytesForCurrentThread() - walkAllocBefore;
    var walkAllocPerTree = walkAllocBytes / walkTrees.Length;
    var walkElapsedMs = Math.Max(walkSw.Elapsed.TotalMilliseconds, 0.001);
    var walksPerSec = walkTrees.Length / (walkElapsedMs / 1000.0);

    Console.WriteLine(
        $"{{\"parses\":{totalParses},\"roundtrip_ok\":true,\"elapsed_ms\":{elapsedMs:F1},\"parses_per_sec\":{parsesPerSec:F0},\"avg_us\":{usPerParse:F1},\"alloc_bytes_per_parse\":{allocPerParse},\"walks_per_sec\":{walksPerSec:F0},\"walk_alloc_bytes_per_tree\":{walkAllocPerTree},\"walk_checksum\":{walkCheckSum},\"chars\":{totalChars}}}");
    return 0;
}

static long WalkTree(SyntaxNode root)
{
    long count = 0;
    foreach (var node in root.DescendantNodes())
    {
        count++;
        if (node is CallExpressionSyntax call)
        {
            foreach (var arg in call.ArgumentList.Arguments)
                count += arg.Span.Length;
        }
    }
    foreach (var tok in root.DescendantTokens())
    {
        count++;
        foreach (var tr in tok.LeadingTrivia) count += tr.Span.Length;
        foreach (var tr in tok.TrailingTrivia) count += tr.Span.Length;
    }
    return count;
}
