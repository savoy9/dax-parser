using System.Buffers;
using Semanticus.Dax.Lexing;
using Semanticus.Dax.Syntax;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax;

internal readonly struct GreenLexResult(GreenToken[] tokens, TextSpan[] spans, int count, bool hasTerminalRecovery)
{
    internal readonly GreenToken[] Tokens = tokens;
    internal readonly TextSpan[] Spans = spans;
    internal readonly int Count = count;
    internal readonly bool HasTerminalRecovery = hasTerminalRecovery;
}

/// <summary>
/// First-party handwritten DAX lexer. Consumes an immutable <see cref="DaxSourceText"/> and produces
/// tokens, trivia, lexical diagnostics, and one zero-width EOF token.
/// </summary>
public static class DaxLexer
{
    public static DaxLexResult Lex(DaxSourceText source, DaxLexOptions? options = null, CancellationToken cancellationToken = default)
        => LexCore(source, options, cancellationToken, null);

    internal static DaxLexResult LexCore(DaxSourceText source, DaxLexOptions? options, CancellationToken cancellationToken, Action<int>? checkpointObserver)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        var scanner = new Scanner(source, options ?? DaxLexOptions.Default, cancellationToken, checkpointObserver);
        return scanner.Lex();
    }

    internal static GreenLexResult LexToGreen(DaxSourceText source, CancellationToken cancellationToken, Action? onMaterialized)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        var scanner = new Scanner(source, DaxLexOptions.Default, cancellationToken, null);
        return scanner.LexToGreen(onMaterialized);
    }
}

internal struct Scanner
{
    private const int PollBound = 4096;

    private const byte FlagTrivia = 1 << 0;
    private const byte FlagTerminated = 1 << 1;
    private const byte FlagTerminalRecovery = 1 << 2;

    private readonly struct RawElement(
        bool isTrivia,
        DaxTokenKind tokenKind,
        DaxTriviaKind triviaKind,
        int start,
        int length,
        bool isTerminated,
        bool isTerminalRecovery = false)
    {
        public readonly int Start = start;
        public readonly int Length = length;
        public readonly byte KindByte = isTrivia ? (byte)triviaKind : (byte)tokenKind;
        public readonly byte Flags = (byte)(
            (isTrivia ? FlagTrivia : 0) |
            (isTerminated ? FlagTerminated : 0) |
            (isTerminalRecovery ? FlagTerminalRecovery : 0));

        public bool IsTrivia => (Flags & FlagTrivia) != 0;
        public bool IsTerminated => (Flags & FlagTerminated) != 0;
        public bool IsTerminalRecovery => (Flags & FlagTerminalRecovery) != 0;
        public DaxTokenKind TokenKind => (DaxTokenKind)KindByte;
        public DaxTriviaKind TriviaKind => (DaxTriviaKind)KindByte;
    }

    private readonly DaxSourceText _srcObj;
    private readonly string _src;
    private readonly int _len;
    private readonly int _maxElements;
    private readonly int _maxCand;
    private readonly CancellationToken _ct;
    private readonly Action<int>? _checkpointObserver;

    private RawElement[] _elements;
    private int _elementCount;
    private List<DaxDiagnostic>? _diags;
    private int _pos;
    private int _tokenCount;
    private bool _stop;
    private int _lastCheckpoint;

    public Scanner(DaxSourceText source, DaxLexOptions options, CancellationToken ct, Action<int>? checkpointObserver = null)
    {
        _srcObj = source;
        _src = source.Text;
        _len = source.Length;
        _maxElements = options.MaximumLexicalElementCount;
        _maxCand = options.MaximumCandidateLength;
        _ct = ct;
        _checkpointObserver = checkpointObserver;
        _elements = ArrayPool<RawElement>.Shared.Rent(Math.Min(Math.Max(_len / 3, 16), 65536));
    }

    public DaxLexResult Lex()
    {
        try
        {
            Checkpoint(_pos);
            Scan();
            return new DaxLexResult(_srcObj, Attach(), (IReadOnlyList<DaxDiagnostic>?)_diags ?? Array.Empty<DaxDiagnostic>());
        }
        finally
        {
            ArrayPool<RawElement>.Shared.Return(_elements, clearArray: false);
            _elements = Array.Empty<RawElement>();
        }
    }

    internal GreenLexResult LexToGreen(Action? onMaterialized)
    {
        try
        {
            Checkpoint(_pos);
            Scan();
            return AttachGreen(onMaterialized);
        }
        finally
        {
            ArrayPool<RawElement>.Shared.Return(_elements, clearArray: false);
            _elements = Array.Empty<RawElement>();
        }
    }

    private void AppendElement(in RawElement e)
    {
        if (_elementCount == _elements.Length)
        {
            var next = ArrayPool<RawElement>.Shared.Rent(_elements.Length * 2);
            Array.Copy(_elements, 0, next, 0, _elementCount);
            ArrayPool<RawElement>.Shared.Return(_elements, clearArray: false);
            _elements = next;
        }
        _elements[_elementCount++] = e;
    }

