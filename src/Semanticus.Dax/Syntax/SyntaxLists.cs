using System.Collections;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>An ordered list of nodes in one slot. Immutable value type; default is empty.</summary>
public readonly struct SyntaxList<TNode> : IReadOnlyList<TNode> where TNode : SyntaxNode
{
    private readonly GreenSyntaxList? _green;
    private readonly SyntaxNode? _parent;
    private readonly int _position;
    private readonly DaxSyntaxTree? _tree;

    internal SyntaxList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _parent = parent;
        _position = position;
        _tree = tree;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    public int Count => _green?.SlotCount ?? 0;

    public TNode this[int index]
    {
        get
        {
            if (_green is null || (uint)index >= (uint)_green.SlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            var position = _position;
            for (var i = 0; i < index; i++) position += _green.GetSlot(i)?.FullWidth ?? 0;
            return (TNode)((GreenSyntaxNode)_green.GetSlot(index)!).CreateRed(_parent, position, _tree!);
        }
    }

    public TextSpan FullSpan => new(_position, _green?.FullWidth ?? 0);

    public Enumerator GetEnumerator() => new(_green, _parent, _position, _tree);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxList{TNode}"/>.</summary>
    public struct Enumerator : IEnumerator<TNode>
    {
        private readonly GreenSyntaxList? _green;
        private readonly SyntaxNode? _parent;
        private readonly DaxSyntaxTree? _tree;
        private readonly int _startPosition;
        private int _index;
        private int _position;
        private TNode? _current;

        internal Enumerator(GreenSyntaxList? green, SyntaxNode? parent, int startPosition, DaxSyntaxTree? tree)
        {
            _green = green;
            _parent = parent;
            _tree = tree;
            _startPosition = startPosition;
            _index = -1;
            _position = startPosition;
            _current = null;
        }

        public TNode Current => _current!;
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_green is null) return false;
            var next = _index + 1;
            if (next >= _green.SlotCount)
            {
                _current = null;
                return false;
            }
            _index = next;
            var slot = (GreenSyntaxNode)_green.GetSlot(next)!;
            _current = (TNode)slot.CreateRed(_parent, _position, _tree!);
            _position += slot.FullWidth;
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _position = _startPosition;
            _current = null;
        }

        public void Dispose() { }
    }

    public static SyntaxList<TNode> Create(IEnumerable<TNode> nodes)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        var items = new List<GreenNode?>();
        DaxSyntaxTree? tree = null;
        foreach (var node in nodes)
        {
            if (node is null) throw new ArgumentException("A list element cannot be null.", nameof(nodes));
            tree ??= node.SyntaxTree;
            items.Add(node.Green);
        }
        return new SyntaxList<TNode>(GreenFactory.List(items), null, 0, tree);
    }
}

