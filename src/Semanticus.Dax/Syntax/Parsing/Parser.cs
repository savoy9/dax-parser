using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

/// <summary>
/// Handwritten recursive-descent parser over A1's flat token stream. Never re-lexes or merges tokens.
/// Reads <see cref="DaxParseOptions.TargetCapabilities"/> zero times.
/// </summary>
internal sealed partial class Parser : IDisposable
{
    private const int CancellationPollBound = 256;

    [ThreadStatic]
    private static Parser? t_cached;

    private DaxParseOptions _options = DaxParseOptions.Default;
    private TextSpan[] _spans = Array.Empty<TextSpan>();
    private GreenToken[] _tokens = Array.Empty<GreenToken>();
    private int _tokenCount;
    private int _logicalEofIndex;
    private CancellationToken _ct;
    private Action<int>? _checkpointObserver;
    private Action<int>? _materializationCheckpointObserver;
    private Action? _onMaterialized;

    private int _index;
    private int _lastCheckpoint;
    private int _materializedCount;
    private int _lastMaterializationCheckpoint;
    private int _lastAcceptedEnd = -1;

    private int _depth;
    internal int FinalNestingDepth => _depth;

    private int _parenDepth;
    private int _braceDepth;
    private int _listDepth;
    private bool _inQuery;
    private bool _inDefineSection;
    private VisualContext _visualContext;

    private Resync _resync = Resync.Root;
    private bool _suppressExpressionExpected;

    private List<GreenToken>? _pendingSkipped;
    private List<DaxDiagnostic>? _pendingSkippedDiagnostics;
    private List<GreenNode?>? _scratch;
    private GreenNodeCache? _nodeCache;
    private GreenNodeCache? _activeNodeCache;

    private Parser() { }

    internal static Parser Rent(
        DaxSourceText text,
        DaxParseOptions options,
        CancellationToken cancellationToken,
        Action<int>? checkpointObserver,
        Action<int>? materializationCheckpointObserver = null)
    {
        var parser = t_cached;
        if (parser is not null)
            t_cached = null;
        else
            parser = new Parser();

        try
        {
            parser.Initialize(text, options, cancellationToken, checkpointObserver, materializationCheckpointObserver);
            return parser;
        }
        catch
        {
            parser.Dispose();
            throw;
        }
    }

    private void Initialize(
        DaxSourceText text,
        DaxParseOptions options,
        CancellationToken cancellationToken,
        Action<int>? checkpointObserver,
        Action<int>? materializationCheckpointObserver)
    {
        _options = options;
        _ct = cancellationToken;
        _checkpointObserver = checkpointObserver;
        _materializationCheckpointObserver = materializationCheckpointObserver;
        _onMaterialized = materializationCheckpointObserver is not null || cancellationToken.CanBeCanceled ? NoteMaterialized : null;

        _index = 0;
        _lastCheckpoint = 0;
        _materializedCount = 0;
        _lastMaterializationCheckpoint = 0;
        _lastAcceptedEnd = -1;
        _depth = 0;
        _parenDepth = 0;
        _braceDepth = 0;
        _listDepth = 0;
        _inQuery = false;
        _inDefineSection = false;
        _visualContext = VisualContext.None;
        _resync = Resync.Root;
        _suppressExpressionExpected = false;
        _pendingSkipped?.Clear();
        _pendingSkippedDiagnostics?.Clear();
        _scratch?.Clear();

        var lexed = DaxLexer.LexToGreen(text, cancellationToken, _onMaterialized);
        _tokens = lexed.Tokens;
        _spans = lexed.Spans;
        _tokenCount = lexed.Count;
        _logicalEofIndex = lexed.HasTerminalRecovery && _tokenCount >= 2 ? _tokenCount - 2 : _tokenCount - 1;
        _activeNodeCache = _onMaterialized is null && _tokenCount >= 6 ? (_nodeCache ??= new GreenNodeCache()) : null;
    }

