using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// A token in the red syntax tree.
///
/// <para>
/// A default <c>SyntaxToken</c> is not a tree token. Its <see cref="Kind"/> is
/// <see cref="SyntaxKind.None"/>, its <see cref="IsMissing"/> is false, it has no position and no width,
/// and it is never yielded by <c>ChildNodesAndTokens()</c>, <c>DescendantTokens()</c>, or any walk. It is
/// the signal an accessor returns for an optional token child that is absent.
/// </para>
/// <para>
/// A required-but-absent token is a real, enumerated, zero-width token with
/// <see cref="IsMissing"/> true and a <c>DAXP</c> diagnostic. Absence is not recovery; a missing
/// token is.
/// </para>
/// </summary>
public readonly struct SyntaxToken : IEquatable<SyntaxToken>
{
    internal readonly GreenToken? Green;
    private readonly DaxSyntaxTree? _tree;

    internal SyntaxToken(GreenToken? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree)
    {
        Green = green;
        Parent = parent;
        Position = position;
        _tree = tree;
    }

    /// <summary>Provenance for structured trivia materialization; null on a detached token.</summary>
    internal DaxSyntaxTree? Tree => _tree;

    public SyntaxKind Kind => Green?.Kind ?? SyntaxKind.None;

    public SyntaxNode? Parent { get; }

    /// <summary>Absolute offset of <see cref="FullSpan"/>. Zero for a default token, which has no position.</summary>
    public int Position { get; }

    /// <summary>The token's raw text only, excluding its trivia.</summary>
    public TextSpan Span => new(Position + (Green?.LeadingTriviaWidth ?? 0), Green?.Text.Length ?? 0);

    public TextSpan FullSpan => new(Position, Green?.FullWidth ?? 0);

    /// <summary>Exact source spelling. Empty for a missing token, for EOF, and for a default token.</summary>
    public string Text => Green?.Text ?? string.Empty;

    /// <summary>Decoded convenience text. It never replaces <see cref="Text"/> in the tree.</summary>
    public string ValueText => Green?.ValueText ?? string.Empty;

    public bool IsMissing => Green?.IsMissing ?? false;

    public bool ContainsDiagnostics => Green?.ContainsDiagnostics ?? false;

    public bool HasLeadingTrivia => Green is { LeadingTrivia.Count: > 0 };

    public bool HasTrailingTrivia => Green is { TrailingTrivia.Count: > 0 };

    public SyntaxTriviaList LeadingTrivia
        => Green is null ? default : new SyntaxTriviaList(Green.LeadingTrivia, this, Position, _tree);

    public SyntaxTriviaList TrailingTrivia
        => Green is null
            ? default
            : new SyntaxTriviaList(Green.TrailingTrivia, this, Position + Green.LeadingTriviaWidth + Green.Text.Length, _tree);

    public IReadOnlyList<DaxDiagnostic> GetDiagnostics()
    {
        if (Green is not { ContainsDiagnostics: true }) return Array.Empty<DaxDiagnostic>();
        var collected = new List<DaxDiagnostic>();
        DiagnosticCollector.Collect(Green, collected);
        return DiagnosticCollector.Sorted(collected);
    }

    /// <summary>
    /// Returns the next token in source order within the syntax tree, or a default <see cref="SyntaxToken"/>
    /// when this token is the last token or is detached. Runs iteratively (stack-safe at arbitrary depth).
    /// </summary>
    public SyntaxToken GetNextToken(bool includeZeroWidth = false)
        => Green is null || Parent is null ? default : Parent.GetAdjacentToken(Green, Position, forward: true, includeZeroWidth);

    /// <summary>
    /// Returns the previous token in source order within the syntax tree, or a default <see cref="SyntaxToken"/>
    /// when this token is the first token or is detached. Runs iteratively (stack-safe at arbitrary depth).
    /// </summary>
    public SyntaxToken GetPreviousToken(bool includeZeroWidth = false)
        => Green is null || Parent is null ? default : Parent.GetAdjacentToken(Green, Position, forward: false, includeZeroWidth);

    /// <summary>
    /// A DETACHED copy carrying different leading trivia: it has no parent and no position until it is put
    /// back into a tree through <c>Update</c>/<c>WithX</c>. Returns a default token unchanged, because a
    /// default token is not a tree token and cannot own trivia.
    /// </summary>
    public SyntaxToken WithLeadingTrivia(IEnumerable<SyntaxTrivia> trivia)
        => Green is null ? this : new SyntaxToken(Green.WithTrivia(ToGreen(trivia), Green.TrailingTrivia), null, 0, _tree);

    /// <summary>Returns a detached copy carrying the specified leading trivia items.</summary>
    public SyntaxToken WithLeadingTrivia(params SyntaxTrivia[] trivia)
        => WithLeadingTrivia((IEnumerable<SyntaxTrivia>)trivia);

    public SyntaxToken WithTrailingTrivia(IEnumerable<SyntaxTrivia> trivia)
        => Green is null ? this : new SyntaxToken(Green.WithTrivia(Green.LeadingTrivia, ToGreen(trivia)), null, 0, _tree);

    /// <summary>Returns a detached copy carrying the specified trailing trivia items.</summary>
    public SyntaxToken WithTrailingTrivia(params SyntaxTrivia[] trivia)
        => WithTrailingTrivia((IEnumerable<SyntaxTrivia>)trivia);

    /// <summary>Returns a detached copy with all leading and trailing trivia removed.</summary>
    public SyntaxToken WithoutTrivia()
        => Green is null ? this : new SyntaxToken(Green.WithTrivia(Array.Empty<GreenTrivia>(), Array.Empty<GreenTrivia>()), null, 0, _tree);

    /// <summary>
    /// Returns a detached copy with updated source text while preserving kind, leading trivia, and trailing trivia.
    /// </summary>
    public SyntaxToken WithText(string text, string? valueText = null)
        => Green is null ? this : WithKindAndText(Green.Kind, text, valueText);

    /// <summary>
    /// Returns a detached copy with updated syntax kind and source text while preserving leading and trailing trivia.
    /// </summary>
    public SyntaxToken WithKindAndText(SyntaxKind kind, string text, string? valueText = null)
    {
        if (Green is null) return this;
        if (text is null) throw new ArgumentNullException(nameof(text));

        var replacement = GreenToken.Create(
            kind,
            text,
            valueText ?? text,
            isMissing: false,
            leadingTrivia: Green.LeadingTrivia,
            trailingTrivia: Green.TrailingTrivia,
            diagnostics: null);
        return new SyntaxToken(replacement, null, 0, _tree);
    }

    /// <summary>
    /// Returns <c>true</c> if this token and <paramref name="other"/> have the same syntax kind, missing flag,
    /// and source text (optionally ignoring leading and trailing trivia when <paramref name="ignoreTrivia"/> is <c>true</c>).
    /// </summary>
    public bool IsEquivalentTo(SyntaxToken other, bool ignoreTrivia = true)
    {
        if (ReferenceEquals(Green, other.Green)) return true;
        if (Green is null || other.Green is null) return false;
        return SyntaxNode.AreGreenNodesEquivalent(Green, other.Green, ignoreTrivia);
    }

    public string ToFullString() => Green?.ToFullString() ?? string.Empty;

    public override string ToString() => Text;

    public bool Equals(SyntaxToken other)
        => ReferenceEquals(Green, other.Green) && ReferenceEquals(Parent, other.Parent) && Position == other.Position;

    public override bool Equals(object? obj) => obj is SyntaxToken other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Green, Parent, Position);

    public static bool operator ==(SyntaxToken left, SyntaxToken right) => left.Equals(right);

    public static bool operator !=(SyntaxToken left, SyntaxToken right) => !left.Equals(right);

    private static GreenTrivia[] ToGreen(IEnumerable<SyntaxTrivia> trivia)
    {
        if (trivia is null) throw new ArgumentNullException(nameof(trivia));
        var list = new List<GreenTrivia>();
        foreach (var item in trivia)
        {
            if (item.Green is null) throw new ArgumentException("A default SyntaxTrivia cannot be attached to a token.", nameof(trivia));
            list.Add(item.Green);
        }
        return list.ToArray();
    }
}