/// <summary>A list of nodes separated by tokens, stored alternating (item, separator, item...).</summary>
public readonly struct SeparatedSyntaxList<TNode> : IReadOnlyList<TNode> where TNode : SyntaxNode
{
    private readonly GreenSyntaxList? _green;
    private readonly SyntaxNode? _parent;
    private readonly int _position;
    private readonly DaxSyntaxTree? _tree;

    internal SeparatedSyntaxList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _parent = parent;
        _position = position;
        _tree = tree;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    private int SlotCount => _green?.SlotCount ?? 0;
    public int Count => (SlotCount + 1) / 2;
    public int SeparatorCount => SlotCount / 2;

    public TNode this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            var slot = index * 2;
            return (TNode)((GreenSyntaxNode)_green!.GetSlot(slot)!).CreateRed(_parent, SlotPosition(slot), _tree!);
        }
    }

    public SyntaxToken GetSeparator(int index)
    {
        if ((uint)index >= (uint)SeparatorCount) throw new ArgumentOutOfRangeException(nameof(index));
        var slot = index * 2 + 1;
        return new SyntaxToken((GreenToken)_green!.GetSlot(slot)!, _parent, SlotPosition(slot), _tree);
    }

    public IEnumerable<SyntaxNodeOrToken> GetWithSeparators()
    {
        if (_green is null) yield break;
        var position = _position;
        for (var slot = 0; slot < _green.SlotCount; slot++)
        {
            var green = _green.GetSlot(slot);
            if (green is null) continue;
            yield return green is GreenToken token
                ? new SyntaxNodeOrToken(new SyntaxToken(token, _parent, position, _tree))
                : new SyntaxNodeOrToken(((GreenSyntaxNode)green).CreateRed(_parent, position, _tree!));
            position += green.FullWidth;
        }
    }

    public TextSpan FullSpan => new(_position, _green?.FullWidth ?? 0);

    public Enumerator GetEnumerator() => new(_green, _parent, _position, _tree);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SeparatedSyntaxList{TNode}"/>.</summary>
    public struct Enumerator : IEnumerator<TNode>
    {
        private readonly GreenSyntaxList? _green;
        private readonly SyntaxNode? _parent;
        private readonly DaxSyntaxTree? _tree;
        private readonly int _startPosition;
        private int _nextSlot;
        private int _position;
        private TNode? _current;

        internal Enumerator(GreenSyntaxList? green, SyntaxNode? parent, int startPosition, DaxSyntaxTree? tree)
        {
            _green = green;
            _parent = parent;
            _tree = tree;
            _startPosition = startPosition;
            _nextSlot = 0;
            _position = startPosition;
            _current = null;
        }

        public TNode Current => _current!;
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_green is null || _nextSlot >= _green.SlotCount)
            {
                _current = null;
                return false;
            }

            var slot = _nextSlot;
            var item = (GreenSyntaxNode)_green.GetSlot(slot)!;
            _current = (TNode)item.CreateRed(_parent, _position, _tree!);
            _position += item.FullWidth;

            var sepSlot = slot + 1;
            if (sepSlot < _green.SlotCount)
                _position += _green.GetSlot(sepSlot)!.FullWidth;

            _nextSlot = slot + 2;
            return true;
        }

        public void Reset()
        {
            _nextSlot = 0;
            _position = _startPosition;
            _current = null;
        }

        public void Dispose() { }
    }

    public static SeparatedSyntaxList<TNode> Create(IReadOnlyList<TNode> nodes, IReadOnlyList<SyntaxToken> separators)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (separators is null) throw new ArgumentNullException(nameof(separators));

        var items = new List<GreenNode>(nodes.Count);
        DaxSyntaxTree? tree = null;
        foreach (var node in nodes)
        {
            if (node is null) throw new ArgumentException("A list element cannot be null.", nameof(nodes));
            tree ??= node.SyntaxTree;
            items.Add(node.Green);
        }

        var greenSeparators = new List<GreenToken>(separators.Count);
        foreach (var separator in separators)
        {
            if (separator.Green is null) throw new ArgumentException("A separator cannot be a default SyntaxToken.", nameof(separators));
            greenSeparators.Add(separator.Green);
        }

        return new SeparatedSyntaxList<TNode>(GreenFactory.SeparatedList(items, greenSeparators), null, 0, tree);
    }

    private int SlotPosition(int slot)
    {
        var position = _position;
        for (var i = 0; i < slot; i++) position += _green!.GetSlot(i)?.FullWidth ?? 0;
        return position;
    }
}