    public void Dispose()
    {
        if (_tokens.Length > 0)
        {
            Array.Clear(_tokens, 0, _tokenCount);
            ArrayPool<GreenToken>.Shared.Return(_tokens, clearArray: false);
            _tokens = Array.Empty<GreenToken>();
        }
        if (_spans.Length > 0)
        {
            ArrayPool<TextSpan>.Shared.Return(_spans, clearArray: false);
            _spans = Array.Empty<TextSpan>();
        }

        _tokenCount = 0;
        _logicalEofIndex = 0;
        _options = DaxParseOptions.Default;
        _ct = default;
        _checkpointObserver = null;
        _materializationCheckpointObserver = null;
        _onMaterialized = null;
        _activeNodeCache?.Clear();
        _activeNodeCache = null;

        if (_scratch is not null)
        {
            if (_scratch.Capacity > 256) _scratch = null;
            else _scratch.Clear();
        }
        if (_pendingSkipped is not null)
        {
            if (_pendingSkipped.Capacity > 64) _pendingSkipped = null;
            else _pendingSkipped.Clear();
        }
        if (_pendingSkippedDiagnostics is not null)
        {
            if (_pendingSkippedDiagnostics.Capacity > 64) _pendingSkippedDiagnostics = null;
            else _pendingSkippedDiagnostics.Clear();
        }

        if (t_cached is null)
            t_cached = this;
    }

    // ---- token access ----

    private TextSpan CurrentSpan => _spans[_index];
    private string CurrentText => _tokens[_index].Text;
    private bool AtRealEof => _index == _tokenCount - 1;

