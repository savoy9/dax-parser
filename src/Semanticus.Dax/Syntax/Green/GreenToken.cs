namespace Semanticus.Dax.Syntax.Green;

/// <summary>
/// Positionless green token storing raw text, optional lazy decoded value text, and owned trivia.
/// Bare non-decoded tokens carry zero trivia fields and no decoded-text slot; trailing-only, full-trivia,
/// and decoded-text tokens use compact specialized subclasses.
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
        var needsDecode = valueText is null || !ReferenceEquals(valueText, text);

        if (!needsDecode)
        {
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

        if (!hasLeading)
        {
            if (!hasTrailing)
                return new GreenDecodedToken(kind, text, valueText, isMissing, diagnostics, isTerminated);
            return new GreenDecodedTokenWithTrailingTrivia(kind, text, valueText, isMissing, trailingTrivia!, diagnostics, onTriviaVisit, isTerminated);
        }
        if (!hasTrailing)
            return new GreenDecodedTokenWithLeadingTrivia(kind, text, valueText, isMissing, leadingTrivia!, diagnostics, onTriviaVisit, isTerminated);
        return new GreenDecodedTokenWithTrivia(kind, text, valueText, isMissing, leadingTrivia!, trailingTrivia!, diagnostics, onTriviaVisit, isTerminated);
    }

    internal string Text { get; }
    internal virtual string ValueText => Text;
    private protected virtual string? RawValueText => Text;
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
        private readonly int _leadingTriviaWidth;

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

        private protected GreenTokenWithTrivia(GreenTokenWithTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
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

    private sealed class GreenDecodedToken : GreenToken
    {
        private string? _valueText;

        internal GreenDecodedToken(
            SyntaxKind kind,
            string text,
            string? valueText,
            bool isMissing,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            bool isTerminated)
            : base(kind, text, isMissing, diagnostics, isTerminated)
        {
            _valueText = valueText;
        }

        private GreenDecodedToken(GreenDecodedToken template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _valueText = template._valueText;
        }

        internal override string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
        private protected override string? RawValueText => _valueText;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenDecodedToken(this, Concat(Diagnostics, diagnostics));
    }

    private sealed class GreenDecodedTokenWithTrailingTrivia : GreenTokenWithTrailingTrivia
    {
        private string? _valueText;

        internal GreenDecodedTokenWithTrailingTrivia(
            SyntaxKind kind,
            string text,
            string? valueText,
            bool isMissing,
            IReadOnlyList<GreenTrivia> trailingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, trailingTrivia, diagnostics, onTriviaVisit, isTerminated)
        {
            _valueText = valueText;
        }

        private GreenDecodedTokenWithTrailingTrivia(GreenDecodedTokenWithTrailingTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _valueText = template._valueText;
        }

        internal override string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
        private protected override string? RawValueText => _valueText;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenDecodedTokenWithTrailingTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private sealed class GreenDecodedTokenWithLeadingTrivia : GreenTokenWithLeadingTrivia
    {
        private string? _valueText;

        internal GreenDecodedTokenWithLeadingTrivia(
            SyntaxKind kind,
            string text,
            string? valueText,
            bool isMissing,
            IReadOnlyList<GreenTrivia> leadingTrivia,
            IReadOnlyList<DaxDiagnostic>? diagnostics,
            Action? onTriviaVisit,
            bool isTerminated)
            : base(kind, text, isMissing, leadingTrivia, diagnostics, onTriviaVisit, isTerminated)
        {
            _valueText = valueText;
        }

        private GreenDecodedTokenWithLeadingTrivia(GreenDecodedTokenWithLeadingTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _valueText = template._valueText;
        }

        internal override string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
        private protected override string? RawValueText => _valueText;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenDecodedTokenWithLeadingTrivia(this, Concat(Diagnostics, diagnostics));
    }

    private sealed class GreenDecodedTokenWithTrivia : GreenTokenWithTrivia
    {
        private string? _valueText;

        internal GreenDecodedTokenWithTrivia(
            SyntaxKind kind,
            string text,
            string? valueText,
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

        private GreenDecodedTokenWithTrivia(GreenDecodedTokenWithTrivia template, IReadOnlyList<DaxDiagnostic>? diagnostics)
            : base(template, diagnostics)
        {
            _valueText = template._valueText;
        }

        internal override string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, (Flags & GreenFlags.Unterminated) == 0);
        private protected override string? RawValueText => _valueText;

        internal override GreenNode WithAdditionalDiagnostics(params DaxDiagnostic[] diagnostics)
            => new GreenDecodedTokenWithTrivia(this, Concat(Diagnostics, diagnostics));
    }
}
