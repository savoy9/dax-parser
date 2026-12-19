namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// A green trivia item. Ordinary trivia stores raw text; structured trivia
/// (<see cref="SyntaxKind.SkippedTokensTrivia"/>) stores its <see cref="GreenNode"/> structure
/// in the same payload slot so ordinary trivia carries zero extra fields.
/// </summary>
internal sealed class GreenTrivia : GreenNode
{
    private readonly object _payload;

    internal GreenTrivia(SyntaxKind kind, string text, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _payload = text;
        FullWidth = text.Length;
        Flags = FlagsFor(diagnostics);
    }

    /// <summary>Structured trivia. The text is derived from the structure and is never stored twice.</summary>
    internal GreenTrivia(SyntaxKind kind, GreenNode structure, IReadOnlyList<DaxDiagnostic>? diagnostics = null)
        : base(kind, diagnostics)
    {
        _payload = structure;
        FullWidth = structure.FullWidth;
        Flags = FlagsFor(diagnostics) | ChildFlags(structure) | GreenFlags.StructuredTrivia;
        if (kind == SyntaxKind.SkippedTokensTrivia) Flags |= GreenFlags.Skipped;
    }

    internal GreenNode? Structure => _payload as GreenNode;

    internal bool HasStructure => _payload is GreenNode;

    internal string Text => _payload as string ?? ((GreenNode)_payload).ToFullString();

    internal override bool IsTrivia => true;
    internal override int SlotCount => 0;
    internal override GreenNode? GetSlot(int index) => null;

    internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
        => _payload is GreenNode structure
            ? new GreenTrivia(Kind, structure, Concat(Diagnostics, diagnostics))
            : new GreenTrivia(Kind, (string)_payload, Concat(Diagnostics, diagnostics));
}
