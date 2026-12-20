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
- **v0.3 (Shipped):** Direct-to-Green lexing, zero-enumerator trivia loops, depth-bounded `WriteTo`, and indentation/punctuation singletons cutting per-parse allocations by 37.6% (`17,706` -> `11,041` bytes) and lifting throughput ~29%.
- **v0.4 (Shipped):** Iterative heap-stack `DaxSyntaxVisitor` and `DaxSyntaxWalker`, iterative binary-spine flattening in `DaxSyntaxRewriter` with catchable `InsufficientExecutionStackException` guards, `0` skipped tests (`1,158` passed across `.NET 8` and `.NET 10`, 50,000-term deep probes), and XML documentation on all 95 public types (`Semanticus.Dax.xml` verified in `.nupkg`).
- **v0.5 (Shipped):** `ArrayPool` scanner/parser buffers, `string.Create` round-trip rendering, 2/3-slot inline `GreenSyntaxList` + parser scratch list, and expanded operator singletons cutting per-parse allocations another 32.5% (`11,041` -> `7,454` bytes; `-57.9%` since `v0.2.0`).
- **v0.6 (Shipped):** Lazy `GreenToken.ValueText` decoding, uppercase DAX keyword interning, parser scratch reuse across queries/variables/UDFs/names, and deterministic NuGet build properties cutting allocations another 10.3% (`7,454` -> `6,686` bytes; `-62.2%` since `v0.2.0`) with `1,172` passing dual-runtime tests.
- **v0.7 (Shipped):** Roslyn-style `Ancestors`, `AncestorsAndSelf`, `FirstAncestorOrSelf<T>`, iterative `FindToken` (tested to 200,000 terms), and `FindNode`, plus DAX linter and cursor-inspection cookbook examples in `README.md` (`1,192` passing dual-runtime tests).
- **v0.8 (Shipped):** Iterative stack-safe `SyntaxToken.GetNextToken` and `SyntaxToken.GetPreviousToken` (tested to 50,000 terms), plus `DaxSyntaxFacts` token/operator predicates and DAX quoting helpers (`QuoteTableName`, `QuoteBracketedName`, `QuoteStringLiteral`) with `1,304` passing dual-runtime tests.
- **v0.9 (Shipped):** Native AOT and trimming compatibility (`IsAotCompatible` and `IsTrimmable` on `net8.0` + `net10.0`, zero trim/AOT warnings, Native AOT executable + `NativeLib=Shared` Python `ctypes` FFI checks in CI), stack-safe `DaxSyntaxRewriter` under AOT trimming, and live-engine verified contextual `TOTAL` identifiers plus contiguous `@Group`/`@Total` external parameters (contributed by `@savoy9` in PRs #4, #5, #6; `1,460` passing tests).
- **v0.10 (Shipped):** Roslyn-style `TextChange`, single-allocation `DaxSourceText.WithChanges`, minimal-span `DaxSourceText.GetTextChange`, `DaxSyntaxTree.WithChanges`, public `SyntaxTrivia` factories (`Whitespace`, `EndOfLine`, `Comment`, `Create`), and `SyntaxToken` trivia helpers (`HasLeadingTrivia`, `HasTrailingTrivia`, `WithoutTrivia`, `params` overloads) with `1,516` passing dual-runtime tests.
- **v0.11 (Shipped):** Iterative stack-safe `ReplaceNode`, `ReplaceNodes`, `ReplaceToken`, and `ReplaceTokens` extension methods (`SyntaxNodeExtensions`) preserving static root types, nested bottom-up rewriting, and structural green sharing, verified to 50,000 terms (`1,534` passing dual-runtime tests).
- **v0.12 (Shipped):** Compact `GreenNode` headers (`ushort` kind, `byte` flags), arity-specialized 0/1/2/3/N `GreenSyntaxNode` and `GreenSyntaxList` subclasses, trivia-specialized `GreenToken` subclasses (bare, trailing-only, full), and DAX keyword/digit/identifier interning + singletons cutting per-parse allocations another **29.7%** (`6,686` -> `4,697` bytes; **-73.5%** since `v0.2.0`; `1,546` passing tests).
- **v0.13 (Shipped):** Decoded `ValueText` on `NameSyntax` subclasses, `QualifiedNameSyntax.QualifierName`/`ObjectName`, `CallExpressionSyntax.FunctionName`, plus `GetFunctionCalls`, `GetQualifiedReferences`, `GetUnqualifiedBracketedReferences`, `GetDeclaredVariables`, `GetComments`, and iterative `WithoutComments` (`1,558` passing tests).
- **v0.14 (Shipped):** `[ThreadStatic]` `Parser` + scratch-list pooling, stack-allocated `struct Scanner`, ASCII fast paths in `CharInfo`, empty `ArgumentList` singletons, and expanded multi-line/built-in singletons cutting per-parse allocations another **12.4%** (`4,697` -> `4,114` bytes; **-76.8%** since `v0.2.0`; `1,560` passing tests).
- **v0.15 (Shipped):** Iterative stack-safe `SyntaxNode.IsEquivalentTo` and `SyntaxToken.IsEquivalentTo` (verified to 50,000 terms), `WithTriviaFrom`, `WithoutTrivia`, and `NormalizeLineEndings` for TMDL diffing and lossless AST rewrites (`1,576` passing tests).
- **v0.16 (Shipped):** Moved `GreenNode.Diagnostics` into a `ConditionalWeakTable` guarded by `GreenFlags.OwnDiagnostics`, compacted `GreenTrivia` to a single payload field, and replaced `IEnumerator`-allocating `DescendantNodes`/`DescendantTokens`/`DescendantTrivia` walks with indexed frames, cutting per-parse allocations another **11.7%** (`4,114` -> `3,632` bytes; **-79.5%** since `v0.2.0`; `1,580` passing tests).
- **v0.17 (Shipped):** Added deterministic AST traversal benchmarks (`walk_alloc_bytes_per_tree`, `walks_per_sec`), zero-allocation struct enumerators for syntax/trivia lists, and `ArrayPool`-backed compact descendant walks cutting cold full-tree traversal allocations by **77.2%** (`21,460` -> `4,884` bytes/tree) and lifting walk throughput **~64-73%**. Added opt-in `DaxDocComment` (`GetDocumentationComment()`) for `///` `daxlib.org` and XML-style UDF docs, GA UDF and Visual Calculation conformance tests (`1,624` passing tests), Node 24 GitHub Actions (`checkout@v7`, `setup-dotnet@v6`), and `CONTRIBUTING.md`.
- **v1.0 (Shipped):** Locked the 104-type public API surface with a deterministic `PublicApiTests` snapshot guard and 100% public-type XML doc check, added `.snupkg` portable symbols and NuGet.org metadata (`Semanticus.Dax` v1.0.0), added a standalone Native AOT C-ABI + Python `ctypes` sample (`samples/NativeAotFfi`) tested in CI, and added an automated `publish-nuget.yml` release workflow (`1,628` passing tests).
- **v1.0.1 (Shipped):** Removed `_valueText` from non-decoded `GreenToken` classes (`-8` B/token), added inline 4/5-slot `GreenSyntaxNode` and `GreenSyntaxList` subclasses, and added a zero-retention per-parse `[ThreadStatic]` string/token cache cutting parse allocations another **11.3%** (`3,632` -> `3,220` bytes/parse; **-81.8%** since `v0.2.0`; `1,634` passing tests).
- **v1.0.2 (Shipped):** Added deterministic 256-slot bitmask-cleared, zero-retention per-parse structural green-node sharing (`GreenNodeCache`) plus prebuilt singletons for top DAX built-in tokens and leaf nodes, cutting parse allocations another **13.3%** (`3,220` -> `2,792` bytes/parse; **-84.2%** since `v0.2.0`; `1,636` passing tests).
- **v1.1 (Shipped, co-authored with `@savoy9`):** Replaced the last reflection site in `DaxSyntaxRewriter` with `protected virtual bool FlattenBinarySpine => true;`, added lazy O(N) `VisitList`/`VisitTriviaList` + identity short-circuits, added reverse-slot walks and depth-specialized stacks in `DaxSyntaxVisitor`/`DaxSyntaxWalker`, unified `_materializedNodes` red-node caching across direct slots and syntax lists (with inline 1-element list storage), and added a sorted fast path to `DaxSourceText.WithChanges`, cutting cold full-tree AST walk allocations by **30.1%** (`4,884` -> `3,412` bytes/tree; `1,640` passing tests).
- **v1.1.1 (Shipped):** Eliminated per-node `object?[]` cache arrays across all 23 single-child/single-list syntax nodes and the 6 hottest two-child nodes (`BinaryExpressionSyntax`, `MembershipExpressionSyntax`, `CallExpressionSyntax`, `LambdaExpressionSyntax`, `QualifiedNameSyntax`, `VariableExpressionSyntax`), cutting cold full-tree AST walk allocations another **23.7%** (`3,412` -> `2,605` bytes/tree; **-87.9%** vs `v0.16.0` baseline) with zero public API changes (`1,648` passing tests).
- **v1.1.2 (Shipped):** Added compact leading-trivia-only `GreenToken` subclasses (`-16` B/token), split per-parse text + 128-slot trivia-aware token dedup in `DaxLexer`, compact separated-list red caches (no empty separator slots), leaf-node fast skips in `DescendantNodes`, and zero-allocation iterative `GetFirstToken`/`GetLastToken` descent, cutting parse allocations to `2,765` bytes/parse (**-84.4%** vs `v0.2.0`) and cold AST walk allocations to `2,576` bytes/tree (**-88.0%** vs `v0.16.0` baseline) with `1,652` passing tests.
- **v1.x (Next improvements):** Backward-compatible performance wins, new DAX language additions, and community-reported edge cases.
