using System.Diagnostics;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax.Parsing;

/// <summary>
/// Handwritten recursive-descent parser over A1's flat token stream. Never re-lexes or merges tokens.
/// Reads <see cref="DaxParseOptions.TargetCapabilities"/> zero times.
/// </summary>
internal sealed partial class Parser
{
    private const int CancellationPollBound = 256;

    private readonly DaxParseOptions _options;
    private readonly IReadOnlyList<DaxToken> _raw;
    private readonly GreenToken[] _tokens;
    private readonly int _logicalEofIndex;
    private readonly CancellationToken _ct;
    private readonly Action<int>? _checkpointObserver;
    private readonly Action<int>? _materializationCheckpointObserver;
    private readonly Action? _onMaterialized;

    private int _index;
    private int _lastCheckpoint;
    private int _materializedCount;
    private int _lastMaterializationCheckpoint;
    private DaxToken? _lastAccepted;

    private int _depth;
    internal int FinalNestingDepth => _depth;

    private int _parenDepth;
    private int _braceDepth;
    private int _listDepth;
    private bool _inQuery;
    private bool _inDefineSection;
    private bool _inVisualShape;

    private Resync _resync = Resync.Root;
    private bool _suppressExpressionExpected;

    private List<GreenToken>? _pendingSkipped;
    private List<DaxDiagnostic>? _pendingSkippedDiagnostics;

    internal Parser(DaxSourceText text, DaxParseOptions options, CancellationToken cancellationToken, Action<int>? checkpointObserver, Action<int>? materializationCheckpointObserver = null)
    {
        _options = options;
        _ct = cancellationToken;
        _checkpointObserver = checkpointObserver;
        _materializationCheckpointObserver = materializationCheckpointObserver;
        _onMaterialized = materializationCheckpointObserver is not null || cancellationToken.CanBeCanceled ? NoteMaterialized : null;

        var lexResult = DaxLexer.Lex(text, null, cancellationToken);
        _raw = lexResult.Tokens;

        var lexicalDiagnostics = lexResult.Diagnostics.Count > 0 ? new LexicalDiagnosticIndex(lexResult) : null;
        _tokens = new GreenToken[_raw.Count];
        for (var i = 0; i < _raw.Count; i++) _tokens[i] = Materialize(_raw[i], lexicalDiagnostics);
        _logicalEofIndex = _raw.Count >= 2 && _raw[_raw.Count - 2].IsTerminalRecovery ? _raw.Count - 2 : _raw.Count - 1;

        Debug.Assert(lexicalDiagnostics is null || lexicalDiagnostics.UnclaimedCount == 0, "A lexical diagnostic found no owning element.");
    }

    private GreenToken Materialize(DaxToken token, LexicalDiagnosticIndex? index)
    {
        var leading = MaterializeTrivia(token.LeadingTrivia, index);
        var own = index?.Take(token.Span);
        var trailing = MaterializeTrivia(token.TrailingTrivia, index);
        if (_onMaterialized is not null) NoteMaterialized();
        return GreenFactory.Token(token, leading, trailing, own, _onMaterialized);
    }

    private IReadOnlyList<GreenTrivia>? MaterializeTrivia(IReadOnlyList<DaxTrivia> trivia, LexicalDiagnosticIndex? index)
    {
        var count = trivia.Count;
        if (count == 0) return null;
        if (count == 1)
        {
            var single = GreenFactory.Trivia(trivia[0], index?.Take(trivia[0].Span));
            if (_onMaterialized is not null) NoteMaterialized();
            return GreenFactory.SingleTriviaArray(single);
        }
        var green = new GreenTrivia[count];
        for (var i = 0; i < count; i++)
        {
            green[i] = GreenFactory.Trivia(trivia[i], index?.Take(trivia[i].Span));
            if (_onMaterialized is not null) NoteMaterialized();
        }
        return green;
    }

    // ---- token access ----

    private DaxToken CurrentRaw => _raw[_index];
    private bool AtRealEof => _index == _raw.Count - 1;

    private SyntaxKind CurrentKind => _index >= _logicalEofIndex ? SyntaxKind.EndOfFileToken : _tokens[_index].Kind;

