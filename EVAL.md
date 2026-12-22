# DAX Parser - What Good Looks Like (Eval)

Run command: `./eval.sh` (exits `0` on pass and prints a single-line JSON summary).

CI also publishes `Semanticus.DaxDeepProbe` with .NET 10 Native AOT on Linux x64 as an executable and a shared library (`NativeLib=Shared`), with warnings treated as errors. Both parse 50,000 terms and check the full output of identity and literal-only rewrites on a 1 MiB stack. Python `ctypes` calls the shared library and also checks the walker's node and token counts. These steps run separately so `./eval.sh` does not require a native toolchain.

## 4 Human Checks

1. **2-minute fresh start:** A developer clones the repo, runs `dotnet run --project samples/Quickstart`, and parses a real DAX measure with 100% lossless round-trip in under 2 minutes (target: under 15 seconds on a warm SDK).
2. **Core job works fast and right:**
   - **Zero external dependencies:** `src/Semanticus.Dax/Semanticus.Dax.csproj` has `0` `<PackageReference>` and `0` `<ProjectReference>` items.
   - **Clean Release build and NuGet pack:** `0` build warnings or errors, including trim and AOT diagnostics, and a verified multi-target `.nupkg` (`lib/net8.0` + `lib/net10.0`, MIT, `0` dependencies). Tests check `IsAotCompatible=True` and `IsTrimmable=True` on each target assembly.
   - **Conformance and deep-formula tests:** 100% of active tests in `Semanticus.Dax.Tests` pass (`0` failures) across `net8.0` and `net10.0`, including lossless round-trip, full DAX query grammar (`WITH VISUAL SHAPE`, `MPARAMETER`, `ENTITY`, annotations), UDFs, fuzzing, out-of-process 200,000-term stack-safety probes, and self-checking test hygiene.
   - **Throughput, allocation, traversal, and round-trip benchmark:** `samples/Quickstart -- --bench` parses 12,000 real DAX expressions, UDFs, and queries with `100%` lossless round-trip and walks 2,400 cold trees (`DescendantNodes`, `DescendantTokens`, `Arguments`, and trivia), recording `parses_per_sec`, `avg_us`, deterministic `alloc_bytes_per_parse`, `walks_per_sec`, and deterministic `walk_alloc_bytes_per_tree`.
3. **Clear and pleasant to use:** Plain-English `README.md` with working copy-paste examples, clean diagnostic messages with spans, and zero leaked internal/monorepo references.
4. **Simple and lean:** Track `src_files` and `src_loc` on every run. Smaller code at equal or better accuracy and speed counts as a win.

## Hill-Climb Keep / Revert & Release Rule

- **Keep:** A meaningful step-change improvement without regressing tests, fresh-start, zero-dependency, AOT/trimming, or round-trip guarantees:
  - >=10% faster real-world wall-clock throughput (`parses_per_sec` / `walks_per_sec` on a realistic corpus) OR >=10% lower allocation (`alloc_bytes_per_parse` / `walk_alloc_bytes_per_tree`), OR
  - A real DAX grammar gap, bug fix, or community issue/PR, OR
  - A meaningful code simplification (`src_loc` drops cleanly at equal or better metrics).
- **Skip micro-churn:** Do not commit or release 1 to 2% byte micro-shaves on already-optimized structs that do not move real-world speed or effectiveness.
- **Release bar:** Cut a new GitHub and NuGet.org release only when a real user-visible win lands (>=10% speed/memory jump, a bug/grammar fix, or a community PR), not on routine internal tweaks.
- **Revert:** Any test fails, round-trip breaks, a dependency is added, or complexity grows without clear user value. Log the failed idea in `eval-log.jsonl` so it is not repeated.
- **Pause and review direction:** 3 consecutive runs produce no meaningful gain.

## Log format (`eval-log.jsonl`)

One JSON object per run:

```json
{"at":"2026-12-16T10:00:00+10:00","commit":"abc1234","change":"short summary","kept":true,"metrics":{"passed":565,"failed":0,"skipped":1,"warnings":0,"zero_deps":true,"roundtrip_ok":true,"parses_per_sec":11141,"avg_us":89.8,"quickstart_s":2.0,"test_s":29.0,"src_files":43,"src_loc":6619},"note":"why kept or reverted"}
```
