# DAX Parser - 1-Page Plan

GitHub: `https://github.com/tenfingerseddy/dax-parser` | Licence: MIT | Maintainer: Kane Snyder

## 1. Problem

Microsoft Fabric and Power BI developers have no production-grade, open-source DAX syntax parser in .NET. Teams building linters, CI checks, documentation tools, or TMDL analyzers end up writing brittle regexes or wrapping closed binaries.

## 2. Target user

Fabric and Power BI tool builders, BI engineers writing CI/CD quality gates, and open-source contributors working in .NET.

In their first 2 minutes, a developer runs `dotnet run --project samples/Quickstart` (or references the zero-dependency package), parses a real DAX measure or query into a full-fidelity syntax tree, queries function calls and diagnostics, and verifies 100% lossless round-trip back to the exact original text.

## 3. Core scope (in)

Pure syntax layer (zero external dependencies, pure .NET BCL):

1. **Full-fidelity lexer and lossless red/green AST:** Preserves every character, comment, and whitespace span so `tree.Root.ToFullString() == source` always holds, even on broken DAX.
2. **Complete DAX grammar:** Expressions, variables (`VAR`/`RETURN`), table and row constructors, user-defined functions (UDFs with parameter type hints and defaults), and full DAX queries (`DEFINE`, `MEASURE`, `COLUMN`, `TABLE`, `VAR`, `FUNCTION`, `MPARAMETER`, `ENTITY`, metadata annotations, `EVALUATE`, `WITH VISUAL SHAPE`, `ORDER BY`, `START AT`).
3. **Safe error recovery and deep-formula protection:** Deterministic diagnostics with exact spans, cancellation support, configurable nesting limits, and iterative node/token/trivia walks that survive 200,000-term generated formulas without stack overflow.
4. **Roslyn-style API:** `DescendantNodes`, `DescendantNodesAndTokens`, `DescendantTokens`, `DescendantTrivia`, `DaxSyntaxVisitor`, `DaxSyntaxWalker`, and `DaxSyntaxRewriter`.
5. **Public conformance suite and NuGet packaging:** Clean standalone tests, XML docs, CI on GitHub Actions, and a zero-dependency `.nupkg`.

## 4. Out of scope (for now)

- **Semantic binding and model analysis:** Model-aware symbol binding, type inference, and rename rewriting stay outside this syntax-only library.
- **No TOM, XMLA, or live Power BI connections:** The library stays 100% offline with zero package dependencies.

## 5. Milestones

- **v0.1 (Shipped):** Standalone MIT repo, 572 passing conformance and deep-formula tests, 2-minute quickstart, passing `./eval.sh`, green GitHub Actions CI, and `.nupkg` release asset.
- **v0.2 (Shipped):** Multi-target `net8.0;net10.0` library, tests, `.nupkg` verification, and CI across both .NET LTS runtimes (`1,144` passing tests).
- **v0.3 (Hot-path allocation & throughput):** Direct-to-Green lexing, zero-enumerator trivia loops, depth-bounded `WriteTo`, and indentation/punctuation singletons cutting per-parse allocations by 37.6% (`17,706` -> `11,041` bytes) and lifting throughput ~29%.
- **v0.4+ (Next improvements):** Iterative stack-safe `DaxSyntaxWalker` / `DaxSyntaxRewriter` at extreme depths and richer public XML documentation.