    private SyntaxKind PeekKind(int offset)
    {
        var i = _index + offset;
        return i >= _logicalEofIndex ? SyntaxKind.EndOfFileToken : _tokens[i].Kind;
    }

    private GreenToken Eat()
    {
        Poll();
        var token = _tokens[_index];
        if (_pendingSkipped is { Count: > 0 }) token = FlushPendingSkippedInto(token);
        _lastAccepted = _raw[_index];
        Advance();
        _suppressExpressionExpected = false;
        return token;
    }

    private void Advance()
    {
        if (_index < _raw.Count - 1) _index++;
    }

    private GreenToken Expect(SyntaxKind kind, string code)
        => CurrentKind == kind ? Eat() : InsertMissingToken(kind, code);

    private GreenToken InsertMissingToken(SyntaxKind kind, string code)
        => GreenFactory.MissingToken(kind, [Diagnostic(code, InsertionSpan)]);

    private TextSpan InsertionSpan
        => new(AtRealEof ? _lastAccepted?.Span.End ?? CurrentRaw.Span.Start : CurrentRaw.Span.Start, 0);

    private static DaxDiagnostic Diagnostic(string code, TextSpan span)
        => new(code, DaxParserDiagnosticCodes.GetDefaultSeverity(code), DaxParserDiagnosticCodes.GetDefaultMessage(code), span);

    private static GreenSyntaxNode WithDiagnostic(GreenSyntaxNode node, string code, TextSpan span)
        => (GreenSyntaxNode)node.WithAdditionalDiagnostics(Diagnostic(code, span));

    // ---- cancellation ----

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
           CurrentRaw.Text.Equals(keyword, StringComparison.OrdinalIgnoreCase);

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
           IsDefinitionAnnotationKeyword(CurrentRaw.Text);

    private bool IsMParameterOrEntityStart()
        => CurrentKind == SyntaxKind.IdentifierToken &&
           (CurrentRaw.Text.Equals("MPARAMETER", StringComparison.OrdinalIgnoreCase) ||
            CurrentRaw.Text.Equals("ENTITY", StringComparison.OrdinalIgnoreCase)) &&
           PeekKind(1) is SyntaxKind.IdentifierToken or SyntaxKind.QuotedIdentifierToken or SyntaxKind.BracketedIdentifierToken;

    private bool IsBlanksClauseStart()
        => CurrentKind == SyntaxKind.IdentifierToken &&
           CurrentRaw.Text.Equals("BLANKS", StringComparison.OrdinalIgnoreCase);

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

        if (_inVisualShape && (kind is SyntaxKind.AxisKeyword or SyntaxKind.GroupKeyword or SyntaxKind.TotalKeyword or SyntaxKind.DensifyKeyword || IsBlanksClauseStart()))
            return true;

        return false;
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
                (_inVisualShape && (kind is SyntaxKind.AxisKeyword or SyntaxKind.GroupKeyword or SyntaxKind.TotalKeyword or SyntaxKind.DensifyKeyword || IsBlanksClauseStart())),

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
                SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.LambdaOnlyAtUdfRoot, CurrentRaw.Span);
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
        => (_pendingSkippedDiagnostics ??= new List<DaxDiagnostic>()).Add(Diagnostic(code, TextSpan.FromBounds(_raw[firstIndex].Span.Start, _raw[endIndex - 1].Span.End)));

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

        var span = CurrentRaw.Span;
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

    private GreenSyntaxList PollingList(IReadOnlyList<GreenNode?> children)
        => GreenFactory.List(children, _onMaterialized);

    private GreenSyntaxList PollingSeparatedList(IReadOnlyList<GreenNode> items, IReadOnlyList<GreenToken> separators)
        => GreenFactory.SeparatedList(items, separators, _onMaterialized);

    // ---- shared recovery ----

    private bool TryRejectKeywordName()
    {
        var kind = CurrentKind;
        if (!DaxSyntaxFacts.IsKeyword(kind)) return false;
        if (kind is SyntaxKind.VarKeyword or SyntaxKind.ReturnKeyword or SyntaxKind.NotKeyword) return false;
        if (IsQueryTopLevelBoundary(kind)) return false;

        SkipCurrentWithDiagnostic(DaxParserDiagnosticCodes.KeywordNotPermittedAsName, CurrentRaw.Span);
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
