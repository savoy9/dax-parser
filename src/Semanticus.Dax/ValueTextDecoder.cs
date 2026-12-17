using System.Text;
using Semanticus.Dax.Syntax;

namespace Semanticus.Dax;

/// <summary>
/// Pure decoding table over (kind, raw text, terminated). Never touches source or spans.
/// </summary>
internal static class ValueTextDecoder
{
    public static string Decode(DaxTokenKind kind, string raw, bool isTerminated) => kind switch
    {
        DaxTokenKind.EndOfFileToken => string.Empty,
        DaxTokenKind.QuotedIdentifierToken => Delimited(raw, openLen: 1, esc: '\'', isTerminated),
        DaxTokenKind.BracketedIdentifierToken => Delimited(raw, openLen: 1, esc: ']', isTerminated),
        DaxTokenKind.StringLiteralToken => Delimited(raw, openLen: 1, esc: '"', isTerminated),
        DaxTokenKind.DateLiteralToken => Delimited(raw, openLen: 3, esc: '"', isTerminated),
        _ => raw,
    };

    public static string Decode(SyntaxKind kind, string raw, bool isTerminated) => kind switch
    {
        SyntaxKind.EndOfFileToken => string.Empty,
        SyntaxKind.QuotedIdentifierToken => Delimited(raw, openLen: 1, esc: '\'', isTerminated),
        SyntaxKind.BracketedIdentifierToken => Delimited(raw, openLen: 1, esc: ']', isTerminated),
        SyntaxKind.StringLiteralToken => Delimited(raw, openLen: 1, esc: '"', isTerminated),
        SyntaxKind.DateLiteralToken => Delimited(raw, openLen: 3, esc: '"', isTerminated),
        _ => raw,
    };

    private static string Delimited(string raw, int openLen, char esc, bool isTerminated)
    {
        var start = Math.Min(openLen, raw.Length);
        var end = raw.Length - (isTerminated && raw.Length > start ? 1 : 0);
        if (end <= start) return string.Empty;

        var slice = raw.AsSpan(start, end - start);
        if (slice.IndexOf(esc) < 0) return raw.Substring(start, end - start);

        var sb = new StringBuilder(slice.Length);
        for (var i = 0; i < slice.Length; i++)
        {
            var c = slice[i];
            sb.Append(c);
            if (c == esc && i + 1 < slice.Length && slice[i + 1] == esc) i++;
        }
        return sb.ToString();
    }
}