    private void Scan()
    {
        while (true)
        {
            Checkpoint(_pos);
            if (_elementCount >= _maxElements && _pos < _len)
            {
                EmitTerminal(_pos, DaxDiagnosticCodes.ElementCountExceeded, "Maximum lexical-element count exceeded.");
                return;
            }
            if (_pos >= _len) return;
            ScanNext(_pos);
            if (_stop) return;
        }
    }

    private char Peek(int i) => i < _len ? _src[i] : '\0';

    private void ScanNext(int start)
    {
        var c = _src[start];

        // (1) BOM only at absolute position 0.
        if (start == 0 && c == CharInfo.Bom) { AddTrivia(DaxTriviaKind.ByteOrderMarkTrivia, start, start + 1, true, null); return; }

        // (2) Whitespace, line endings, comments.
        if (CharInfo.IsHorizontalWhitespace(c)) { ScanWhitespace(start); return; }
        if (CharInfo.IsLineEndingStart(c)) { ScanEndOfLine(start, c); return; }
        if (c == '/' && Peek(start + 1) == '/') { ScanLineComment(start, Peek(start + 2) == '/' ? DaxTriviaKind.DocumentationCommentTrivia : DaxTriviaKind.SlashSlashCommentTrivia); return; }
        if (c == '-' && Peek(start + 1) == '-') { ScanLineComment(start, DaxTriviaKind.DashDashCommentTrivia); return; }
        if (c == '/' && Peek(start + 1) == '*') { ScanDelimitedComment(start); return; }

        // (3) dt"..." date literal.
        if ((c == 'd' || c == 'D') && Peek(start + 1) is 't' or 'T' && Peek(start + 2) == CharInfo.Quote)
        {
            ScanStringLike(start, DaxTokenKind.DateLiteralToken, 2, DaxDiagnosticCodes.UnterminatedDateLiteral, "Unterminated date literal.");
            return;
        }

        // (4) String / quoted-name / bracketed-name delimiters.
        if (c == CharInfo.Quote) { ScanStringLike(start, DaxTokenKind.StringLiteralToken, 0, DaxDiagnosticCodes.UnterminatedString, "Unterminated string literal."); return; }
        if (c == CharInfo.Apostrophe) { ScanNameDelimited(start, DaxTokenKind.QuotedIdentifierToken, CharInfo.Apostrophe, DaxDiagnosticCodes.UnterminatedQuotedIdentifier, "Unterminated quoted identifier."); return; }
        if (c == '[') { ScanNameDelimited(start, DaxTokenKind.BracketedIdentifierToken, ']', DaxDiagnosticCodes.UnterminatedBracketedIdentifier, "Unterminated bracketed identifier."); return; }

        // (5) Numeric literal.
        if (CharInfo.IsDigit(c) || (c == '.' && start + 1 < _len && CharInfo.IsDigit(_src[start + 1]))) { ScanNumber(start); return; }

        // (6) Bare identifier / keyword.
        if (CharInfo.IsIdentifierStart(c)) { ScanIdentifier(start); return; }

        // (7)/(8) Multi-char or single-char operator/punctuation.
        if (TryScanOperator(start, out var opKind, out var opEnd)) { AddToken(opKind, start, opEnd, true, null); return; }

        // (9) Single Unicode scalar BadToken.
        var width = char.IsHighSurrogate(c) && start + 1 < _len && char.IsLowSurrogate(_src[start + 1]) ? 2 : 1;
        AddToken(DaxTokenKind.BadToken, start, start + width, true, Diag(DaxDiagnosticCodes.UnrecognizedCharacter, start, start + width, "Unrecognized character."));
    }

    private void ScanWhitespace(int start)
    {
        var p = start + 1;
        while (p < _len && CharInfo.IsHorizontalWhitespace(_src[p]))
        {
            Poll(p);
            if (TooLong(start, p)) return;
            p++;
        }
        AddTrivia(DaxTriviaKind.WhitespaceTrivia, start, p, true, null);
    }

    private void ScanEndOfLine(int start, char c)
    {
        var end = start + 1;
        if (c == CharInfo.Cr && end < _len && _src[end] == CharInfo.Lf) end++;
        AddTrivia(DaxTriviaKind.EndOfLineTrivia, start, end, true, null);
    }

    private void ScanLineComment(int start, DaxTriviaKind kind)
    {
        var p = start + 2;
        while (p < _len && !CharInfo.IsLineEndingStart(_src[p]))
        {
            Poll(p);
            if (TooLong(start, p)) return;
            p++;
        }
        AddTrivia(kind, start, p, true, null);
    }

