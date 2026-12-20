#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$REPO_ROOT"

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

# Locate a .NET 10 SDK (PATH first, then local user installs).
resolve_dotnet10() {
  local cand
  for cand in "$(command -v dotnet 2>/dev/null || true)" "$HOME/.dotnet10/dotnet" "$HOME/.cache/dotnet10/dotnet"; do
    if [ -n "$cand" ] && [ -x "$cand" ]; then
      if "$cand" --list-sdks 2>/dev/null | grep -q '^10\.'; then
        echo "$cand"
        return 0
      fi
    fi
  done
  echo "eval: .NET 10 SDK not found (checked PATH, ~/.dotnet10, ~/.cache/dotnet10)" >&2
  return 1
}

# Locate a dotnet host with a .NET 8 runtime (can be the same binary or a dedicated .NET 8 install).
resolve_dotnet8() {
  local cand
  for cand in "$DOTNET10" "$(command -v dotnet 2>/dev/null || true)" "/opt/dotnet8/dotnet"; do
    if [ -n "$cand" ] && [ -x "$cand" ]; then
      if "$cand" --list-runtimes 2>/dev/null | grep -q '^Microsoft\.NETCore\.App 8\.'; then
        echo "$cand"
        return 0
      fi
    fi
  done
  return 1
}

DOTNET10="$(resolve_dotnet10)"
DOTNET10_DIR="$(dirname "$DOTNET10")"
DOTNET8="$(resolve_dotnet8 || true)"

# 1. Zero-dependency check on the core library csproj.
CSPROJ="src/Semanticus.Dax/Semanticus.Dax.csproj"
if grep -qE '<(PackageReference|ProjectReference)\b' "$CSPROJ"; then
  echo "eval: FAIL - $CSPROJ must have zero PackageReference and zero ProjectReference entries" >&2
  exit 1
fi
ZERO_DEPS=true

# 2. Clean Release build (both net8.0 and net10.0, 0 warnings).
BUILD_LOG="$(mktemp)"
TEST10_LOG="$(mktemp)"
TEST8_LOG="$(mktemp)"
QS_LOG="$(mktemp)"
PACK_DIR="$(mktemp -d)"
trap 'rm -rf "$BUILD_LOG" "$TEST10_LOG" "$TEST8_LOG" "$QS_LOG" "$PACK_DIR"' EXIT

if ! DOTNET_ROOT="$DOTNET10_DIR" PATH="$DOTNET10_DIR:$PATH" \
  "$DOTNET10" build DaxParser.sln -c Release --nologo -m:1 >"$BUILD_LOG" 2>&1; then
  cat "$BUILD_LOG" >&2
  echo "eval: FAIL - Release build failed" >&2
  exit 1
fi
WARNINGS="$(grep -cE ': warning [A-Z]+[0-9]+:' "$BUILD_LOG" || true)"
if [ "$WARNINGS" -ne 0 ]; then
  cat "$BUILD_LOG" >&2
  echo "eval: FAIL - expected 0 build warnings, got $WARNINGS" >&2
  exit 1
fi

# 3. Full conformance, fuzz, deep-formula, and test-hygiene suite (net10.0 + net8.0 when available).
TEST_T0="$(python3 -c 'import time; print(time.monotonic())')"
if ! DOTNET_ROOT="$DOTNET10_DIR" PATH="$DOTNET10_DIR:$PATH" \
  "$DOTNET10" test tests/Semanticus.Dax.Tests/Semanticus.Dax.Tests.csproj -f net10.0 -c Release --no-build --nologo --verbosity minimal >"$TEST10_LOG" 2>&1; then
  cat "$TEST10_LOG" >&2
  echo "eval: FAIL - net10.0 test suite failed" >&2
  exit 1
fi

NET8_TESTED=false
if [ -n "$DOTNET8" ]; then
  DOTNET8_DIR="$(dirname "$DOTNET8")"
  if ! DOTNET_ROOT="$DOTNET8_DIR" PATH="$DOTNET8_DIR:$PATH" \
    "$DOTNET8" test tests/Semanticus.Dax.Tests/Semanticus.Dax.Tests.csproj -f net8.0 -c Release --no-build --nologo --verbosity minimal >"$TEST8_LOG" 2>&1; then
    cat "$TEST8_LOG" >&2
    echo "eval: FAIL - net8.0 test suite failed" >&2
    exit 1
  fi
  NET8_TESTED=true
fi
TEST_T1="$(python3 -c 'import time; print(time.monotonic())')"
TEST_S="$(python3 -c "print(round($TEST_T1 - $TEST_T0, 2))")"

# 4. Verify multi-target NuGet pack (net8.0 + net10.0, MIT, zero dependencies).
if ! DOTNET_ROOT="$DOTNET10_DIR" PATH="$DOTNET10_DIR:$PATH" \
  "$DOTNET10" pack "$CSPROJ" -c Release --no-build -o "$PACK_DIR" --nologo >/dev/null 2>&1; then
  echo "eval: FAIL - dotnet pack failed" >&2
  exit 1
