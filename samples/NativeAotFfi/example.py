"""Call Semanticus.Dax from Python via ctypes and a .NET Native AOT shared library."""

import ctypes
import sys

KIND_EXPRESSION = 0
KIND_QUERY = 1
KIND_UDF_BODY = 2
KIND_VISUAL_CALC = 3


def main() -> int:
    if len(sys.argv) < 2:
        print("Usage: python3 example.py <path-to-SemanticusDaxFfi.so|.dylib|.dll>", file=sys.stderr)
        return 2

    lib = ctypes.CDLL(sys.argv[1])
    for name in (
        "dax_parse_diagnostic_count",
        "dax_parse_token_count",
        "dax_parse_roundtrip_ok",
        "dax_parse_function_call_count",
    ):
        fn = getattr(lib, name)
        fn.argtypes = [ctypes.c_char_p, ctypes.c_int, ctypes.c_int]
        fn.restype = ctypes.c_int

    cases = [
        ("Expression", KIND_EXPRESSION, "VAR s = SUM('Sales'[Amount]) RETURN DIVIDE(s, [Count], 0)", 0, 2),
        ("UDF Body", KIND_UDF_BODY, "(a : DECIMAL VAL, b : DOUBLE = 0.1) => a * (1 - b)", 0, 0),
        ("Visual Calc", KIND_VISUAL_CALC, "= RUNNINGSUM([Sales], ROWS)", 0, 1),
        ("Broken DAX", KIND_EXPRESSION, "CALCULATE(SUM('Sales'[Amount]),", 1, 2),
    ]

    for label, kind, dax, min_diags, expected_calls in cases:
        raw = dax.encode("utf-8")
        diags = lib.dax_parse_diagnostic_count(raw, len(raw), kind)
        tokens = lib.dax_parse_token_count(raw, len(raw), kind)
        rt = lib.dax_parse_roundtrip_ok(raw, len(raw), kind)
        calls = lib.dax_parse_function_call_count(raw, len(raw), kind)
        print(f"{label:11s} | tokens={tokens:2d} | calls={calls} | diagnostics={diags} | roundtrip_ok={bool(rt)}")

        assert rt == 1, f"{label}: roundtrip failed"
        assert tokens > 0, f"{label}: expected tokens > 0"
        assert calls == expected_calls, f"{label}: expected {expected_calls} calls, got {calls}"
        if min_diags == 0:
            assert diags == 0, f"{label}: expected 0 diagnostics, got {diags}"
        else:
            assert diags >= min_diags, f"{label}: expected >= {min_diags} diagnostics, got {diags}"

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