    private void ScanDelimitedComment(int start)
    {
        var p = start + 2;
        var depth = 1;
        while (p < _len)
        {
            Poll(p);
            if (TooLong(start, p)) return;
            var ch = _src[p];
            if (ch == '/' && p + 1 < _len && _src[p + 1] == '*') { depth++; Poll(p + 1); p += 2; continue; }
            if (ch == '*' && p + 1 < _len && _src[p + 1] == '/')
            {
                depth--; Poll(p + 1); p += 2;
                if (depth == 0) { AddTrivia(DaxTriviaKind.DelimitedCommentTrivia, start, p, true, null); return; }
                continue;
            }
            p++;
        }
        AddTrivia(DaxTriviaKind.DelimitedCommentTrivia, start, _len, false, Diag(DaxDiagnosticCodes.UnterminatedDelimitedComment, start, _len, "Unterminated delimited comment."));
    }

    private void ScanStringLike(int start, DaxTokenKind kind, int prefix, string code, string message)
    {
        var p = start + prefix + 1;
        while (p < _len)
        {
            Poll(p);
            if (TooLong(start, p)) return;
            if (_src[p] == CharInfo.Quote)
            {
                if (p + 1 < _len && _src[p + 1] == CharInfo.Quote) { Poll(p + 1); p += 2; continue; }
                AddToken(kind, start, p + 1, true, null);
                return;
            }
            p++;
        }
        AddToken(kind, start, _len, false, Diag(code, start, _len, message));
    }

    private void ScanNameDelimited(int start, DaxTokenKind kind, char closeChar, string code, string message)
    {
        var p = start + 1;
        while (p < _len)
        {
            Poll(p);
            if (TooLong(start, p)) return;
            var ch = _src[p];
            if (CharInfo.IsLineEndingStart(ch)) break;
            if (ch == closeChar)
            {
                if (p + 1 < _len && _src[p + 1] == closeChar) { Poll(p + 1); p += 2; continue; }
                AddToken(kind, start, p + 1, true, null);
                return;
            }
            p++;
        }
        AddToken(kind, start, p, false, Diag(code, start, p, message));
    }

    private void ScanNumber(int start)
    {
        var p = start;
        bool hasDot = false, hasExp = false;

        if (CharInfo.IsDigit(_src[p]))
        {
            if (!ScanDigits(start, ref p)) return;
            if (p < _len && _src[p] == '.' && p + 1 < _len && CharInfo.IsDigit(_src[p + 1]))
            {
                Poll(p);
                if (TooLong(start, p)) return;
                p++;
                if (!ScanDigits(start, ref p)) return;
                hasDot = true;
            }
        }
        else
        {
            p++;
            if (!ScanDigits(start, ref p)) return;
            hasDot = true;
        }

        if (p < _len && _src[p] is 'e' or 'E')
        {
            var look = p + 1;
            if (look < _len && _src[look] is '+' or '-') look++;
            if (look < _len && CharInfo.IsDigit(_src[look]))
            {
                for (var q = p; q < look; q++)
                {
                    Poll(q);
                    if (TooLong(start, q)) return;
                }
                p = look;
                if (!ScanDigits(start, ref p)) return;
                hasExp = true;
            }
        }

        var kind = hasExp ? DaxTokenKind.ScientificLiteralToken
            : hasDot ? DaxTokenKind.DecimalLiteralToken
            : DaxTokenKind.IntegerLiteralToken;
        AddToken(kind, start, p, true, null);
    }

    private bool ScanDigits(int start, ref int p)
    {
        while (p < _len && CharInfo.IsDigit(_src[p]))
        {
            Poll(p);
            if (TooLong(start, p)) return false;
            p++;
        }
        return true;
    }

    private void ScanIdentifier(int start)
    {
        var p = start + 1;
        while (p < _len && CharInfo.IsIdentifierPart(_src[p]))
        {
            Poll(p);
            if (TooLong(start, p)) return;
            p++;
        }
        AddToken(ClassifyKeyword(_src.AsSpan(start, p - start)), start, p, true, null);
    }

    private bool TryScanOperator(int start, out DaxTokenKind kind, out int end)
    {
        var c = _src[start];
        var n = Peek(start + 1);
        end = start + 1;
        switch (c)
        {
            case '(': kind = DaxTokenKind.OpenParenToken; return true;
            case ')': kind = DaxTokenKind.CloseParenToken; return true;
            case '{': kind = DaxTokenKind.OpenBraceToken; return true;
            case '}': kind = DaxTokenKind.CloseBraceToken; return true;
            case ',': kind = DaxTokenKind.CommaToken; return true;
            case '.': kind = DaxTokenKind.DotToken; return true;
            case '@': kind = DaxTokenKind.AtToken; return true;
            case ':': kind = DaxTokenKind.ColonToken; return true;
            case '+': kind = DaxTokenKind.PlusToken; return true;
            case '-': kind = DaxTokenKind.MinusToken; return true;
            case '*': kind = DaxTokenKind.StarToken; return true;
            case '/': kind = DaxTokenKind.SlashToken; return true;
            case '^': kind = DaxTokenKind.CaretToken; return true;
            case '&':
                if (n == '&') { kind = DaxTokenKind.AndAndToken; end = start + 2; }
                else kind = DaxTokenKind.AmpersandToken;
                return true;
            case '=':
                if (n == '=') { kind = DaxTokenKind.StrictEqualsToken; end = start + 2; }
                else if (n == '>') { kind = DaxTokenKind.LambdaArrowToken; end = start + 2; }
                else kind = DaxTokenKind.EqualsToken;
                return true;
            case '<':
                if (n == '>') { kind = DaxTokenKind.NotEqualsToken; end = start + 2; }
                else if (n == '=') { kind = DaxTokenKind.LessThanOrEqualsToken; end = start + 2; }
                else kind = DaxTokenKind.LessThanToken;
                return true;
            case '>':
                if (n == '=') { kind = DaxTokenKind.GreaterThanOrEqualsToken; end = start + 2; }
                else kind = DaxTokenKind.GreaterThanToken;
                return true;
            case '|' when n == '|':
                kind = DaxTokenKind.OrOrToken; end = start + 2; return true;
            default:
                kind = DaxTokenKind.None; end = start; return false;
        }
    }

