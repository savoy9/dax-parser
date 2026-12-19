# Contributing to DAX Parser

Thanks for helping improve **DAX Parser**!

## Core rules

1. **Zero external dependencies:** `src/Semanticus.Dax/Semanticus.Dax.csproj` must stay pure .NET BCL (`0` `<PackageReference>` and `0` `<ProjectReference>` items).
2. **100% lossless round-trip:** `tree.Root.ToFullString() == source` must hold for every valid and invalid DAX input.
3. **Native AOT and trimming safe:** Keep `net8.0` and `net10.0` builds free of warnings, including trim and AOT analyzer warnings. Avoid reflection on syntax types.
4. **Stack-safe on deep inputs:** All tree walks, visitors, and rewriters must stay iterative (no unbounded recursion over expression chains).
5. **Pure syntax layer:** Model binding, live TOM/XMLA calls, and semantic analysis stay outside this repository.

## Running checks locally

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download) (plus .NET 8 runtime if you want local dual-runtime test runs; CI runs both).

Run the full verification script before opening a pull request:

```bash
./eval.sh
```

`./eval.sh` checks zero dependencies, builds in Release with zero warnings, runs the full test suite, verifies the multi-target `.nupkg`, runs the quickstart sample, and reports parse and AST traversal benchmarks.

If you change tree walking, rewriting, or AOT-sensitive code on Linux x64, also verify the Native AOT probes:

```bash
dotnet publish tools/dax-deep-probe/Semanticus.DaxDeepProbe -c Release -f net10.0 -r linux-x64 -p:PublishAot=true -warnaserror
```

## Licence

By contributing, you agree that your contributions will be licensed under the MIT licence in [LICENSE](LICENSE).
