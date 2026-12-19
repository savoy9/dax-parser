using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>Internal parser entrypoints and test seams.</summary>
internal static class DaxParser
{
    internal static GreenSyntaxNode ParseRoot(DaxSourceText text, DaxParseOptions options, CancellationToken cancellationToken)
        => ParseRootCore(text, options, cancellationToken, null);

    internal static GreenSyntaxNode ParseRootCore(
        DaxSourceText text,
        DaxParseOptions options,
        CancellationToken cancellationToken,
        Action<int>? checkpointObserver,
        Action<int>? materializationCheckpointObserver = null)
    {
        using var parser = Parsing.Parser.Rent(text, options, cancellationToken, checkpointObserver, materializationCheckpointObserver);
        return parser.ParseRoot();
    }

    internal static int ParseRootAndReportFinalDepth(DaxSourceText text, DaxParseOptions options)
    {
        using var parser = Parsing.Parser.Rent(text, options, CancellationToken.None, null);
        parser.ParseRoot();
        return parser.FinalNestingDepth;
    }
}