    internal static DaxTokenKind ClassifyKeyword(ReadOnlySpan<char> s) => s.Length switch
    {
        2 => Eq(s, "BY") ? DaxTokenKind.ByKeyword
           : Eq(s, "AT") ? DaxTokenKind.AtKeyword
           : Eq(s, "IN") ? DaxTokenKind.InKeyword : DaxTokenKind.IdentifierToken,
        3 => Eq(s, "VAR") ? DaxTokenKind.VarKeyword
           : Eq(s, "NOT") ? DaxTokenKind.NotKeyword : DaxTokenKind.IdentifierToken,
        4 => Eq(s, "WITH") ? DaxTokenKind.WithKeyword
           : Eq(s, "AXIS") ? DaxTokenKind.AxisKeyword : DaxTokenKind.IdentifierToken,
        5 => Eq(s, "ORDER") ? DaxTokenKind.OrderKeyword
           : Eq(s, "START") ? DaxTokenKind.StartKeyword
           : Eq(s, "TABLE") ? DaxTokenKind.TableKeyword
           : Eq(s, "SHAPE") ? DaxTokenKind.ShapeKeyword
           : Eq(s, "GROUP") ? DaxTokenKind.GroupKeyword
           : Eq(s, "TOTAL") ? DaxTokenKind.TotalKeyword : DaxTokenKind.IdentifierToken,
        6 => Eq(s, "DEFINE") ? DaxTokenKind.DefineKeyword
           : Eq(s, "RETURN") ? DaxTokenKind.ReturnKeyword
           : Eq(s, "COLUMN") ? DaxTokenKind.ColumnKeyword
           : Eq(s, "VISUAL") ? DaxTokenKind.VisualKeyword : DaxTokenKind.IdentifierToken,
        7 => Eq(s, "MEASURE") ? DaxTokenKind.MeasureKeyword
           : Eq(s, "DENSIFY") ? DaxTokenKind.DensifyKeyword : DaxTokenKind.IdentifierToken,
        8 => Eq(s, "EVALUATE") ? DaxTokenKind.EvaluateKeyword
           : Eq(s, "FUNCTION") ? DaxTokenKind.FunctionKeyword : DaxTokenKind.IdentifierToken,
        _ => DaxTokenKind.IdentifierToken
    };

    private static bool Eq(ReadOnlySpan<char> s, string keyword) => s.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    private void AddToken(DaxTokenKind kind, int start, int end, bool terminated, DaxDiagnostic? diag)
        => Add(new RawElement(false, kind, DaxTriviaKind.None, start, end - start, terminated), diag);

    private void AddTrivia(DaxTriviaKind kind, int start, int end, bool terminated, DaxDiagnostic? diag)
        => Add(new RawElement(true, DaxTokenKind.None, kind, start, end - start, terminated), diag);

    private void Add(RawElement e, DaxDiagnostic? diag)
    {
        if (e.Length > _maxCand)
        {
            EmitTerminal(e.Start, DaxDiagnosticCodes.CandidateLengthExceeded, "Maximum token/trivia length exceeded.");
            return;
        }
        AppendElement(e);
        if (!e.IsTrivia) _tokenCount++;
        if (diag is not null) (_diags ??= new List<DaxDiagnostic>()).Add(diag);
        _pos = e.Start + e.Length;
    }

    private bool TooLong(int start, int p)
    {
        if (p - start <= _maxCand) return false;
        EmitTerminal(start, DaxDiagnosticCodes.CandidateLengthExceeded, "Maximum token/trivia length exceeded.");
        return true;
    }

    private void EmitTerminal(int start, string code, string message)
    {
        AppendElement(new RawElement(false, DaxTokenKind.BadToken, DaxTriviaKind.None, start, _len - start, true, isTerminalRecovery: true));
        _tokenCount++;
        (_diags ??= new List<DaxDiagnostic>()).Add(new DaxDiagnostic(code, DaxDiagnosticSeverity.Error, message, new TextSpan(start, _len - start)));
        _pos = _len;
        _stop = true;
    }

    private static DaxDiagnostic Diag(string code, int start, int end, string message)
        => new(code, DaxDiagnosticSeverity.Error, message, new TextSpan(start, end - start));