fi
python3 - "$PACK_DIR" <<'PY'
import glob, sys, zipfile
pkgs = glob.glob(sys.argv[1] + "/*.nupkg")
assert len(pkgs) == 1, f"expected 1 nupkg, got {pkgs}"
with zipfile.ZipFile(pkgs[0]) as z:
    names = set(z.namelist())
    assert "README.md" in names, "missing README.md in nupkg"
    assert "lib/net8.0/Semanticus.Dax.dll" in names, "missing lib/net8.0/Semanticus.Dax.dll"
    assert "lib/net8.0/Semanticus.Dax.xml" in names, "missing lib/net8.0/Semanticus.Dax.xml"
    assert "lib/net10.0/Semanticus.Dax.dll" in names, "missing lib/net10.0/Semanticus.Dax.dll"
    assert "lib/net10.0/Semanticus.Dax.xml" in names, "missing lib/net10.0/Semanticus.Dax.xml"
    nuspec = [n for n in names if n.endswith(".nuspec")][0]
    xml = z.read(nuspec).decode("utf-8")
    assert '<license type="expression">MIT</license>' in xml, "missing MIT license in nuspec"
    assert "<dependency " not in xml, "unexpected dependency in nuspec"

snupkgs = glob.glob(sys.argv[1] + "/*.snupkg")
assert len(snupkgs) == 1, f"expected 1 snupkg, got {snupkgs}"
with zipfile.ZipFile(snupkgs[0]) as z:
    snames = set(z.namelist())
    assert "lib/net8.0/Semanticus.Dax.pdb" in snames, "missing lib/net8.0/Semanticus.Dax.pdb in snupkg"
    assert "lib/net10.0/Semanticus.Dax.pdb" in snames, "missing lib/net10.0/Semanticus.Dax.pdb in snupkg"
PY

# 5. 2-minute fresh-start quickstart smoke check.
QS_T0="$(python3 -c 'import time; print(time.monotonic())')"
if ! DOTNET_ROOT="$DOTNET10_DIR" PATH="$DOTNET10_DIR:$PATH" \
  "$DOTNET10" run --project samples/Quickstart/Quickstart.csproj -c Release --no-build >"$QS_LOG" 2>&1; then
  cat "$QS_LOG" >&2
  echo "eval: FAIL - quickstart sample failed" >&2
  exit 1
fi
QS_T1="$(python3 -c 'import time; print(time.monotonic())')"
QS_S="$(python3 -c "print(round($QS_T1 - $QS_T0, 2))")"
if ! grep -q 'Lossless round-trip: True' "$QS_LOG"; then
  cat "$QS_LOG" >&2
  echo "eval: FAIL - quickstart round-trip check did not pass" >&2
  exit 1
fi

# 6. Round-trip + throughput micro-benchmark (12,000 real DAX parses).
BENCH_JSON="$(DOTNET_ROOT="$DOTNET10_DIR" PATH="$DOTNET10_DIR:$PATH" \
  "$DOTNET10" run --project samples/Quickstart/Quickstart.csproj -c Release --no-build -- --bench)"

# 7. Simplicity metrics (source file count and LOC, excluding build outputs).
SRC_FILES="$(find src/Semanticus.Dax -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' | wc -l | tr -d ' ')"
SRC_LOC="$(find src/Semanticus.Dax -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' -exec cat {} + | wc -l | tr -d ' ')"

# Emit concise JSON summary.
python3 - "$TEST10_LOG" "$TEST8_LOG" "$NET8_TESTED" "$BENCH_JSON" "$WARNINGS" "$ZERO_DEPS" "$QS_S" "$TEST_S" "$SRC_FILES" "$SRC_LOC" <<'PY'
import json, re, sys

test10_path, test8_path, net8_tested, bench_raw, warnings, zero_deps, qs_s, test_s, src_files, src_loc = sys.argv[1:]

def parse_counts(path):
    text = open(path, "r", encoding="utf-8", errors="replace").read()
    m = re.search(r"Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)", text)
    if not m:
        sys.stderr.write(f"eval: FAIL - could not parse dotnet test summary from {path}\n")
        sys.stderr.write(text[-1500:] + "\n")
        sys.exit(1)
    return tuple(int(m.group(i)) for i in range(1, 5))

f10, p10, s10, _ = parse_counts(test10_path)
failed, passed, skipped = f10, p10, s10
targets = ["net10.0"]

if net8_tested == "true":
    f8, p8, s8, _ = parse_counts(test8_path)
    failed += f8
    passed += p8
    skipped += s8
    targets = ["net8.0", "net10.0"]

if failed != 0 or passed == 0:
    sys.stderr.write(f"eval: FAIL - tests failed={failed} passed={passed}\n")
    sys.exit(1)

bench = json.loads(bench_raw)
if not bench.get("roundtrip_ok"):
    sys.stderr.write("eval: FAIL - benchmark roundtrip_ok is false\n")
    sys.exit(1)

summary = {
    "status": "pass",
    "targets": targets,
    "passed": passed,
    "failed": failed,
    "skipped": skipped,
    "warnings": int(warnings),
    "zero_deps": zero_deps == "true",
    "nupkg_ok": True,
    "roundtrip_ok": True,
    "parses_per_sec": int(bench["parses_per_sec"]),
    "avg_us": float(bench["avg_us"]),
    "alloc_bytes_per_parse": int(bench["alloc_bytes_per_parse"]),
    "walks_per_sec": int(bench["walks_per_sec"]),
    "walk_alloc_bytes_per_tree": int(bench["walk_alloc_bytes_per_tree"]),
    "quickstart_s": float(qs_s),
    "test_s": float(test_s),
    "src_files": int(src_files),
    "src_loc": int(src_loc),
}
print(json.dumps(summary))
PY
