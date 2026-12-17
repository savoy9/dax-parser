namespace Semanticus.Dax.Syntax.Green;

/// <summary>Positionless green token storing raw text, lazy decoded value text, and owned trivia.</summary>
internal sealed class GreenToken : GreenNode
{
    private static readonly GreenTrivia[] NoTrivia = Array.Empty<GreenTrivia>();

    private string? _valueText;

    internal GreenToken(
        SyntaxKind kind,
        string text,
        string? valueText,
        bool isMissing = false,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null,
        bool isTerminated = true)
        : base(kind, diagnostics)
    {
        Text = text;
        _valueText = valueText;
        IsMissing = isMissing;
        LeadingTrivia = leadingTrivia ?? NoTrivia;
        TrailingTrivia = trailingTrivia ?? NoTrivia;

        var flags = FlagsFor(diagnostics);
        if (isMissing) flags |= GreenFlags.Missing;
        if (kind == SyntaxKind.BadToken) flags |= GreenFlags.BadToken;
        if (!isTerminated) flags |= GreenFlags.Unterminated;

        var width = text.Length;
        for (var i = 0; i < LeadingTrivia.Count; i++)
        {
            var trivia = LeadingTrivia[i];
            width += trivia.FullWidth;
            flags |= trivia.Flags;
            onTriviaVisit?.Invoke();
        }
        LeadingTriviaWidth = width - text.Length;
        for (var i = 0; i < TrailingTrivia.Count; i++)
        {
            var trivia = TrailingTrivia[i];
            width += trivia.FullWidth;
            flags |= trivia.Flags;
            onTriviaVisit?.Invoke();
        }
        TrailingTriviaWidth = width - text.Length - LeadingTriviaWidth;

        FullWidth = width;
        Flags = flags;
    }

    private GreenToken(GreenToken template, IReadOnlyList<DaxDiagnostic>? diagnostics)
        : base(template.Kind, diagnostics)
    {
        Text = template.Text;
        _valueText = template._valueText;
        IsMissing = template.IsMissing;
        LeadingTrivia = template.LeadingTrivia;
        TrailingTrivia = template.TrailingTrivia;
        LeadingTriviaWidth = template.LeadingTriviaWidth;
        TrailingTriviaWidth = template.TrailingTriviaWidth;
        FullWidth = template.FullWidth;
        Flags = (template.Flags & ~GreenFlags.Diagnostics) | FlagsFor(diagnostics);
    }

    internal string Text { get; }
    internal string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
    internal bool IsMissing { get; }
    internal IReadOnlyList<GreenTrivia> LeadingTrivia { get; }
    internal IReadOnlyList<GreenTrivia> TrailingTrivia { get; }
    internal int LeadingTriviaWidth { get; }
    internal int TrailingTriviaWidth { get; }

    internal override bool IsToken => true;
    internal override int SlotCount => 0;
    internal override GreenNode? GetSlot(int index) => null;

    internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
        => new GreenToken(this, Concat(Diagnostics, diagnostics));

    internal GreenToken WithTrivia(IReadOnlyList<GreenTrivia>? leading, IReadOnlyList<GreenTrivia>? trailing, Action? onTriviaVisit = null)
        => new(Kind, Text, _valueText, IsMissing, leading, trailing, Diagnostics, onTriviaVisit, (Flags & GreenFlags.Unterminated) == 0);
}