    private void Poll(int p) { if (p - _lastCheckpoint >= PollBound) Checkpoint(p); }

    private void Checkpoint(int pos)
    {
        _lastCheckpoint = pos;
        _checkpointObserver?.Invoke(pos);
        _ct.ThrowIfCancellationRequested();
    }

    // ---- Phase 2: trivia attachment (zero wasted List allocations per token) ----

    private DaxToken[] Attach()
    {
        var count = _elementCount;
        if (_tokenCount == 0)
        {
            var eofLead = SliceTrivia(0, count);
            return [new DaxToken(_srcObj, DaxTokenKind.EndOfFileToken, new TextSpan(_len, 0), true, eofLead, null)];
        }

        var tokens = new DaxToken[_tokenCount + 1];
        var t = 0;

        // Find first real token index.
        var cur = 0;
        while (_elements[cur].IsTrivia) cur++;
        var pendingLead = SliceTrivia(0, cur);

        while (cur < count)
        {
            var next = cur + 1;
            while (next < count && _elements[next].IsTrivia) next++;

            DaxTrivia[]? trailing;
            DaxTrivia[]? nextLead = null;

            if (next >= count)
            {
                // Final trivia after last real token trails that token (EOF is not a real token).
                trailing = SliceTrivia(cur + 1, count);
            }
            else
            {
                // Inter-token trivia splits after the first item containing a line break.
                var firstEol = -1;
                for (var k = cur + 1; k < next; k++)
                {
                    if (ContainsLineBreak(_elements[k])) { firstEol = k; break; }
                }

                if (firstEol < 0)
                {
                    trailing = SliceTrivia(cur + 1, next);
                }
                else
                {
                    trailing = SliceTrivia(cur + 1, firstEol + 1);
                    nextLead = SliceTrivia(firstEol + 1, next);
                }
            }

            var e = _elements[cur];
            tokens[t++] = new DaxToken(_srcObj, e.TokenKind, new TextSpan(e.Start, e.Length), e.IsTerminated, pendingLead, trailing, e.IsTerminalRecovery);
            pendingLead = nextLead;
            cur = next;
        }

        tokens[t] = new DaxToken(_srcObj, DaxTokenKind.EndOfFileToken, new TextSpan(_len, 0), true, null, null);
        return tokens;
    }

    private DaxTrivia[]? SliceTrivia(int from, int to)
    {
        var n = to - from;
        if (n <= 0) return null;
        var arr = new DaxTrivia[n];
        for (var i = 0; i < n; i++)
        {
            var e = _elements[from + i];
            arr[i] = new DaxTrivia(_srcObj, e.TriviaKind, new TextSpan(e.Start, e.Length), e.IsTerminated);
        }
        return arr;
    }

    // ---- Direct-to-Green attachment for Parser (zero intermediate DaxToken/DaxTrivia allocations) ----

    private const int LocalTextCacheSize = 64;
    private const int LocalTextCacheMask = LocalTextCacheSize - 1;
    private const int LocalTokenCacheSize = 128;
    private const int LocalTokenCacheMask = LocalTokenCacheSize - 1;

    private struct LocalTokenEntry
    {
        internal string? Text;
        internal GreenToken? Token;
        internal IReadOnlyList<GreenTrivia>? Leading;
        internal IReadOnlyList<GreenTrivia>? Trailing;
        internal SyntaxKind Kind;
        internal bool IsTerminated;
    }

    [ThreadStatic]
    private static string?[]? s_localTextCache;

    [ThreadStatic]
    private static LocalTokenEntry[]? s_localTokenCache;

