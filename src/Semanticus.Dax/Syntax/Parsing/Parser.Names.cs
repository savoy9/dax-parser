using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

internal sealed partial class Parser
{
    // TOTAL keeps its lexical kind even when used as a name rather than a visual clause.
    private static bool IsBareIdentifier(SyntaxKind kind)
        => kind is SyntaxKind.IdentifierToken or SyntaxKind.TotalKeyword;

    private static bool IsNamePart(SyntaxKind kind)
        => IsBareIdentifier(kind) || kind is SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken or SyntaxKind.DotToken;

    private GreenToken? TryParseDeclarationName(string keywordDiagnostic)
    {
        if (IsBareIdentifier(CurrentKind))
            return PeekKind(1) == SyntaxKind.DotToken ? null : Eat();

        if (!DaxSyntaxFacts.IsKeyword(CurrentKind)) return null;
        var span = CurrentSpan;
        return (GreenToken)Eat().WithAdditionalDiagnostics(Diagnostic(keywordDiagnostic, span));
    }

    private GreenSyntaxNode ParseNameOrCall()
    {
        var name = ParseName(out var isDotted, out var nameSpan);

        if (CurrentKind == SyntaxKind.BracketedIdentifierToken)
        {
            if (isDotted)
                name = WithDiagnostic(name, DaxParserDiagnosticCodes.DottedNameCannotQualify, nameSpan);

            return GreenFactory.Node(SyntaxKind.QualifiedName, name, GreenFactory.Node(SyntaxKind.BracketedName, Eat()));
        }

        if (CurrentKind == SyntaxKind.OpenParenToken)
        {
            if (name.Kind is SyntaxKind.QuotedName or SyntaxKind.BracketedName)
                name = WithDiagnostic(name, DaxParserDiagnosticCodes.NotCallable, nameSpan);

            return GreenFactory.Node(SyntaxKind.CallExpression, name, ParseArgumentList());
        }

        if (isDotted)
            name = WithDiagnostic(name, DaxParserDiagnosticCodes.DottedNameNotCallable, nameSpan);

        return name;
    }

    private GreenSyntaxNode ParseName(out bool isDotted, out TextSpan span)
    {
        var start = CurrentSpan.Start;
        isDotted = false;

        switch (CurrentKind)
        {
            case SyntaxKind.QuotedIdentifierToken:
            {
                var token = Eat();
                span = TextSpan.FromBounds(start, _lastAcceptedEnd);
                return GreenFactory.Node(SyntaxKind.QuotedName, token);
            }

            case SyntaxKind.BracketedIdentifierToken:
            {
                var token = Eat();
                span = TextSpan.FromBounds(start, _lastAcceptedEnd);
                return GreenFactory.Node(SyntaxKind.BracketedName, token);
            }
        }

        var first = GreenFactory.Node(SyntaxKind.IdentifierName, CurrentKind == SyntaxKind.DotToken
            ? InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.EmptyDottedSegment)
            : Eat());

        if (CurrentKind != SyntaxKind.DotToken)
        {
            span = TextSpan.FromBounds(start, _lastAcceptedEnd >= 0 ? _lastAcceptedEnd : start);
            return first;
        }

        isDotted = true;
        var scratch = Scratch;
        var mark = scratch.Count;
        try
        {
            scratch.Add(first);
            while (CurrentKind == SyntaxKind.DotToken)
            {
                scratch.Add(Eat());
                var isSegment = CurrentKind == SyntaxKind.IdentifierToken ||
                    (CurrentKind == SyntaxKind.TotalKeyword && !IsQueryTopLevelBoundary(CurrentKind));
                scratch.Add(GreenFactory.Node(SyntaxKind.IdentifierName, isSegment
                    ? Eat()
                    : InsertMissingToken(SyntaxKind.IdentifierToken, DaxParserDiagnosticCodes.EmptyDottedSegment)));
            }

            span = TextSpan.FromBounds(start, _lastAcceptedEnd >= 0 ? _lastAcceptedEnd : start);
            return GreenFactory.Node(SyntaxKind.DottedName, FinishScratchList(mark));
        }
        catch
        {
            if (scratch.Count > mark) scratch.RemoveRange(mark, scratch.Count - mark);
            throw;
        }
    }
}
