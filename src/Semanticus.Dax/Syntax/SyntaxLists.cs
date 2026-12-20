using System.Collections;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>An ordered list of nodes in one slot. Immutable value type; default is empty.</summary>
public readonly struct SyntaxList<TNode> : IReadOnlyList<TNode> where TNode : SyntaxNode
{
    private readonly GreenSyntaxList? _green;
    private readonly SyntaxNode? _parent;
    private readonly DaxSyntaxTree? _tree;
    private readonly int _position;
    private readonly int _parentSlot;

    internal SyntaxList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree, int parentSlot = -1)
    {
        _green = green;
        _parent = parent;
        _tree = tree;
        _position = position;
        _parentSlot = parentSlot;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    internal SyntaxNode? Parent => _parent;
    internal DaxSyntaxTree? Tree => _tree;
    internal int Position => _position;
    internal int ParentSlot => _parentSlot;
    public int Count => _green?.SlotCount ?? 0;

    internal TNode GetNodeAt(int index, int position)
    {
        if (_parent is not null && _parentSlot >= 0)
            return (TNode)_parent.GetListElement(_parentSlot, _green!, index, position);
        return (TNode)((GreenSyntaxNode)_green!.GetSlot(index)!).CreateRed(_parent, position, _tree!);
    }

    public TNode this[int index]
    {
        get
        {
            if (_green is null || (uint)index >= (uint)_green.SlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            var position = _position;
            for (var i = 0; i < index; i++) position += _green.GetSlot(i)?.FullWidth ?? 0;
            return GetNodeAt(index, position);
        }
    }

    public TextSpan FullSpan => new(_position, _green?.FullWidth ?? 0);

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxList{TNode}"/>.</summary>
    public struct Enumerator : IEnumerator<TNode>
    {
        private readonly SyntaxList<TNode> _list;
        private int _index;
        private int _nextPosition;
        private TNode? _current;

        internal Enumerator(SyntaxList<TNode> list)
        {
            _list = list;
            _index = -1;
            _nextPosition = list._position;
            _current = null;
        }

        public readonly TNode Current => _current!;
        readonly object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var green = _list._green;
            if (green is null) return false;
            var next = _index + 1;
            if (next >= green.SlotCount)
            {
                _current = null;
                return false;
            }
            _index = next;
            var pos = _nextPosition;
            var slot = (GreenSyntaxNode)green.GetSlot(next)!;
            _nextPosition = pos + slot.FullWidth;
            _current = _list.GetNodeAt(next, pos);
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _nextPosition = _list._position;
            _current = null;
        }

        public readonly void Dispose() { }
    }

    public static SyntaxList<TNode> Create(IEnumerable<TNode> nodes)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        var items = nodes is ICollection<TNode> coll ? new List<GreenNode?>(coll.Count) : new List<GreenNode?>();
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
    private readonly DaxSyntaxTree? _tree;
    private readonly int _position;
    private readonly int _parentSlot;

    internal SeparatedSyntaxList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree, int parentSlot = -1)
    {
        _green = green;
        _parent = parent;
        _tree = tree;
        _position = position;
        _parentSlot = parentSlot;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    internal SyntaxNode? Parent => _parent;
    internal DaxSyntaxTree? Tree => _tree;
    internal int Position => _position;
    internal int ParentSlot => _parentSlot;
    private int SlotCount => _green?.SlotCount ?? 0;
    public int Count => (SlotCount + 1) / 2;
    public int SeparatorCount => SlotCount / 2;

    internal TNode GetNodeAtSlot(int slot, int position)
    {
        if (_parent is not null && _parentSlot >= 0)
            return (TNode)_parent.GetListElement(_parentSlot, _green!, slot, position);
        return (TNode)((GreenSyntaxNode)_green!.GetSlot(slot)!).CreateRed(_parent, position, _tree!);
    }

    internal SyntaxToken GetSeparatorAtSlot(int slot, int position)
        => new((GreenToken)_green!.GetSlot(slot)!, _parent, position, _tree);

    public TNode this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            var slot = index * 2;
            return GetNodeAtSlot(slot, SlotPosition(slot));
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
                : new SyntaxNodeOrToken(GetNodeAtSlot(slot, position));
            position += green.FullWidth;
        }
    }

    public TextSpan FullSpan => new(_position, _green?.FullWidth ?? 0);

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<TNode> IEnumerable<TNode>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SeparatedSyntaxList{TNode}"/>.</summary>
    public struct Enumerator : IEnumerator<TNode>
    {
        private readonly SeparatedSyntaxList<TNode> _list;
        private int _nextSlot;
        private int _nextPosition;
        private TNode? _current;

        internal Enumerator(SeparatedSyntaxList<TNode> list)
        {
            _list = list;
            _nextSlot = 0;
            _nextPosition = list._position;
            _current = null;
        }

        public readonly TNode Current => _current!;
        readonly object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var green = _list._green;
            if (green is null || _nextSlot >= green.SlotCount)
            {
                _current = null;
                return false;
            }

            var slot = _nextSlot;
            var pos = _nextPosition;
            var item = (GreenSyntaxNode)green.GetSlot(slot)!;
            var advance = item.FullWidth;
            var sepSlot = slot + 1;
            if (sepSlot < green.SlotCount)
                advance += green.GetSlot(sepSlot)!.FullWidth;

            _nextPosition = pos + advance;
            _nextSlot = slot + 2;
            _current = _list.GetNodeAtSlot(slot, pos);
            return true;
        }

        public void Reset()
        {
            _nextSlot = 0;
            _nextPosition = _list._position;
            _current = null;
        }

        public readonly void Dispose() { }
    }

    public static SeparatedSyntaxList<TNode> Create(IReadOnlyList<TNode> nodes, IReadOnlyList<SyntaxToken> separators)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (separators is null) throw new ArgumentNullException(nameof(separators));

        var items = new List<GreenNode>(nodes.Count);
        DaxSyntaxTree? tree = null;
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (node is null) throw new ArgumentException("A list element cannot be null.", nameof(nodes));
            tree ??= node.SyntaxTree;
            items.Add(node.Green);
        }

        var greenSeparators = new List<GreenToken>(separators.Count);
        for (var i = 0; i < separators.Count; i++)
        {
            var separator = separators[i];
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
    private readonly DaxSyntaxTree? _tree;
    private readonly int _position;

    internal SyntaxTokenList(GreenSyntaxList? green, SyntaxNode? parent, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _parent = parent;
        _tree = tree;
        _position = position;
    }

    internal GreenSyntaxList Green => _green ?? GreenSyntaxList.Empty;
    internal SyntaxNode? Parent => _parent;
    internal DaxSyntaxTree? Tree => _tree;
    internal int Position => _position;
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

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<SyntaxToken> IEnumerable<SyntaxToken>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxTokenList"/>.</summary>
    public struct Enumerator : IEnumerator<SyntaxToken>
    {
        private readonly SyntaxTokenList _list;
        private int _index;
        private int _nextPosition;
        private SyntaxToken _current;

        internal Enumerator(SyntaxTokenList list)
        {
            _list = list;
            _index = -1;
            _nextPosition = list._position;
            _current = default;
        }

        public readonly SyntaxToken Current => _current;
        readonly object IEnumerator.Current => _current;

        public bool MoveNext()
        {
            var green = _list._green;
            if (green is null) return false;
            var next = _index + 1;
            if (next >= green.SlotCount)
            {
                _current = default;
                return false;
            }
            _index = next;
            var pos = _nextPosition;
            var token = (GreenToken)green.GetSlot(next)!;
            _nextPosition = pos + token.FullWidth;
            _current = new SyntaxToken(token, _list._parent, pos, _list._tree);
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _nextPosition = _list._position;
            _current = default;
        }

        public readonly void Dispose() { }
    }

    public static SyntaxTokenList Create(IReadOnlyList<SyntaxToken> tokens)
    {
        if (tokens is null) throw new ArgumentNullException(nameof(tokens));
        var items = new List<GreenNode?>(tokens.Count);
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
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
    private readonly DaxSyntaxTree? _tree;
    private readonly int _position;

    internal SyntaxTriviaList(IReadOnlyList<GreenTrivia>? green, SyntaxToken token, int position, DaxSyntaxTree? tree)
    {
        _green = green;
        _token = token;
        _tree = tree;
        _position = position;
    }

    internal IReadOnlyList<GreenTrivia>? Green => _green;
    internal SyntaxToken Token => _token;
    internal int Position => _position;
    internal DaxSyntaxTree? Tree => _tree;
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

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<SyntaxTrivia> IEnumerable<SyntaxTrivia>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Zero-allocation value-type enumerator for <see cref="SyntaxTriviaList"/>.</summary>
    public struct Enumerator : IEnumerator<SyntaxTrivia>
    {
        private readonly SyntaxTriviaList _list;
        private int _index;
        private int _nextPosition;
        private SyntaxTrivia _current;

        internal Enumerator(SyntaxTriviaList list)
        {
            _list = list;
            _index = -1;
            _nextPosition = list._position;
            _current = default;
        }

        public readonly SyntaxTrivia Current => _current;
        readonly object IEnumerator.Current => _current;

        public bool MoveNext()
        {
            var green = _list._green;
            if (green is null) return false;
            var next = _index + 1;
            if (next >= green.Count)
            {
                _current = default;
                return false;
            }
            _index = next;
            var pos = _nextPosition;
            var trivia = green[next];
            _nextPosition = pos + trivia.FullWidth;
            _current = new SyntaxTrivia(trivia, _list._token, pos, _list._tree);
            return true;
        }

        public void Reset()
        {
            _index = -1;
            _nextPosition = _list._position;
            _current = default;
        }

        public readonly void Dispose() { }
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