    private GreenLexResult AttachGreen(Action? onMaterialized)
    {
        var diagIndex = _diags is { Count: > 0 } ? new LexicalDiagnosticIndex(_diags) : null;
        var count = _elementCount;
        var totalTokens = _tokenCount + 1;
        var tokens = ArrayPool<GreenToken>.Shared.Rent(totalTokens);
        var spans = ArrayPool<TextSpan>.Shared.Rent(totalTokens);
        string?[]? textCache = null;
        LocalTokenEntry[]? tokenCache = null;
        ulong textDirtyMask = 0;
        ulong tokenDirty0 = 0;
        ulong tokenDirty1 = 0;

        try
        {
            if (_tokenCount == 0)
            {
                var eofSpan = new TextSpan(_len, 0);
                var eofLead = SliceGreenTrivia(0, count, diagIndex, onMaterialized);
                var eofOwn = diagIndex?.Take(eofSpan);
                onMaterialized?.Invoke();
                tokens[0] = GreenFactory.Token(SyntaxKind.EndOfFileToken, string.Empty, string.Empty, eofLead, null, eofOwn, onMaterialized);
                spans[0] = eofSpan;
                System.Diagnostics.Debug.Assert(diagIndex is null || diagIndex.UnclaimedCount == 0, "A lexical diagnostic found no owning element.");
                return new GreenLexResult(tokens, spans, 1, hasTerminalRecovery: false);
            }

            if (onMaterialized is null && _tokenCount >= 4)
            {
                textCache = s_localTextCache ??= new string?[LocalTextCacheSize];
                tokenCache = s_localTokenCache ??= new LocalTokenEntry[LocalTokenCacheSize];
            }

            var t = 0;

            var cur = 0;
            while (_elements[cur].IsTrivia) cur++;
            var leadFrom = 0;
            var leadTo = cur;
            var hasTerminalRecovery = false;

            while (cur < count)
            {
                var next = cur + 1;
                while (next < count && _elements[next].IsTrivia) next++;

                int trailFrom, trailTo, nextLeadFrom, nextLeadTo;
                if (next >= count)
                {
                    trailFrom = cur + 1;
                    trailTo = count;
                    nextLeadFrom = 0;
                    nextLeadTo = 0;
                }
                else
                {
                    var firstEol = -1;
                    for (var k = cur + 1; k < next; k++)
                    {
                        if (ContainsLineBreak(_elements[k])) { firstEol = k; break; }
                    }

                    if (firstEol < 0)
                    {
                        trailFrom = cur + 1;
                        trailTo = next;
                        nextLeadFrom = 0;
                        nextLeadTo = 0;
                    }
                    else
                    {
                        trailFrom = cur + 1;
                        trailTo = firstEol + 1;
                        nextLeadFrom = firstEol + 1;
                        nextLeadTo = next;
                    }
                }

                var e = _elements[cur];
                var span = new TextSpan(e.Start, e.Length);
                var leading = SliceGreenTrivia(leadFrom, leadTo, diagIndex, onMaterialized);
                var own = diagIndex?.Take(span);
                var trailing = SliceGreenTrivia(trailFrom, trailTo, diagIndex, onMaterialized);
                onMaterialized?.Invoke();

                var syntaxKind = SyntaxKindFacts.FromTokenKind(e.TokenKind);
                var staticText = TryInternStaticTokenText(e.TokenKind, _src, e.Start, e.Length);
                GreenToken greenToken;

                if (tokenCache is not null && own is null && e.Length <= 64)
                {
                    string text;
                    int textHash;
                    if (staticText is not null)
                    {
                        text = staticText;
                        if (e.IsTerminated && GreenFactory.TryGetSingletonToken(syntaxKind, text, leading, trailing) is { } singleton)
                        {
                            greenToken = singleton;
                            goto TokenReady;
                        }
                        textHash = HashSpan(text.AsSpan());
                    }
                    else
                    {
                        var slice = _src.AsSpan(e.Start, e.Length);
                        textHash = HashSpan(slice);
                        var textSlot = textHash & LocalTextCacheMask;
                        var cachedText = textCache![textSlot];
                        if (cachedText is not null && cachedText.AsSpan().SequenceEqual(slice))
                        {
                            text = cachedText;
                        }
                        else
                        {
                            text = _src.Substring(e.Start, e.Length);
                            textCache[textSlot] = text;
                            textDirtyMask |= 1UL << textSlot;
                        }
                    }

                    var tokenHash = (((((int)syntaxKind * 397) ^ textHash) * 397) ^ HashTriviaList(leading)) * 397 ^ HashTriviaList(trailing);
                    var tokenSlot = (tokenHash ^ (tokenHash >> 7)) & LocalTokenCacheMask;
                    ref var entry = ref tokenCache[tokenSlot];
                    if (entry.Token is { } cachedToken &&
                        entry.Kind == syntaxKind &&
                        entry.IsTerminated == e.IsTerminated &&
                        ReferenceEquals(entry.Text, text) &&
                        ReferenceEquals(entry.Leading, leading) &&
                        ReferenceEquals(entry.Trailing, trailing))
                    {
                        greenToken = cachedToken;
                    }
                    else
                    {
                        string? valueText = NeedsLazyDecode(e.TokenKind) ? null : text;
                        greenToken = GreenToken.Create(syntaxKind, text, valueText, false, leading, trailing, null, null, e.IsTerminated);
                        entry.Text = text;
                        entry.Token = greenToken;
                        entry.Leading = leading;
                        entry.Trailing = trailing;
                        entry.Kind = syntaxKind;
                        entry.IsTerminated = e.IsTerminated;
                        if (tokenSlot < 64) tokenDirty0 |= 1UL << tokenSlot;
                        else tokenDirty1 |= 1UL << (tokenSlot - 64);
                    }
                }
                else
                {
                    var text = staticText ?? _src.Substring(e.Start, e.Length);
                    string? valueText = NeedsLazyDecode(e.TokenKind) ? null : text;
                    greenToken = GreenFactory.Token(syntaxKind, text, valueText, leading, trailing, own, onMaterialized, e.IsTerminated);
                }

                TokenReady:
                tokens[t] = greenToken;
                spans[t] = span;
                if (next >= count) hasTerminalRecovery = e.IsTerminalRecovery;
                t++;

                leadFrom = nextLeadFrom;
                leadTo = nextLeadTo;
                cur = next;
            }

            var endSpan = new TextSpan(_len, 0);
            var endOwn = diagIndex?.Take(endSpan);
            onMaterialized?.Invoke();
            tokens[t] = GreenFactory.Token(SyntaxKind.EndOfFileToken, string.Empty, string.Empty, null, null, endOwn, onMaterialized);
            spans[t] = endSpan;

            System.Diagnostics.Debug.Assert(diagIndex is null || diagIndex.UnclaimedCount == 0, "A lexical diagnostic found no owning element.");
            return new GreenLexResult(tokens, spans, totalTokens, hasTerminalRecovery);
        }
        catch
        {
            Array.Clear(tokens, 0, totalTokens);
            ArrayPool<GreenToken>.Shared.Return(tokens, clearArray: false);
            ArrayPool<TextSpan>.Shared.Return(spans, clearArray: false);
            throw;
        }
        finally
        {
            while (textDirtyMask != 0)
            {
                var bit = System.Numerics.BitOperations.TrailingZeroCount(textDirtyMask);
                textCache![bit] = null;
                textDirtyMask &= textDirtyMask - 1;
            }
            while (tokenDirty0 != 0)
            {
                var bit = System.Numerics.BitOperations.TrailingZeroCount(tokenDirty0);
                tokenCache![bit] = default;
                tokenDirty0 &= tokenDirty0 - 1;
            }
            while (tokenDirty1 != 0)
            {
                var bit = System.Numerics.BitOperations.TrailingZeroCount(tokenDirty1);
                tokenCache![64 + bit] = default;
                tokenDirty1 &= tokenDirty1 - 1;
            }
        }
    }