/// <summary>An ordered list of tokens in one slot.</summary>
public readonly struct SyntaxTokenList : IReadOnlyList<SyntaxToken>
{
    private readonly GreenSyntaxList? _green;
    private readonly SyntaxNode? _parent;
    private readonly int _position;
    private readonly DaxSyntaxTree? _tree;

    internal SyntaxTokenList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _parent = parent;
        _position = position;
        _tree = tree;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    public int Count => _green?.SlotCount ?? 0;

    public SyntaxToken this[int index]
    {
        get
        {
            if (_green is null || (uint)index >= (uint)_green.SlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            var position = _position;
            for (var i = 0; i < index; i++) position += _green.GetSlot(i)?.FullWidth ?? 0;
            return new SyntaxToken((GreenToken)_green.GetSlot(index)!, _parent, position, _tree);
        }
    }

    public Enumerator GetEnumerator() => new(_green, _parent, _position, _tree);

    IEnumerator<SyntaxToken> IEnumerable<SyntaxToken>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxTokenList"/>.</summary>
    public struct Enumerator : IEnumerator<SyntaxToken>
    {
        private readonly GreenSyntaxList? _green;
        private readonly SyntaxNode? _parent;
        private readonly DaxSyntaxTree? _tree;
        private readonly int _startPosition;
        private int _index;
        private int _position;
        private SyntaxToken _current;

        internal Enumerator(GreenSyntaxList? green, SyntaxNode? parent, int startPosition, DaxSyntaxTree? tree)
        {
            _green = green;
            _parent = parent;
            _tree = tree;
            _startPosition = startPosition;
            _index = -1;
            _position = startPosition;
            _current = default;
        }

        public SyntaxToken Current => _current;
        object IEnumerator.Current => _current;

        public bool MoveNext()
        {
            if (_green is null) return false;
            var next = _index + 1;
            if (next >= _green.SlotCount)
            {
                _current = default;
                return false;
            }
            _index = next;
            var token = (GreenToken)_green.GetSlot(next)!;
            _current = new SyntaxToken(token, _parent, _position, _tree);
            _position += token.FullWidth;
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _position = _startPosition;
            _current = default;
        }

        public void Dispose() { }
    }

    public static SyntaxTokenList Create(IReadOnlyList<SyntaxToken> tokens)
    {
        if (tokens is null) throw new ArgumentNullException(nameof(tokens));
        var items = new List<GreenNode?>(tokens.Count);
        foreach (var token in tokens)
        {
            if (token.Green is null) throw new ArgumentException("A default SyntaxToken cannot be a list element.", nameof(tokens));
            items.Add(token.Green);
        }
        return new SyntaxTokenList(GreenFactory.List(items), null, 0, null);
    }
}

/// <summary>The trivia owned by one token on one side.</summary>
public readonly struct SyntaxTriviaList : IReadOnlyList<SyntaxTrivia>
{
    private readonly IReadOnlyList<GreenTrivia>? _green;
    private readonly SyntaxToken _token;
    private readonly int _position;
    private readonly DaxSyntaxTree? _tree;

    internal SyntaxTriviaList(IReadOnlyList<GreenTrivia>? green, SyntaxToken token, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _token = token;
        _position = position;
        _tree = tree;
    }

    public int Count => _green?.Count ?? 0;

    public SyntaxTrivia this[int index]
    {
        get
        {
            if (_green is null || (uint)index >= (uint)_green.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var position = _position;
            for (var i = 0; i < index; i++) position += _green[i].FullWidth;
            return new SyntaxTrivia(_green[index], _token, position, _tree);
        }
    }

    public Enumerator GetEnumerator() => new(_green, _token, _position, _tree);

    IEnumerator<SyntaxTrivia> IEnumerable<SyntaxTrivia>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxTriviaList"/>.</summary>
    public struct Enumerator : IEnumerator<SyntaxTrivia>
    {
        private readonly IReadOnlyList<GreenTrivia>? _green;
        private readonly SyntaxToken _token;
        private readonly DaxSyntaxTree? _tree;
        private readonly int _startPosition;
        private int _index;
        private int _position;
        private SyntaxTrivia _current;

        internal Enumerator(IReadOnlyList<GreenTrivia>? green, SyntaxToken token, int startPosition, DaxSyntaxTree? tree)
        {
            _green = green;
            _token = token;
            _tree = tree;
            _startPosition = startPosition;
            _index = -1;
            _position = startPosition;
            _current = default;
        }

        public SyntaxTrivia Current => _current;
        object IEnumerator.Current => _current;

        public bool MoveNext()
        {
            if (_green is null) return false;
            var next = _index + 1;
            if (next >= _green.Count)
            {
                _current = default;
                return false;
            }
            _index = next;
            var trivia = _green[next];
            _current = new SyntaxTrivia(trivia, _token, _position, _tree);
            _position += trivia.FullWidth;
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _position = _startPosition;
            _current = default;
        }

        public void Dispose() { }
    }
}

/// <summary>A child that may be a node or a token.</summary>
public readonly struct SyntaxNodeOrToken : IEquatable<SyntaxNodeOrToken>
{
    private readonly SyntaxNode? _node;
    private readonly SyntaxToken _token;

    internal SyntaxNodeOrToken(SyntaxNode node) { _node = node; _token = default; }
    internal SyntaxNodeOrToken(SyntaxToken token) { _node = null; _token = token; }

    public bool IsNode => _node is not null;
    public bool IsToken => _node is null && _token.Kind != SyntaxKind.None;
    public SyntaxKind Kind => _node?.Kind ?? _token.Kind;
    public SyntaxNode? AsNode() => _node;
    public SyntaxToken AsToken() => _token;
    public SyntaxNode? Parent => _node?.Parent ?? _token.Parent;
    public TextSpan Span => _node?.Span ?? _token.Span;
    public TextSpan FullSpan => _node?.FullSpan ?? _token.FullSpan;
    public string ToFullString() => _node?.ToFullString() ?? _token.ToFullString();
    public override string ToString() => _node?.ToString() ?? _token.ToString();

    public bool Equals(SyntaxNodeOrToken other) => ReferenceEquals(_node, other._node) && _token == other._token;
    public override bool Equals(object? obj) => obj is SyntaxNodeOrToken other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(_node, _token);
    public static bool operator ==(SyntaxNodeOrToken left, SyntaxNodeOrToken right) => left.Equals(right);
    public static bool operator !=(SyntaxNodeOrToken left, SyntaxNodeOrToken right) => !left.Equals(right);
}
