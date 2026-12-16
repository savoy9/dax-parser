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
        => new Parsing.Parser(text, options, cancellationToken, checkpointObserver, materializationCheckpointObserver).ParseRoot();

    internal static int ParseRootAndReportFinalDepth(DaxSourceText text, DaxParseOptions options)
    {
        var parser = new Parsing.Parser(text, options, CancellationToken.None, null);
        parser.ParseRoot();
        return parser.FinalNestingDepth;
    }
}