    private static int HashTriviaList(IReadOnlyList<GreenTrivia>? trivia)
    {
        if (trivia is null || trivia.Count == 0) return 0;
        var first = trivia[0];
        var h = ((int)first.Kind * 31) ^ first.FullWidth ^ (trivia.Count << 16);
        if (first.Text.Length > 0) h = (h * 31) ^ first.Text[0];
        return h;
    }

    private static int HashSpan(ReadOnlySpan<char> span)
    {
        uint hash = 2166136261u;
        for (var i = 0; i < span.Length; i++)
            hash = (hash ^ span[i]) * 16777619u;
        return (int)(hash ^ (hash >> 16));
    }

    private IReadOnlyList<GreenTrivia>? SliceGreenTrivia(int from, int to, LexicalDiagnosticIndex? diagIndex, Action? onMaterialized)
    {
        var n = to - from;
        if (n <= 0) return null;
        if (n == 1)
        {
            var e = _elements[from];
            var text = DaxTrivia.InternText(_src, e.TriviaKind, e.Start, e.Length);
            var single = GreenFactory.Trivia(e.TriviaKind, text, diagIndex?.Take(new TextSpan(e.Start, e.Length)));
            onMaterialized?.Invoke();
            return GreenFactory.SingleTriviaArray(single);
        }

        var arr = new GreenTrivia[n];
        for (var i = 0; i < n; i++)
        {
            var e = _elements[from + i];
            var text = DaxTrivia.InternText(_src, e.TriviaKind, e.Start, e.Length);
            arr[i] = GreenFactory.Trivia(e.TriviaKind, text, diagIndex?.Take(new TextSpan(e.Start, e.Length)));
            onMaterialized?.Invoke();
        }
        return arr;
    }

    private bool ContainsLineBreak(in RawElement e)
    {
        if (e.TriviaKind == DaxTriviaKind.EndOfLineTrivia) return true;
        if (e.TriviaKind != DaxTriviaKind.DelimitedCommentTrivia) return false;
        var end = e.Start + e.Length;
        for (var i = e.Start; i < end; i++)
            if (CharInfo.IsLineEndingStart(_src[i])) return true;
        return false;
    }

    private static bool NeedsLazyDecode(DaxTokenKind kind) => kind is
        DaxTokenKind.QuotedIdentifierToken or
        DaxTokenKind.BracketedIdentifierToken or
        DaxTokenKind.StringLiteralToken or
        DaxTokenKind.DateLiteralToken;