    private SyntaxKind CurrentKind
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _index >= _logicalEofIndex ? SyntaxKind.EndOfFileToken : _tokens[_index].Kind;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SyntaxKind PeekKind(int offset)
    {
        var i = _index + offset;
        return i >= _logicalEofIndex ? SyntaxKind.EndOfFileToken : _tokens[i].Kind;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GreenToken Eat()
    {
        Poll();
        var token = _tokens[_index];
        if (_pendingSkipped is { Count: > 0 }) token = FlushPendingSkippedInto(token);
        _lastAcceptedEnd = _spans[_index].End;
        Advance();
        _suppressExpressionExpected = false;
        return token;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Advance()
    {
        if (_index < _tokenCount - 1) _index++;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GreenToken Expect(SyntaxKind kind, string code)
        => CurrentKind == kind ? Eat() : InsertMissingToken(kind, code);

    private GreenToken InsertMissingToken(SyntaxKind kind, string code)
        => GreenFactory.MissingToken(kind, [Diagnostic(code, InsertionSpan)]);

    private TextSpan InsertionSpan
        => new(AtRealEof && _lastAcceptedEnd >= 0 ? _lastAcceptedEnd : CurrentSpan.Start, 0);

    private static DaxDiagnostic Diagnostic(string code, TextSpan span)
        => new(code, DaxParserDiagnosticCodes.GetDefaultSeverity(code), DaxParserDiagnosticCodes.GetDefaultMessage(code), span);

    private static GreenSyntaxNode WithDiagnostic(GreenSyntaxNode node, string code, TextSpan span)
        => (GreenSyntaxNode)node.WithAdditionalDiagnostics(Diagnostic(code, span));

    // ---- cancellation ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Poll()
    {
        if (_index - _lastCheckpoint >= CancellationPollBound) Checkpoint();
    }

    private void Checkpoint()
    {
        _lastCheckpoint = _index;
        _checkpointObserver?.Invoke(_index);
        _ct.ThrowIfCancellationRequested();
    }

    private void NoteMaterialized()
    {
        _materializedCount++;
        if (_materializedCount - _lastMaterializationCheckpoint >= CancellationPollBound)
            MaterializationCheckpoint();
    }

    private void MaterializationCheckpoint()
    {
        _lastMaterializationCheckpoint = _materializedCount;
        _materializationCheckpointObserver?.Invoke(_materializedCount);
        _ct.ThrowIfCancellationRequested();
    }

    // ---- skipped-token trivia ----

    private GreenToken FlushPendingSkippedInto(GreenToken token)
    {
        var skipped = _pendingSkipped!;
        var diags = _pendingSkippedDiagnostics;
        var trivia = GreenFactory.SkippedTokensTrivia(
            skipped,
            diags is { Count: > 0 } ? diags.ToArray() : null,
            _onMaterialized);

        var leading = new List<GreenTrivia>(token.LeadingTrivia.Count + 1) { trivia };
        foreach (var existing in token.LeadingTrivia)
        {
            leading.Add(existing);
            if (_onMaterialized is not null) NoteMaterialized();
        }

        skipped.Clear();
        diags?.Clear();
        return token.WithTrivia(leading, token.TrailingTrivia, _onMaterialized);
    }

    private void SkipCurrent()
    {
        Poll();
        (_pendingSkipped ??= new List<GreenToken>()).Add(_tokens[_index]);
        Advance();
    }

    private void SkipCurrentWithDiagnostic(string code, TextSpan span)
    {
        Poll();
        (_pendingSkipped ??= new List<GreenToken>()).Add((GreenToken)_tokens[_index].WithAdditionalDiagnostics(Diagnostic(code, span)));
        Advance();
    }

    private enum VisualContext { None, Items, OrderBy }

    private enum Resync
    {
        Root,
        ArgumentOrConstructorList,
        Parenthesized,
        VarBlock,
        UdfParameters,
        QueryDefinition,
        QueryStatement,
        QueryClauseList,
        VisualShape
    }

    private bool IsContextualKeyword(string keyword)
        => CurrentKind == SyntaxKind.IdentifierToken &&
           CurrentText.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    internal static bool IsDefinitionAnnotationKeyword(string text)
        => text.Equals("FORMAT_STRING", StringComparison.OrdinalIgnoreCase)
        || text.Equals("DISPLAY_FOLDER", StringComparison.OrdinalIgnoreCase)
        || text.Equals("DESCRIPTION", StringComparison.OrdinalIgnoreCase)
        || text.Equals("VISIBLE", StringComparison.OrdinalIgnoreCase)
        || text.Equals("DETAIL_ROWS_DEFINITION", StringComparison.OrdinalIgnoreCase)
        || text.Equals("KPI_STATUS_EXPRESSION", StringComparison.OrdinalIgnoreCase)
        || text.Equals("KPI_TREND_EXPRESSION", StringComparison.OrdinalIgnoreCase)
        || text.Equals("KPI_TARGET_EXPRESSION", StringComparison.OrdinalIgnoreCase)
        || text.Equals("KPI_TARGET_FORMAT_STRING", StringComparison.OrdinalIgnoreCase);

    private bool IsDefinitionAnnotationStart()
        => CurrentKind == SyntaxKind.IdentifierToken &&
           PeekKind(1) == SyntaxKind.EqualsToken &&
           IsDefinitionAnnotationKeyword(CurrentText);

    private bool IsMParameterOrEntityStart()
    {
        if (IsContextualKeyword("MPARAMETER"))
            return DaxSyntaxFacts.IsIdentifier(PeekKind(1)) || PeekKind(1) == SyntaxKind.TotalKeyword;

        return IsContextualKeyword("ENTITY") && DaxSyntaxFacts.IsIdentifier(PeekKind(1));
    }

    private bool IsBlanksClauseStart(int offset = 0)
        => PeekKind(offset) == SyntaxKind.IdentifierToken &&
           _tokens[_index + offset].Text.Equals("BLANKS", StringComparison.OrdinalIgnoreCase);

    private bool IsVisualClauseBoundary(SyntaxKind kind)
    {
        if (_visualContext == VisualContext.None) return false;
        if (kind is SyntaxKind.AxisKeyword or SyntaxKind.DensifyKeyword || IsBlanksClauseStart()) return true;
        if (_visualContext != VisualContext.Items) return false;
        if (kind != SyntaxKind.TotalKeyword) return kind == SyntaxKind.GroupKeyword;

        // A new item starts a TOTAL clause; a continuation or terminator leaves Total as a name.
        var next = PeekKind(1);
        return next switch
        {
            SyntaxKind.OpenParenToken or SyntaxKind.DotToken => false,
            SyntaxKind.BracketedIdentifierToken => CurrentSpan.End != _spans[_index + 1].Start,
            SyntaxKind.IdentifierToken => !IsBlanksClauseStart(1),
            SyntaxKind.VarKeyword => _resync != Resync.VarBlock,
            _ => CanStartPrimary(next) || next == SyntaxKind.AtToken
        };
    }

    private bool IsQueryTopLevelBoundary(SyntaxKind kind)
    {
        if (!_inQuery || _parenDepth != 0 || _braceDepth != 0) return false;

        if (kind is SyntaxKind.DefineKeyword or SyntaxKind.EvaluateKeyword or
            SyntaxKind.OrderKeyword or SyntaxKind.StartKeyword or
            SyntaxKind.MeasureKeyword or SyntaxKind.ColumnKeyword or
            SyntaxKind.TableKeyword or SyntaxKind.FunctionKeyword)
            return true;

        if (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword)
            return true;

        if (_inDefineSection && (IsMParameterOrEntityStart() || IsDefinitionAnnotationStart()))
            return true;

        return IsVisualClauseBoundary(kind);
    }

    private bool AtResyncPoint()
    {
        if (AtRealEof) return true;

        var kind = CurrentKind;
        return _resync switch
        {
            Resync.ArgumentOrConstructorList =>
                (kind == SyntaxKind.CommaToken && _listDepth > 0) ||
                (kind == SyntaxKind.CloseParenToken && _parenDepth > 0) ||
                (kind == SyntaxKind.CloseBraceToken && _braceDepth > 0),

            Resync.Parenthesized =>
                (kind == SyntaxKind.CloseParenToken && _parenDepth > 0) ||
                (kind == SyntaxKind.CommaToken && _listDepth > 0) ||
                kind == SyntaxKind.ReturnKeyword,

            Resync.VarBlock =>
                kind is SyntaxKind.VarKeyword or SyntaxKind.ReturnKeyword ||
                // After a declaration, TOTAL can start a clause even if its item is also named Total.
                (kind == SyntaxKind.TotalKeyword && _visualContext == VisualContext.Items &&
                    _parenDepth == 0 && _braceDepth == 0) ||
                (kind == SyntaxKind.CloseParenToken && _parenDepth > 0) ||
                (kind == SyntaxKind.CloseBraceToken && _braceDepth > 0) ||
                (kind == SyntaxKind.CommaToken && _listDepth > 0) ||
                IsQueryTopLevelBoundary(kind),

            Resync.UdfParameters =>
                kind is SyntaxKind.CommaToken or SyntaxKind.CloseParenToken or SyntaxKind.LambdaArrowToken,

            Resync.QueryDefinition =>
                kind is SyntaxKind.MeasureKeyword or SyntaxKind.ColumnKeyword or SyntaxKind.TableKeyword
                    or SyntaxKind.VarKeyword or SyntaxKind.FunctionKeyword or SyntaxKind.EvaluateKeyword
                    or SyntaxKind.DefineKeyword ||
                (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword) ||
                IsMParameterOrEntityStart() || IsDefinitionAnnotationStart(),

            Resync.QueryStatement =>
                kind is SyntaxKind.EvaluateKeyword or SyntaxKind.OrderKeyword or SyntaxKind.StartKeyword
                    or SyntaxKind.DefineKeyword ||
                (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword),

            Resync.QueryClauseList =>
                kind is SyntaxKind.CommaToken or SyntaxKind.EvaluateKeyword or SyntaxKind.OrderKeyword
                    or SyntaxKind.StartKeyword or SyntaxKind.DefineKeyword ||
                (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword) ||
                IsVisualClauseBoundary(kind),

            Resync.VisualShape =>
                kind is SyntaxKind.AxisKeyword or SyntaxKind.GroupKeyword or SyntaxKind.TotalKeyword
                    or SyntaxKind.DensifyKeyword or SyntaxKind.EvaluateKeyword or SyntaxKind.DefineKeyword
                    or SyntaxKind.OrderKeyword or SyntaxKind.StartKeyword ||
                (kind == SyntaxKind.WithKeyword && PeekKind(1) == SyntaxKind.VisualKeyword),

            _ => false
        };
    }

    private void SkipUnexpectedTokens(string code, bool stopAtPrimaryStart = false)
    {
        var runStart = -1;

        while (!AtRealEof && !AtResyncPoint())
        {
            if (stopAtPrimaryStart && (CanStartPrimary(CurrentKind) || DaxSyntaxFacts.IsKeyword(CurrentKind))) break;

            if (CurrentKind == SyntaxKind.LambdaArrowToken)
            {
                EndRun(runStart, code);
                runStart = -1;
                SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.LambdaOnlyAtUdfRoot, CurrentSpan);
                continue;
            }

            if (runStart < 0) runStart = _index;
            SkipCurrent();
        }

        EndRun(runStart, code);
    }

    private void EndRun(int runStart, string code)
    {
        if (runStart < 0 || runStart == _index) return;
        if (code == DaxParserDiagnosticCodes.UnexpectedTokensSkipped && AllOwnLexicalDiagnostics(runStart, _index)) return;
        AddRunDiagnostic(code, runStart, _index);
    }

    private void AddRunDiagnostic(string code, int firstIndex, int endIndex)
        => (_pendingSkippedDiagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(code, TextSpan.FromBounds(_spans[firstIndex].Start, _spans[endIndex - 1].End)));

    private bool AllOwnLexicalDiagnostics(int firstIndex, int endIndex)
    {
        for (var i = firstIndex; i < endIndex; i++)
        {
            var owned = _tokens[i].Diagnostics;
            if (owned is null) return false;

            var lexical = false;
            foreach (var diagnostic in owned)
                if (diagnostic.Code.StartsWith("DAXL", StringComparison.Ordinal)) { lexical = true; break; }
            if (!lexical) return false;
        }
        return true;
    }

    // ---- nesting depth ----

    private bool TryOpenProduction() => TryOpenProduction(callerOwnsDepthDiagnostic: false, out _);

    private bool TryOpenProduction(out DaxDiagnostic? depthDiagnostic)
        => TryOpenProduction(callerOwnsDepthDiagnostic: true, out depthDiagnostic);

    private bool TryOpenProduction(bool callerOwnsDepthDiagnostic, out DaxDiagnostic? depthDiagnostic)
    {
        depthDiagnostic = null;

        if (_depth < _options.MaximumNestingDepth)
        {
            _depth++;
            return true;
        }

        var span = CurrentSpan;
        if (callerOwnsDepthDiagnostic)
        {
            depthDiagnostic = Diagnostic(DaxParserDiagnosticCodes.MaximumNestingDepthExceeded, span);
            SkipCurrent();
        }
        else
        {
            SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.MaximumNestingDepthExceeded, span);
        }

        while (!AtRealEof && !AtResyncPoint()) SkipCurrent();
        _suppressExpressionExpected = true;
        return false;
    }

    private void CloseProduction() => _depth--;

    private List<GreenNode?> Scratch => _scratch ??= new List<GreenNode?>(8);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GreenSyntaxNode CachedNode(SyntaxKind kind, GreenNode? s0)
        => GreenFactory.TryGetSingletonNode(kind, s0)
            ?? (_activeNodeCache is not null ? _activeNodeCache.GetOrAdd(kind, s0) : GreenFactory.Node(kind, s0));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GreenSyntaxNode CachedNode(SyntaxKind kind, GreenNode? s0, GreenNode? s1)
        => _activeNodeCache is not null ? _activeNodeCache.GetOrAdd(kind, s0, s1) : GreenFactory.Node(kind, s0, s1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GreenSyntaxNode CachedNode(SyntaxKind kind, GreenNode? s0, GreenNode? s1, GreenNode? s2)
        => _activeNodeCache is not null ? _activeNodeCache.GetOrAdd(kind, s0, s1, s2) : GreenFactory.Node(kind, s0, s1, s2);

    private GreenSyntaxNode CachedArgumentList(GreenToken open, GreenSyntaxList list, GreenToken close)
    {
        if (ReferenceEquals(list, GreenSyntaxList.Empty))
            return GreenFactory.ArgumentList(open, list, close);
        return _activeNodeCache is not null
            ? _activeNodeCache.GetOrAdd(SyntaxKind.ArgumentList, open, list, close)
            : GreenFactory.ArgumentList(open, list, close);
    }

    private GreenSyntaxList CachedSingleList(GreenNode single)
        => _activeNodeCache is not null ? _activeNodeCache.GetOrAddList(single) : GreenFactory.SingleList(single, _onMaterialized);

    private GreenSyntaxList CachedSeparatedPair(GreenNode first, GreenToken separator, GreenNode second)
        => _activeNodeCache is not null ? _activeNodeCache.GetOrAddList(first, separator, second) : GreenFactory.SeparatedPair(first, separator, second, _onMaterialized);

    private GreenSyntaxList FinishScratchList(int mark)
    {
        var scratch = _scratch!;
        var count = scratch.Count - mark;
        GreenSyntaxList list;
        if (_activeNodeCache is not null)
        {
            list = count switch
            {
                0 => GreenSyntaxList.Empty,
                1 => _activeNodeCache.GetOrAddList(scratch[mark]),
                3 => _activeNodeCache.GetOrAddList(scratch[mark], scratch[mark + 1], scratch[mark + 2]),
                _ => GreenFactory.ListFromSlice(scratch, mark, count, null)
            };
        }
        else
        {
            list = GreenFactory.ListFromSlice(scratch, mark, count, _onMaterialized);
        }
        scratch.RemoveRange(mark, count);
        return list;
    }

    private GreenSyntaxList PollingList(IReadOnlyList<GreenNode?> children)
        => GreenFactory.List(children, _onMaterialized);

    private GreenSyntaxList PollingSeparatedList(IReadOnlyList<GreenNode> items, IReadOnlyList<GreenToken> separators)
        => GreenFactory.SeparatedList(items, separators, _onMaterialized);

    // ---- shared recovery ----

    private bool TryRejectKeywordName()
    {
        var kind = CurrentKind;
        if (!DaxSyntaxFacts.IsKeyword(kind)) return false;
        if (kind is SyntaxKind.VarKeyword or SyntaxKind.ReturnKeyword or SyntaxKind.NotKeyword or SyntaxKind.TotalKeyword) return false;
        if (IsQueryTopLevelBoundary(kind)) return false;

        SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.KeywordNotPermittedAsName, CurrentSpan);
        _suppressExpressionExpected = true;
        return true;
    }

    private GreenSyntaxNode MissingExpression()
    {
        if (_suppressExpressionExpected)
        {
            _suppressExpressionExpected = false;
            return GreenFactory.EmptyMissingExpression;
        }
        return GreenFactory.MissingExpression([Diagnostic(DaxParserDiagnosticCodes.ExpressionExpected, InsertionSpan)]);
    }
}
