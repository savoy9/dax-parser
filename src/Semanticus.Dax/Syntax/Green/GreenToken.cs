namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// Positionless green token storing raw text and owned trivia, decoding delimited value text on demand
/// without reserving a per-token decoded-text field.
/// </summary>
internal class GreenToken : GreenNode
{
    private protected static readonly GreenTrivia[] NoTrivia = Array.Empty<GreenTrivia>();

    private protected GreenToken(
        SyntaxKind kind,
        string text,
        bool isMissing,
        IReadOnlyList<DaxDiagnostic>? diagnostics,
        bool isTerminated)
        : base(kind, diagnostics)
    {
        Text = text;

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
        var hasCustomValue = valueText is not null
            && !ReferenceEquals(valueText, text)
            && !string.Equals(valueText, DefaultDecode(kind, text, isTerminated), StringComparison.Ordinal);

        if (hasCustomValue)
            return new GreenCustomValueToken(kind, text, valueText!, isMissing, hasLeading ? leadingTrivia! : NoTrivia, hasTrailing ? trailingTrivia! : NoTrivia, diagnostics, onTriviaVisit, isTerminated);

        if (!hasLeading)
        {
            if (!hasTrailing)
                return new GreenToken(kind, text, isMissing, diagnostics, isTerminated);
            return new GreenTokenWithTrailingTrivia(kind, text, isMissing, trailingTrivia!, diagnostics, onTriviaVisit, isTerminated);
        }
        if (!hasTrailing)
            return new GreenTokenWithLeadingTrivia(kind, text, isMissing, leadingTrivia!, diagnostics, onTriviaVisit, isTerminated);
        return new GreenTokenWithTrivia(kind, text, isMissing, leadingTrivia!, trailingTrivia!, diagnostics, onTriviaVisit, isTerminated);
    }

    private static string DefaultDecode(SyntaxKind kind, string text, bool isTerminated)
        => kind is SyntaxKind.QuotedIdentifierToken
            or SyntaxKind.BracketedIdentifierToken
            or SyntaxKind.StringLiteralToken
            or SyntaxKind.DateLiteralToken
            ? ValueTextDecoder.Decode(kind, text, isTerminated)
            : text;

    internal string Text { get; }
    internal virtual string ValueText => DefaultDecode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
    private protected virtual string? RawValueText => null;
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
        => Create(Kind, Text, RawValueText, IsMissing, leading, trailing, Diagnostics, onTriviaVisit, (Flags & GreenFlags.Unterminated) == 0);

    private class GreenTokenWithTrailingTrivia : GreenToken
    {
        private readonly IReadOnlyList<GreenTrivia> _trailingTrivia;

        internal GreenTokenWithTrailingTrivia(
            SyntaxKind kind,
            string text,
            bool isMissing,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, diagnostics, isTerminated)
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

        private protected GreenTokenWithTrailingTrivia(GreenTokenWithTrailingTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _trailingTrivia = template._trailingTrivia;
        }

        internal override IReadOnlyList<GreenTrivia> TrailingTrivia => _trailingTrivia;
        internal override int TrailingTriviaWidth => FullWidth - Text.Length;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenTokenWithTrailingTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private class GreenTokenWithLeadingTrivia : GreenToken
    {
        private readonly IReadOnlyList<GreenTrivia> _leadingTrivia;

        internal GreenTokenWithLeadingTrivia(
            SyntaxKind kind,
            string text,
            bool isMissing,
            IReadOnlyList<GreenTrivia> leadingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, diagnostics, isTerminated)
        {
            _leadingTrivia = leadingTrivia;
            var width = text.Length;
            var flags = Flags;
            for (var i = 0; i < leadingTrivia.Count; i++)
            {
                var trivia = leadingTrivia[i];
                width += trivia.FullWidth;
                flags |= ChildFlags(trivia);
                onTriviaVisit?.Invoke();
            }
            FullWidth = width;
            Flags = flags;
        }

        private protected GreenTokenWithLeadingTrivia(GreenTokenWithLeadingTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _leadingTrivia = template._leadingTrivia;
        }

        internal override IReadOnlyList<GreenTrivia> LeadingTrivia => _leadingTrivia;
        internal override int LeadingTriviaWidth => FullWidth - Text.Length;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenTokenWithLeadingTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private class GreenTokenWithTrivia : GreenToken
    {
        private readonly IReadOnlyList<GreenTrivia> _leadingTrivia;
        private readonly IReadOnlyList<GreenTrivia> _trailingTrivia;

        internal GreenTokenWithTrivia(
            SyntaxKind kind,
            string text,
            bool isMissing,
            IReadOnlyList<GreenTrivia> leadingTrivia,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, diagnostics, isTerminated)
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

        private protected GreenTokenWithTrivia(GreenTokenWithTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _leadingTrivia = template._leadingTrivia;
            _trailingTrivia = template._trailingTrivia;
        }

        internal override IReadOnlyList<GreenTrivia> LeadingTrivia => _leadingTrivia;
        internal override IReadOnlyList<GreenTrivia> TrailingTrivia => _trailingTrivia;
        internal override int LeadingTriviaWidth
        {
            get
            {
                var leading = _leadingTrivia;
                if (leading is GreenTrivia[] arr)
                {
                    if (arr.Length == 1) return arr[0].FullWidth;
                    var sum = 0;
                    for (var i = 0; i < arr.Length; i++)
                        sum += arr[i].FullWidth;
                    return sum;
                }
                var width = 0;
                for (var i = 0; i < leading.Count; i++)
                    width += leading[i].FullWidth;
                return width;
            }
        }
        internal override int TrailingTriviaWidth => FullWidth - Text.Length - LeadingTriviaWidth;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenTokenWithTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private sealed class GreenCustomValueToken : GreenTokenWithTrivia
    {
        private readonly string _valueText;

        internal GreenCustomValueToken(
            SyntaxKind kind,
            string text,
            string valueText,
            bool isMissing,
            IReadOnlyList<GreenTrivia> leadingTrivia,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, leadingTrivia, trailingTrivia, diagnostics, onTriviaVisit, isTerminated)
        {
            _valueText = valueText;
        }

        private GreenCustomValueToken(GreenCustomValueToken template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _valueText = template._valueText;
        }

        internal override string ValueText => _valueText;
        private protected override string? RawValueText => _valueText;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenCustomValueToken(this, Concat(Diagnostics, diagnostics));
    }
}
