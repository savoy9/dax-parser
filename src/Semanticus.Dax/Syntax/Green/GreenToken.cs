namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// Positionless green token storing raw text, lazy decoded value text, and owned trivia.
/// Bare tokens carry zero trivia fields; trailing-only and full-trivia tokens use compact subclasses.
/// </summary>
internal class GreenToken : GreenNode
{
    private protected static readonly GreenTrivia[] NoTrivia = Array.Empty<GreenTrivia>();

    private string? _valueText;

    private protected GreenToken(
        SyntaxKind kind,
        string text,
        string? valueText,
        bool isMissing,
        IReadOnlyList<DaxDiagnostic>? diagnostics,
        bool isTerminated)
        : base(kind, diagnostics)
    {
        Text = text;
        _valueText = valueText;

        var flags = FlagsFor(diagnostics);
        if (isMissing) flags |= GreenFlags.Missing;
        if (kind == SyntaxKind.BadToken) flags |= GreenFlags.BadToken;
        if (!isTerminated) flags |= GreenFlags.Unterminated;

        FullWidth = text.Length;
        Flags = flags;
    }

    private protected GreenToken(GreenToken template, IReadOnlyList<DaxDiagnostic>? diagnostics)
        : base(template.Kind, diagnostics)
    {
        Text = template.Text;
        _valueText = template._valueText;
        FullWidth = template.FullWidth;
        Flags = (template.Flags & ~GreenFlags.OwnDiagnostics) | FlagsFor(diagnostics);
    }

    internal static GreenToken Create(
        SyntaxKind kind,
        string text,
        string? valueText,
        bool isMissing = false,
        IReadOnlyList<GreenTrivia>? leadingTrivia = null,
        IReadOnlyList<GreenTrivia>? trailingTrivia = null,
        IReadOnlyList<DaxDiagnostic>? diagnostics = null,
        Action? onTriviaVisit = null,
        bool isTerminated = true)
    {
        var hasLeading = leadingTrivia is { Count: > 0 };
        var hasTrailing = trailingTrivia is { Count: > 0 };
        if (!hasLeading)
        {
            if (!hasTrailing)
                return new GreenToken(kind, text, valueText, isMissing, diagnostics, isTerminated);
            return new GreenTokenWithTrailingTrivia(kind, text, valueText, isMissing, trailingTrivia!, diagnostics, onTriviaVisit, isTerminated);
        }
        return new GreenTokenWithTrivia(kind, text, valueText, isMissing, leadingTrivia!, hasTrailing ? trailingTrivia! : NoTrivia, diagnostics, onTriviaVisit, isTerminated);
    }

    internal string Text { get; }
    internal string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
    internal bool IsMissing => (Flags & GreenFlags.Missing) != 0;
    internal virtual IReadOnlyList<GreenTrivia> LeadingTrivia => NoTrivia;
    internal virtual IReadOnlyList<GreenTrivia> TrailingTrivia => NoTrivia;
    internal virtual int LeadingTriviaWidth => 0;
    internal virtual int TrailingTriviaWidth => 0;

    internal override bool IsToken => true;
    internal override int SlotCount => 0;
    internal override GreenNode? GetSlot(int index) => null;

    internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
        => new GreenToken(this, Concat(Diagnostics, diagnostics));

    internal GreenToken WithTrivia(IReadOnlyList<GreenTrivia>? leading, IReadOnlyList<GreenTrivia>? trailing, Action? onTriviaVisit = null)
        => Create(Kind, Text, _valueText, IsMissing, leading, trailing, Diagnostics, onTriviaVisit, (Flags & GreenFlags.Unterminated) == 0);

    private sealed class GreenTokenWithTrailingTrivia : GreenToken
    {
        private readonly IReadOnlyList<GreenTrivia> _trailingTrivia;

        internal GreenTokenWithTrailingTrivia(
            SyntaxKind kind,
            string text,
            string? valueText,
            bool isMissing,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, valueText, isMissing, diagnostics, isTerminated)
        {
            _trailingTrivia = trailingTrivia;
            var width = text.Length;
            var flags = Flags;
            for (var i = 0; i < trailingTrivia.Count; i++)
            {
                var trivia = trailingTrivia[i];
                width += trivia.FullWidth;
                flags |= ChildFlags(trivia);
                onTriviaVisit?.Invoke();
            }
            FullWidth = width;
            Flags = flags;
        }

        private GreenTokenWithTrailingTrivia(GreenTokenWithTrailingTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _trailingTrivia = template._trailingTrivia;
        }

        internal override IReadOnlyList<GreenTrivia> TrailingTrivia => _trailingTrivia;
        internal override int TrailingTriviaWidth => FullWidth - Text.Length;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenTokenWithTrailingTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private sealed class GreenTokenWithTrivia : GreenToken
    {
        private readonly IReadOnlyList<GreenTrivia> _leadingTrivia;
        private readonly IReadOnlyList<GreenTrivia> _trailingTrivia;
        private readonly int _leadingTriviaWidth;

        internal GreenTokenWithTrivia(
            SyntaxKind kind,
            string text,
            string? valueText,
            bool isMissing,
            IReadOnlyList<GreenTrivia> leadingTrivia,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, valueText, isMissing, diagnostics, isTerminated)
        {
            _leadingTrivia = leadingTrivia;
            _trailingTrivia = trailingTrivia;
            var width = text.Length;
            var flags = Flags;
            for (var i = 0; i < leadingTrivia.Count; i++)
            {
                var trivia = leadingTrivia[i];
                width += trivia.FullWidth;
                flags |= ChildFlags(trivia);
                onTriviaVisit?.Invoke();
            }
            _leadingTriviaWidth = width - text.Length;
            for (var i = 0; i < trailingTrivia.Count; i++)
            {
                var trivia = trailingTrivia[i];
                width += trivia.FullWidth;
                flags |= ChildFlags(trivia);
                onTriviaVisit?.Invoke();
            }
            FullWidth = width;
            Flags = flags;
        }

        private GreenTokenWithTrivia(GreenTokenWithTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _leadingTrivia = template._leadingTrivia;
            _trailingTrivia = template._trailingTrivia;
            _leadingTriviaWidth = template._leadingTriviaWidth;
        }

        internal override IReadOnlyList<GreenTrivia> LeadingTrivia => _leadingTrivia;
        internal override IReadOnlyList<GreenTrivia> TrailingTrivia => _trailingTrivia;
        internal override int LeadingTriviaWidth => _leadingTriviaWidth;
        internal override int TrailingTriviaWidth => FullWidth - Text.Length - _leadingTriviaWidth;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenTokenWithTrivia(this, Concat(Diagnostics, diagnostics));
    }
}
