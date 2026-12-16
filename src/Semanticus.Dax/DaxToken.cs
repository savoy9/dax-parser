using Semanticus.Dax.Text;

namespace Semanticus.Dax;

/// <summary>
/// One lexical token. Raw <see cref="Text"/> is the exact source slice; <see cref="ValueText"/> is lazy
/// decoded convenience data. Every token carries leading and trailing trivia.
/// </summary>
public sealed class DaxToken
{
    private static readonly IReadOnlyList<DaxTrivia> Empty = Array.Empty<DaxTrivia>();

    private readonly DaxSourceText _source;
    private string? _text;
    private string? _valueText;

    internal DaxToken(
        DaxSourceText source,
        DaxTokenKind kind,
        TextSpan span,
        bool isTerminated,
        IReadOnlyList<DaxTrivia>? leadingTrivia = null,
        IReadOnlyList<DaxTrivia>? trailingTrivia = null,
        bool isTerminalRecovery = false)
    {
        _source = source;
        Kind = kind;
        Span = span;
        IsTerminated = isTerminated;
        LeadingTrivia = leadingTrivia ?? Empty;
        TrailingTrivia = trailingTrivia ?? Empty;
        IsTerminalRecovery = isTerminalRecovery;
    }

    public DaxTokenKind Kind { get; }
    public TextSpan Span { get; }
    public bool IsTerminated { get; }
    public IReadOnlyList<DaxTrivia> LeadingTrivia { get; }
    public IReadOnlyList<DaxTrivia> TrailingTrivia { get; }
    internal bool IsTerminalRecovery { get; }

    /// <summary>Exact source spelling. Cached; fixed punctuation/operators reuse interned literals.</summary>
    public string Text => _text ??= FixedTokenText(Kind) ?? _source.ToString(Span);

    /// <summary>Decoded convenience text. Computed once and cached.</summary>
    public string ValueText => _valueText ??= ValueTextDecoder.Decode(Kind, Text, IsTerminated);

    public override string ToString() => $"{Kind} {Span} \"{Text}\"";

    internal static string? FixedTokenText(DaxTokenKind kind) => kind switch
    {
        DaxTokenKind.EndOfFileToken => string.Empty,
        DaxTokenKind.OpenParenToken => "(",
        DaxTokenKind.CloseParenToken => ")",
        DaxTokenKind.OpenBraceToken => "{",
        DaxTokenKind.CloseBraceToken => "}",
        DaxTokenKind.CommaToken => ",",
        DaxTokenKind.DotToken => ".",
        DaxTokenKind.AtToken => "@",
        DaxTokenKind.ColonToken => ":",
        DaxTokenKind.PlusToken => "+",
        DaxTokenKind.MinusToken => "-",
        DaxTokenKind.StarToken => "*",
        DaxTokenKind.SlashToken => "/",
        DaxTokenKind.CaretToken => "^",
        DaxTokenKind.AmpersandToken => "&",
        DaxTokenKind.EqualsToken => "=",
        DaxTokenKind.StrictEqualsToken => "==",
        DaxTokenKind.NotEqualsToken => "<>",
        DaxTokenKind.LessThanToken => "<",
        DaxTokenKind.LessThanOrEqualsToken => "<=",
        DaxTokenKind.GreaterThanToken => ">",
        DaxTokenKind.GreaterThanOrEqualsToken => ">=",
        DaxTokenKind.AndAndToken => "&&",
        DaxTokenKind.OrOrToken => "||",
        DaxTokenKind.LambdaArrowToken => "=>",
        _ => null
    };
}