    private static string? TryInternStaticTokenText(DaxTokenKind kind, string src, int start, int length)
    {
        if (DaxToken.FixedTokenText(kind) is { } fixedText) return fixedText;

        if (kind == DaxTokenKind.IntegerLiteralToken)
        {
            if (length == 1)
            {
                return src[start] switch
                {
                    '0' => "0", '1' => "1", '2' => "2", '3' => "3", '4' => "4",
                    '5' => "5", '6' => "6", '7' => "7", '8' => "8", '9' => "9",
                    _ => null
                };
            }
            if (length == 2 && src[start] == '1' && src[start + 1] == '0') return "10";
            if (length == 3 && src[start] == '1' && src[start + 1] == '0' && src[start + 2] == '0') return "100";
            return null;
        }

        if (kind == DaxTokenKind.IdentifierToken)
        {
            var span = src.AsSpan(start, length);
            return span switch
            {
                "IF" => "IF",
                "OR" => "OR",
                "AND" => "AND",
                "SUM" => "SUM",
                "ALL" => "ALL",
                "MAX" => "MAX",
                "MIN" => "MIN",
                "ASC" => "ASC",
                "VAL" => "VAL",
                "ROW" => "ROW",
                "DESC" => "DESC",
                "EXPR" => "EXPR",
                "SUMX" => "SUMX",
                "TRUE" => "TRUE",
                "ROWS" => "ROWS",
                "LAST" => "LAST",
                "TOPN" => "TOPN",
                "BLANK" => "BLANK",
                "COUNT" => "COUNT",
                "FALSE" => "FALSE",
                "INT64" => "INT64",
                "FIRST" => "FIRST",
                "RANKX" => "RANKX",
                "UNION" => "UNION",
                "DIVIDE" => "DIVIDE",
                "FILTER" => "FILTER",
                "VALUES" => "VALUES",
                "SWITCH" => "SWITCH",
                "DOUBLE" => "DOUBLE",
                "STRING" => "STRING",
                "SCALAR" => "SCALAR",
                "ANYVAL" => "ANYVAL",
                "ENTITY" => "ENTITY",
                "BLANKS" => "BLANKS",
                "EXCEPT" => "EXCEPT",
                "IFERROR" => "IFERROR",
                "ISBLANK" => "ISBLANK",
                "DATEADD" => "DATEADD",
                "EARLIER" => "EARLIER",
                "TREATAS" => "TREATAS",
                "RELATED" => "RELATED",
                "AVERAGE" => "AVERAGE",
                "BOOLEAN" => "BOOLEAN",
                "DECIMAL" => "DECIMAL",
                "COLUMNS" => "COLUMNS",
                "DATETIME" => "DATETIME",
                "COALESCE" => "COALESCE",
                "GENERATE" => "GENERATE",
                "DATESYTD" => "DATESYTD",
                "DATESMTD" => "DATESMTD",
                "DATESQTD" => "DATESQTD",
                "TOTALYTD" => "TOTALYTD",
                "ISINSCOPE" => "ISINSCOPE",
                "ALLEXCEPT" => "ALLEXCEPT",
                "INTERSECT" => "INTERSECT",
                "CALCULATE" => "CALCULATE",
                "COUNTROWS" => "COUNTROWS",
                "SUMMARIZE" => "SUMMARIZE",
                "ADDCOLUMNS" => "ADDCOLUMNS",
                "MPARAMETER" => "MPARAMETER",
                "ISFILTERED" => "ISFILTERED",
                "ALLSELECTED" => "ALLSELECTED",
                "CROSSFILTER" => "CROSSFILTER",
                "DESCRIPTION" => "DESCRIPTION",
                "HASONEVALUE" => "HASONEVALUE",
                "KEEPFILTERS" => "KEEPFILTERS",
                "CONCATENATEX" => "CONCATENATEX",
                "DISTINCTCOUNT" => "DISTINCTCOUNT",
                "FORMAT_STRING" => "FORMAT_STRING",
                "REMOVEFILTERS" => "REMOVEFILTERS",
                "SELECTEDVALUE" => "SELECTEDVALUE",
                "SELECTCOLUMNS" => "SELECTCOLUMNS",
                "CALCULATETABLE" => "CALCULATETABLE",
                "USERELATIONSHIP" => "USERELATIONSHIP",
                "SUMMARIZECOLUMNS" => "SUMMARIZECOLUMNS",
                "SAMEPERIODLASTYEAR" => "SAMEPERIODLASTYEAR",
                _ => null
            };
        }

        var keyword = kind switch
        {
            DaxTokenKind.DefineKeyword => "DEFINE",
            DaxTokenKind.EvaluateKeyword => "EVALUATE",
            DaxTokenKind.OrderKeyword => "ORDER",
            DaxTokenKind.ByKeyword => "BY",
            DaxTokenKind.StartKeyword => "START",
            DaxTokenKind.AtKeyword => "AT",
            DaxTokenKind.VarKeyword => "VAR",
            DaxTokenKind.ReturnKeyword => "RETURN",
            DaxTokenKind.MeasureKeyword => "MEASURE",
            DaxTokenKind.ColumnKeyword => "COLUMN",
            DaxTokenKind.TableKeyword => "TABLE",
            DaxTokenKind.FunctionKeyword => "FUNCTION",
            DaxTokenKind.WithKeyword => "WITH",
            DaxTokenKind.VisualKeyword => "VISUAL",
            DaxTokenKind.ShapeKeyword => "SHAPE",
            DaxTokenKind.AxisKeyword => "AXIS",
            DaxTokenKind.GroupKeyword => "GROUP",
            DaxTokenKind.TotalKeyword => "TOTAL",
            DaxTokenKind.DensifyKeyword => "DENSIFY",
            DaxTokenKind.InKeyword => "IN",
            DaxTokenKind.NotKeyword => "NOT",
            _ => null
        };

        if (keyword is not null && src.AsSpan(start, length).SequenceEqual(keyword))
            return keyword;

        return null;
    }
}
