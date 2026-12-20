using Semanticus.Dax.Syntax;

namespace Semanticus.Dax.Text;

/// <summary>
/// A lossless source-text replacement applied to a <see cref="DaxSourceText"/> via
/// <see cref="DaxSourceText.WithEdits(ReadOnlySpan{DaxTextEdit})"/> or
/// <see cref="DaxSourceText.ApplyEdits(ReadOnlySpan{DaxTextEdit})"/>.
/// Replacing a node's or token's <see cref="SyntaxNode.Span"/> automatically preserves
/// surrounding whitespace, comments, and formatting without cloning the syntax tree.
/// </summary>
public readonly record struct DaxTextEdit
{
    public DaxTextEdit(TextSpan span, string newText)
    {
        Span = span;
        NewText = newText ?? throw new ArgumentNullException(nameof(newText));
    }

    public TextSpan Span { get; }
    public string NewText { get; }

    public static DaxTextEdit Replace(TextSpan span, string newText) => new(span, newText);
    public static DaxTextEdit Replace(SyntaxNode node, string newText)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new(node.Span, newText);
    }

    public static DaxTextEdit Replace(SyntaxToken token, string newText) => new(token.Span, newText);
    public static DaxTextEdit Insert(int position, string text) => new(new TextSpan(position, 0), text);
    public static DaxTextEdit Delete(TextSpan span) => new(span, string.Empty);
}
