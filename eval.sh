#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$REPO_ROOT"

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

# Locate a .NET 10 SDK (PATH first, then local user installs).
resolve_dotnet() {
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

DOTNET="$(resolve_dotnet)"
DOTNET_DIR="$(dirname "$DOTNET")"
export DOTNET_ROOT="$DOTNET_DIR"
export PATH="$DOTNET_DIR:$PATH"

# 1. Zero-dependency check on the core library csproj.
CSPROJ="src/Semanticus.Dax/Semanticus.Dax.csproj"
if grep -qE '<(PackageReference|ProjectReference)\b' "$CSPROJ"; then
  echo "eval: FAIL - $CSPROJ must have zero PackageReference and zero ProjectReference entries" >&2
  exit 1
fi
ZERO_DEPS=true

# 2. Clean Release build (check warnings == 0).
BUILD_LOG="$(mktemp)"
TEST_LOG="$(mktemp)"
QS_LOG="$(mktemp)"
trap 'rm -f "$BUILD_LOG" "$TEST_LOG" "$QS_LOG"' EXIT

if ! "$DOTNET" build DaxParser.sln -c Release --nologo -m:2 >"$BUILD_LOG" 2>&1; then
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

# 3. Full conformance, fuzz, deep-formula, and test-hygiene suite.
TEST_T0="$(python3 -c 'import time; print(time.monotonic())')"
if ! "$DOTNET" test tests/Semanticus.Dax.Tests/Semanticus.Dax.Tests.csproj -c Release --no-build --nologo --verbosity minimal >"$TEST_LOG" 2>&1; then
  cat "$TEST_LOG" >&2
  echo "eval: FAIL - test suite failed" >&2
  exit 1
fi
TEST_T1="$(python3 -c 'import time; print(time.monotonic())')"
TEST_S="$(python3 -c "print(round($TEST_T1 - $TEST_T0, 2))")"

# 4. 2-minute fresh-start quickstart smoke check.
QS_T0="$(python3 -c 'import time; print(time.monotonic())')"
if ! "$DOTNET" run --project samples/Quickstart/Quickstart.csproj -c Release --no-build >"$QS_LOG" 2>&1; then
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

# 5. Round-trip + throughput micro-benchmark (12,000 real DAX parses).
BENCH_JSON="$("$DOTNET" run --project samples/Quickstart/Quickstart.csproj -c Release --no-build -- --bench)"

# 6. Simplicity metrics (source file count and LOC, excluding build outputs).
SRC_FILES="$(find src/Semanticus.Dax -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' | wc -l | tr -d ' ')"
SRC_LOC="$(find src/Semanticus.Dax -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' -exec cat {} + | wc -l | tr -d ' ')"

# Emit concise JSON summary.
python3 - "$TEST_LOG" "$BENCH_JSON" "$WARNINGS" "$ZERO_DEPS" "$QS_S" "$TEST_S" "$SRC_FILES" "$SRC_LOC" <<'PY'
import json, re, sys

test_log_path, bench_raw, warnings, zero_deps, qs_s, test_s, src_files, src_loc = sys.argv[1:]
text = open(test_log_path, "r", encoding="utf-8", errors="replace").read()

m = re.search(r"Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)", text)
if not m:
    sys.stderr.write("eval: FAIL - could not parse dotnet test summary\n")
    sys.stderr.write(text[-1500:] + "\n")
    sys.exit(1)

failed, passed, skipped, total = (int(m.group(i)) for i in range(1, 5))
if failed != 0 or passed == 0:
    sys.stderr.write(f"eval: FAIL - tests failed={failed} passed={passed}\n")
    sys.exit(1)

bench = json.loads(bench_raw)
if not bench.get("roundtrip_ok"):
    sys.stderr.write("eval: FAIL - benchmark roundtrip_ok is false\n")
    sys.exit(1)

summary = {
    "status": "pass",
    "passed": passed,
    "failed": failed,
    "skipped": skipped,
    "warnings": int(warnings),
    "zero_deps": zero_deps == "true",
    "roundtrip_ok": True,
    "parses_per_sec": int(bench["parses_per_sec"]),
    "avg_us": float(bench["avg_us"]),
    "quickstart_s": float(qs_s),
    "test_s": float(test_s),
    "src_files": int(src_files),
    "src_loc": int(src_loc),
}
print(json.dumps(summary))
PY
