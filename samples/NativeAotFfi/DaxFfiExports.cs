using System.Runtime.InteropServices;
using System.Text;
using Semanticus.Dax.Syntax;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Samples.NativeAotFfi;

/// <summary>
/// Minimal C-ABI entry points compiled with .NET Native AOT (<c>NativeLib=Shared</c>)
/// so Python (<c>ctypes</c>), Spark workers, or C/Rust callers can parse DAX directly.
/// </summary>
public static unsafe class DaxFfiExports
{
    /// <summary>Parses UTF-8 DAX source and returns the number of syntax diagnostics, or -1 on invalid input.</summary>
    [UnmanagedCallersOnly(EntryPoint = "dax_parse_diagnostic_count")]
    public static int ParseDiagnosticCount(byte* utf8Ptr, int length, int sourceKind)
    {
        if (!TryParse(utf8Ptr, length, sourceKind, out _, out var tree)) return -1;
        return tree.GetDiagnostics().Count;
    }

    /// <summary>Parses UTF-8 DAX source and returns the number of syntax tokens, or -1 on invalid input.</summary>
    [UnmanagedCallersOnly(EntryPoint = "dax_parse_token_count")]
    public static int ParseTokenCount(byte* utf8Ptr, int length, int sourceKind)
    {
        if (!TryParse(utf8Ptr, length, sourceKind, out _, out var tree)) return -1;
        var count = 0;
        foreach (var _ in tree.Root.DescendantTokens()) count++;
        return count;
    }

    /// <summary>Returns 1 when lossless round-trip matches the input byte-for-byte, 0 otherwise, or -1 on invalid input.</summary>
    [UnmanagedCallersOnly(EntryPoint = "dax_parse_roundtrip_ok")]
    public static int ParseRoundTripOk(byte* utf8Ptr, int length, int sourceKind)
    {
        if (!TryParse(utf8Ptr, length, sourceKind, out var source, out var tree)) return -1;
        return string.Equals(source, tree.Root.ToFullString(), StringComparison.Ordinal) ? 1 : 0;
    }

    /// <summary>Returns the number of function call expressions in the parsed syntax tree, or -1 on invalid input.</summary>
    [UnmanagedCallersOnly(EntryPoint = "dax_parse_function_call_count")]
    public static int ParseFunctionCallCount(byte* utf8Ptr, int length, int sourceKind)
    {
        if (!TryParse(utf8Ptr, length, sourceKind, out _, out var tree)) return -1;
        var count = 0;
        foreach (var _ in tree.Root.GetFunctionCalls()) count++;
        return count;
    }

    private static bool TryParse(byte* utf8Ptr, int length, int sourceKind, out string source, out DaxSyntaxTree tree)
    {
        if (utf8Ptr == null || length < 0)
        {
            source = string.Empty;
            tree = null!;
            return false;
        }

        var kind = sourceKind switch
        {
            0 => DaxSourceKind.Expression,
            1 => DaxSourceKind.Query,
            2 => DaxSourceKind.UdfBody,
            3 => DaxSourceKind.VisualCalculation,
            _ => (DaxSourceKind)(-1)
        };
        if ((int)kind < 0)
        {
            source = string.Empty;
            tree = null!;
            return false;
        }

        source = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(utf8Ptr, length));
        tree = DaxSyntaxTree.Parse(DaxSourceText.From(source), new DaxParseOptions { SourceKind = kind });
        return true;
    }
}
