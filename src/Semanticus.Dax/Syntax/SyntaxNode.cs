using System.Buffers;
using System.Runtime.CompilerServices;
using Semanticus.Dax.Syntax.Green;
using Semanticus.Dax.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Public immutable red wrapper over a green syntax node, adding parent, absolute position,
/// typed children, and lazy materialization.
/// </summary>
public abstract class SyntaxNode
{
    internal readonly GreenSyntaxNode Green;
    private readonly DaxSyntaxTree _tree;

    internal virtual bool HasChildNodes => true;

    // Test seam: counts work pulled from the lazy token walk without changing the public surface.
    internal static readonly AsyncLocal<Action<SyntaxNodeOrToken>?> DescendantTokenVisitObserver = new();

    private protected SyntaxNode(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
    {
        Green = green;
        Parent = parent;
        Position = position;
        _tree = tree;
    }

    public SyntaxKind Kind => Green.Kind;
    public DaxSyntaxTree SyntaxTree => _tree;
    public SyntaxNode? Parent { get; }
    public int Position { get; }
    public TextSpan FullSpan => new(Position, Green.FullWidth);

    public TextSpan Span => TextSpan.FromBounds(
        Position + Green.GetLeadingTriviaWidth(),
        Position + Green.FullWidth - Green.GetTrailingTriviaWidth());

    public bool ContainsDiagnostics => Green.ContainsDiagnostics;
    public bool ContainsRecovery => Green.ContainsRecovery;
    public virtual bool IsRecoveryNode => false;

    /// <summary>Enumerates all ancestor nodes starting with <see cref="Parent"/> up to the syntax tree root.</summary>
    public IEnumerable<SyntaxNode> Ancestors()
    {
        for (var current = Parent; current is not null; current = current.Parent)
            yield return current;
    }

    /// <summary>Enumerates this node followed by all ancestor nodes up to the syntax tree root.</summary>
    public IEnumerable<SyntaxNode> AncestorsAndSelf()
    {
        for (var current = this; current is not null; current = current.Parent)
            yield return current;
    }

    /// <summary>
    /// Returns the nearest ancestor of type <typeparamref name="TNode"/> (including this node) matching
    /// an optional <paramref name="predicate"/>, or <c>null</c> if none is found.
    /// </summary>
    public TNode? FirstAncestorOrSelf<TNode>(Func<TNode, bool>? predicate = null) where TNode : SyntaxNode
    {
        for (var current = this; current is not null; current = current.Parent)
        {
            if (current is TNode typed && (predicate is null || predicate(typed)))
                return typed;
        }
        return null;
    }

    /// <summary>
    /// Finds the syntax token covering the UTF-16 <paramref name="position"/> within <see cref="FullSpan"/>
    /// without recursion (stack-safe at arbitrary depth).
    /// </summary>
    public SyntaxToken FindToken(int position, bool findInsideTrivia = false)
    {
        var fullSpan = FullSpan;
        if (position < fullSpan.Start || position > fullSpan.End)
            throw new ArgumentOutOfRangeException(nameof(position), position, $"Position must lie within {fullSpan}.");

        if (position == fullSpan.End)
            return GetLastToken(includeZeroWidth: true);

        SyntaxNode currentOwner = this;
        GreenNode currentGreen = Green;
        var currentPos = Position;
        var currentListSlot = -1;

        while (true)
        {
            if (currentGreen is GreenToken greenToken)
            {
                var token = new SyntaxToken(greenToken, currentOwner, currentPos, _tree);
                if (findInsideTrivia && greenToken.ContainsStructuredTrivia &&
                    TryFindStructuredTriviaNode(token, position, out var structure))
                {
                    currentOwner = structure;
                    currentGreen = structure.Green;
                    currentPos = structure.Position;
                    currentListSlot = -1;
                    continue;
                }
                return token;
            }

            var childPos = currentPos;
            GreenNode? matched = null;
            var matchedSlot = -1;
            var slotCount = currentGreen.SlotCount;
            for (var i = 0; i < slotCount; i++)
            {
                var slot = currentGreen.GetSlot(i);
                if (slot is null) continue;
                var slotEnd = childPos + slot.FullWidth;
                if (position < slotEnd)
                {
                    matched = slot;
                    matchedSlot = i;
                    break;
                }
                childPos = slotEnd;
            }

            if (matched is null)
                return GetLastToken(includeZeroWidth: true);

            if (matched is GreenToken matchedToken)
            {
                currentGreen = matchedToken;
                currentPos = childPos;
                continue;
            }

            if (matched.IsList)
            {
                currentListSlot = matchedSlot;
            }
            else
            {
                currentOwner = !currentGreen.IsList
                    ? currentOwner.GetNodeAt(matchedSlot, childPos)
                    : currentOwner.GetListElement(currentListSlot, (GreenSyntaxList)currentGreen, matchedSlot, childPos);
                currentListSlot = -1;
            }

            currentGreen = matched;
            currentPos = childPos;
        }
    }

    /// <summary>
    /// Finds the syntax node within this subtree whose <see cref="FullSpan"/> contains <paramref name="span"/>.
    /// </summary>
    public SyntaxNode FindNode(TextSpan span, bool findInsideTrivia = false, bool getInnermostNodeForTie = false)
    {
        if (!FullSpan.Contains(span))
            throw new ArgumentOutOfRangeException(nameof(span), span, $"Span must lie within {FullSpan}.");

        var token = FindToken(span.Start, findInsideTrivia);
        var node = token.Parent ?? this;

        while (!ReferenceEquals(node, this) && node.Parent is not null && !node.FullSpan.Contains(span))
            node = node.Parent;

        if (!getInnermostNodeForTie)
        {
            while (!ReferenceEquals(node, this) && node.Parent is { } parent && parent.FullSpan == node.FullSpan)
                node = parent;
        }

        return node;
    }

    private static bool TryFindStructuredTriviaNode(SyntaxToken token, int position, out SyntaxNode structure)
    {
        foreach (var trivia in token.LeadingTrivia)
        {
            if (trivia.HasStructure && trivia.Span.Contains(position) && trivia.GetStructure() is { } s)
            {
                structure = s;
                return true;
            }
        }
        foreach (var trivia in token.TrailingTrivia)
        {
            if (trivia.HasStructure && trivia.Span.Contains(position) && trivia.GetStructure() is { } s)
            {
                structure = s;
                return true;
            }
        }
        structure = null!;
        return false;
    }

    public IEnumerable<SyntaxNode> ChildNodes()
    {
        var position = Position;
        var slotCount = Green.SlotCount;
        for (var i = 0; i < slotCount; i++)
        {
            var slot = Green.GetSlot(i);
            if (slot is null) continue;

            if (slot.IsList)
            {
                var list = (GreenSyntaxList)slot;
                var elementPosition = position;
                var listCount = list.SlotCount;
                for (var j = 0; j < listCount; j++)
                {
                    var element = list.GetSlot(j);
                    if (element is null) continue;
                    if (!element.IsToken)
                        yield return GetListElement(i, list, j, elementPosition);
                    elementPosition += element.FullWidth;
                }
            }
            else if (!slot.IsToken)
            {
                yield return GetNodeAt(i, position);
            }

            position += slot.FullWidth;
        }
    }

    public IEnumerable<SyntaxNodeOrToken> ChildNodesAndTokens()
    {
        var position = Position;
        var slotCount = Green.SlotCount;
        for (var i = 0; i < slotCount; i++)
        {
            var slot = Green.GetSlot(i);
            if (slot is null) continue;

            if (slot.IsList)
            {
                var list = (GreenSyntaxList)slot;
                var elementPosition = position;
                var listCount = list.SlotCount;
                for (var j = 0; j < listCount; j++)
                {
                    var element = list.GetSlot(j);
                    if (element is null) continue;
                    yield return element is GreenToken token
                        ? new SyntaxNodeOrToken(new SyntaxToken(token, this, elementPosition, _tree))
                        : new SyntaxNodeOrToken(GetListElement(i, list, j, elementPosition));
                    elementPosition += element.FullWidth;
                }
            }
            else
            {
                yield return slot is GreenToken token
                    ? new SyntaxNodeOrToken(new SyntaxToken(token, this, position, _tree))
                    : new SyntaxNodeOrToken(GetNodeAt(i, position));
            }

            position += slot.FullWidth;
        }
    }

    /// <summary>
    /// Enumerates all descendant syntax nodes in depth-first pre-order without recursion.
    /// </summary>
    public IEnumerable<SyntaxNode> DescendantNodes(Func<SyntaxNode, bool>? descendIntoChildren = null, bool descendIntoTrivia = false)
        => descendIntoTrivia
            ? DescendantNodesWithTrivia(descendIntoChildren)
            : descendIntoChildren is null
                ? DescendantNodesFastNoFilter()
                : DescendantNodesFastFiltered(descendIntoChildren);

    private IEnumerable<SyntaxNode> DescendantNodesWithTrivia(Func<SyntaxNode, bool>? descendIntoChildren)
    {
        foreach (var item in DescendantNodesAndTokensCore(descendIntoChildren, descendIntoTrivia: true, yieldTokens: false))
            if (item.AsNode() is { } node)
                yield return node;
    }

    private IEnumerable<SyntaxNode> DescendantNodesFastNoFilter()
    {
        var stack = ArrayPool<FastWalkFrame>.Shared.Rent(16);
        var depth = 0;
        stack[depth++] = new FastWalkFrame(this);
        try
        {
            while (depth > 0)
            {
                if (!TryNextChildNode(ref stack[depth - 1], out var childNode))
                {
                    stack[--depth] = default;
                    continue;
                }

                yield return childNode;
                if (childNode.HasChildNodes)
                    PushFastFrame(ref stack, ref depth, new FastWalkFrame(childNode));
            }
        }
        finally
        {
            if (depth > 0) Array.Clear(stack, 0, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: false);
        }
    }

    private IEnumerable<SyntaxNode> DescendantNodesFastFiltered(Func<SyntaxNode, bool> descendIntoChildren)
    {
        if (!descendIntoChildren(this))
            yield break;

        var stack = ArrayPool<FastWalkFrame>.Shared.Rent(16);
        var depth = 0;
        stack[depth++] = new FastWalkFrame(this);
        try
        {
            while (depth > 0)
            {
                if (!TryNextChildNode(ref stack[depth - 1], out var childNode))
                {
                    stack[--depth] = default;
                    continue;
                }

                yield return childNode;
                if (childNode.HasChildNodes && descendIntoChildren(childNode))
                    PushFastFrame(ref stack, ref depth, new FastWalkFrame(childNode));
            }
        }
        finally
        {
            if (depth > 0) Array.Clear(stack, 0, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: false);
        }
    }

    /// <summary>
    /// Enumerates all descendant syntax nodes and tokens in depth-first pre-order without recursion.
    /// </summary>
    public IEnumerable<SyntaxNodeOrToken> DescendantNodesAndTokens(Func<SyntaxNode, bool>? descendIntoChildren = null, bool descendIntoTrivia = false)
        => descendIntoTrivia
            ? DescendantNodesAndTokensCore(descendIntoChildren, descendIntoTrivia: true, yieldTokens: true)
            : DescendantNodesAndTokensFast(descendIntoChildren);

    private IEnumerable<SyntaxNodeOrToken> DescendantNodesAndTokensFast(Func<SyntaxNode, bool>? descendIntoChildren)
    {
        if (descendIntoChildren is not null && !descendIntoChildren(this))
            yield break;

        var stack = ArrayPool<FastWalkFrame>.Shared.Rent(16);
        var depth = 0;
        stack[depth++] = new FastWalkFrame(this);
        try
        {
            while (depth > 0)
            {
                if (!TryNextFastChild(ref stack[depth - 1], out var child))
                {
                    stack[--depth] = default;
                    continue;
                }

                yield return child;
                if (child.AsNode() is { } node && (descendIntoChildren is null || descendIntoChildren(node)))
                    PushFastFrame(ref stack, ref depth, new FastWalkFrame(node));
            }
        }
        finally
        {
            if (depth > 0) Array.Clear(stack, 0, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: false);
        }
    }

    private IEnumerable<SyntaxNodeOrToken> DescendantNodesAndTokensCore(
        Func<SyntaxNode, bool>? descendIntoChildren,
        bool descendIntoTrivia,
        bool yieldTokens)
    {
        if (descendIntoChildren is not null && !descendIntoChildren(this))
            yield break;

        var stack = new Stack<NodeWalkFrame>();
        stack.Push(NodeWalkFrame.ForNode(this));

        while (stack.Count > 0)
        {
            var frame = stack.Pop();
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryNextChild(ref frame, out var child)) continue;

                stack.Push(frame);
                if (child.AsNode() is { } node)
                {
                    yield return child;
                    if (descendIntoChildren is null || descendIntoChildren(node))
                        stack.Push(NodeWalkFrame.ForNode(node));
                    continue;
                }

                var token = child.AsToken();
                if (descendIntoTrivia && token.Green is { ContainsStructuredTrivia: true })
                {
                    if (token.HasTrailingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.TrailingTrivia));
                    if (yieldTokens) stack.Push(NodeWalkFrame.ForToken(token));
                    if (token.HasLeadingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.LeadingTrivia));
                }
                else if (yieldTokens)
                {
                    yield return child;
                }
                continue;
            }

            if (frame.Kind == WalkFrameKind.Trivia)
            {
                if (frame.SlotIndex >= frame.Trivia.Count) continue;

                var item = frame.Trivia[frame.SlotIndex++];
                if (frame.SlotIndex < frame.Trivia.Count) stack.Push(frame);

                if (item.GetStructure() is { } structure)
                {
                    yield return new SyntaxNodeOrToken(structure);
                    if (descendIntoChildren is null || descendIntoChildren(structure))
                        stack.Push(NodeWalkFrame.ForNode(structure));
                }
                continue;
            }

            yield return new SyntaxNodeOrToken(frame.Token);
        }
    }

    public IEnumerable<SyntaxToken> DescendantTokens(bool descendIntoStructuredTrivia = false)
        => descendIntoStructuredTrivia
            ? DescendantTokensWithTrivia()
            : DescendantTokenVisitObserver.Value is { } observer
                ? DescendantTokensFastObserved(observer)
                : DescendantTokensFast();

    private IEnumerable<SyntaxToken> DescendantTokensFast()
    {
        var stack = ArrayPool<FastWalkFrame>.Shared.Rent(16);
        var depth = 0;
        stack[depth++] = new FastWalkFrame(this);
        try
        {
            while (TryStepNextToken(ref stack, ref depth, out var token))
                yield return token;
        }
        finally
        {
            if (depth > 0) Array.Clear(stack, 0, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: false);
        }
    }

    private IEnumerable<SyntaxToken> DescendantTokensFastObserved(Action<SyntaxNodeOrToken> observer)
    {
        var stack = ArrayPool<FastWalkFrame>.Shared.Rent(16);
        var depth = 0;
        stack[depth++] = new FastWalkFrame(this);
        try
        {
            while (depth > 0)
            {
                if (!TryNextFastChild(ref stack[depth - 1], out var child))
                {
                    stack[--depth] = default;
                    continue;
                }

                observer(child);
                if (child.AsNode() is { } node)
                {
                    PushFastFrame(ref stack, ref depth, new FastWalkFrame(node));
                }
                else
                {
                    yield return child.AsToken();
                }
            }
        }
        finally
        {
            if (depth > 0) Array.Clear(stack, 0, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: false);
        }
    }

    private static bool TryStepNextToken(ref FastWalkFrame[] stack, ref int depth, out SyntaxToken token)
    {
        while (depth > 0)
        {
            ref var frame = ref stack[depth - 1];
            var owner = frame.Owner;
            var green = owner.Green;
            var slotCount = green.SlotCount;

            while (frame.SlotIndex < slotCount)
            {
                var slot = green.GetSlot(frame.SlotIndex);
                if (slot is null) { frame.SlotIndex++; continue; }

                if (slot.IsList)
                {
                    if (frame.ListIndex < 0)
                    {
                        frame.ListIndex = 0;
                        frame.ListPosition = frame.Position;
                    }

                    var list = (GreenSyntaxList)slot;
                    var listCount = list.SlotCount;
                    while (frame.ListIndex < listCount)
                    {
                        var elemIdx = frame.ListIndex++;
                        var elem = list.GetSlot(elemIdx);
                        if (elem is null) continue;
                        var elemPos = frame.ListPosition;
                        frame.ListPosition += elem.FullWidth;

                        if (elem is GreenToken listTok)
                        {
                            token = new SyntaxToken(listTok, owner, elemPos, owner._tree);
                            return true;
                        }

                        if (elem.SlotCount == 0) continue;

                        var elemNode = owner.GetListElement(frame.SlotIndex, list, elemIdx, elemPos);
                        if (!elemNode.HasChildNodes && elem.SlotCount == 1 && elem.GetSlot(0) is GreenToken leafListTok)
                        {
                            token = new SyntaxToken(leafListTok, elemNode, elemPos, owner._tree);
                            return true;
                        }

                        PushFastFrame(ref stack, ref depth, new FastWalkFrame(elemNode));
                        goto NextFrame;
                    }

                    frame.Position += slot.FullWidth;
                    frame.SlotIndex++;
                    frame.ListIndex = -1;
                    continue;
                }

                var slotIdx = frame.SlotIndex++;
                var slotPos = frame.Position;
                frame.Position += slot.FullWidth;

                if (slot is GreenToken directTok)
                {
                    token = new SyntaxToken(directTok, owner, slotPos, owner._tree);
                    return true;
                }

                if (slot.SlotCount == 0) continue;

                var childNode = owner.GetNodeAt(slotIdx, slotPos);
                if (!childNode.HasChildNodes && slot.SlotCount == 1 && slot.GetSlot(0) is GreenToken leafTok)
                {
                    token = new SyntaxToken(leafTok, childNode, slotPos, owner._tree);
                    return true;
                }

                PushFastFrame(ref stack, ref depth, new FastWalkFrame(childNode));
                goto NextFrame;
            }

            stack[--depth] = default;
            NextFrame:;
        }

        token = default;
        return false;
    }

    private IEnumerable<SyntaxToken> DescendantTokensWithTrivia()
    {
        var stack = new Stack<NodeWalkFrame>();
        stack.Push(NodeWalkFrame.ForNode(this));

        while (stack.Count > 0)
        {
            var frame = stack.Pop();
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryNextChild(ref frame, out var child)) continue;

                stack.Push(frame);
                DescendantTokenVisitObserver.Value?.Invoke(child);
                if (child.AsNode() is { } node)
                {
                    stack.Push(NodeWalkFrame.ForNode(node));
                    continue;
                }

                var token = child.AsToken();
                if (token.Green is { ContainsStructuredTrivia: true })
                {
                    if (token.HasTrailingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.TrailingTrivia));
                    stack.Push(NodeWalkFrame.ForToken(token));
                    if (token.HasLeadingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.LeadingTrivia));
                }
                else
                {
                    yield return token;
                }
                continue;
            }

            if (frame.Kind == WalkFrameKind.Trivia)
            {
                if (frame.SlotIndex >= frame.Trivia.Count) continue;

                var item = frame.Trivia[frame.SlotIndex++];
                if (frame.SlotIndex < frame.Trivia.Count) stack.Push(frame);

                if (item.GetStructure() is { } structure)
                    stack.Push(NodeWalkFrame.ForNode(structure));
                continue;
            }

            yield return frame.Token;
        }
    }

    public IEnumerable<SyntaxTrivia> DescendantTrivia(bool descendIntoStructuredTrivia = false)
    {
        if (!descendIntoStructuredTrivia)
        {
            foreach (var token in DescendantTokens())
            {
                var leading = token.LeadingTrivia;
                for (var i = 0; i < leading.Count; i++) yield return leading[i];
                var trailing = token.TrailingTrivia;
                for (var i = 0; i < trailing.Count; i++) yield return trailing[i];
            }
            yield break;
        }

        var stack = new Stack<NodeWalkFrame>();
        stack.Push(NodeWalkFrame.ForNode(this));

        while (stack.Count > 0)
        {
            var frame = stack.Pop();
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryNextChild(ref frame, out var child)) continue;

                stack.Push(frame);
                if (child.AsNode() is { } node)
                {
                    stack.Push(NodeWalkFrame.ForNode(node));
                }
                else
                {
                    var token = child.AsToken();
                    if (token.HasTrailingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.TrailingTrivia));
                    if (token.HasLeadingTrivia) stack.Push(NodeWalkFrame.ForTrivia(token.LeadingTrivia));
                }
                continue;
            }

            if (frame.SlotIndex >= frame.Trivia.Count) continue;

            var current = frame.Trivia[frame.SlotIndex++];
            if (frame.SlotIndex < frame.Trivia.Count) stack.Push(frame);

            yield return current;
            if (current.GetStructure() is { } structure)
                stack.Push(NodeWalkFrame.ForNode(structure));
        }
    }

    private static bool TryNextChild(ref NodeWalkFrame frame, out SyntaxNodeOrToken child)
    {
        var owner = frame.Owner!;
        var green = owner.Green;
        var slotCount = green.SlotCount;

        while (frame.SlotIndex < slotCount)
        {
            var slot = green.GetSlot(frame.SlotIndex);
            if (slot is null) { frame.SlotIndex++; continue; }

            if (slot.IsList)
            {
                if (frame.ListIndex < 0)
                {
                    frame.ListIndex = 0;
                    frame.ListPosition = frame.Position;
                }

                var list = (GreenSyntaxList)slot;
                var listCount = list.SlotCount;
                while (frame.ListIndex < listCount)
                {
                    var elemIdx = frame.ListIndex++;
                    var elem = list.GetSlot(elemIdx);
                    if (elem is null) continue;
                    var elemPos = frame.ListPosition;
                    frame.ListPosition += elem.FullWidth;
                    child = elem is GreenToken token
                        ? new SyntaxNodeOrToken(new SyntaxToken(token, owner, elemPos, owner._tree))
                        : new SyntaxNodeOrToken(owner.GetListElement(frame.SlotIndex, list, elemIdx, elemPos));
                    return true;
                }

                frame.Position += slot.FullWidth;
                frame.SlotIndex++;
                frame.ListIndex = -1;
                continue;
            }

            var slotIdx = frame.SlotIndex++;
            var slotPos = frame.Position;
            frame.Position += slot.FullWidth;
            child = slot is GreenToken tok
                ? new SyntaxNodeOrToken(new SyntaxToken(tok, owner, slotPos, owner._tree))
                : new SyntaxNodeOrToken(owner.GetNodeAt(slotIdx, slotPos));
            return true;
        }

        child = default;
        return false;
    }

    public SyntaxToken GetFirstToken(bool includeZeroWidth = false)
    {
        if (!includeZeroWidth && DescendantTokenVisitObserver.Value is null)
        {
            if (Green.FullWidth == 0) return default;

            SyntaxNode currentOwner = this;
            GreenNode currentGreen = Green;
            var currentPos = Position;
            var currentListSlot = -1;

            while (true)
            {
                if (currentGreen is GreenToken found)
                    return new SyntaxToken(found, currentOwner, currentPos, _tree);

                var childPos = currentPos;
                var slotCount = currentGreen.SlotCount;
                GreenNode? next = null;
                var nextSlot = -1;
                for (var i = 0; i < slotCount; i++)
                {
                    var child = currentGreen.GetSlot(i);
                    if (child is null) continue;
                    if (child.FullWidth > 0)
                    {
                        next = child;
                        nextSlot = i;
                        break;
                    }
                    childPos += child.FullWidth;
                }

                if (next is null) return default;
                if (next.IsList)
                {
                    currentListSlot = nextSlot;
                }
                else if (next is not GreenToken)
                {
                    currentOwner = !currentGreen.IsList
                        ? currentOwner.GetNodeAt(nextSlot, childPos)
                        : currentOwner.GetListElement(currentListSlot, (GreenSyntaxList)currentGreen, nextSlot, childPos);
                    currentListSlot = -1;
                }

                currentGreen = next;
                currentPos = childPos;
            }
        }

        foreach (var token in DescendantTokens())
            return token;
        return default;
    }

    public SyntaxToken GetLastToken(bool includeZeroWidth = false)
    {
        if (!includeZeroWidth)
        {
            if (Green.FullWidth == 0) return default;

            SyntaxNode currentOwner = this;
            GreenNode currentGreen = Green;
            var currentPos = Position;
            var currentListSlot = -1;

            while (true)
            {
                if (currentGreen is GreenToken found)
                    return new SyntaxToken(found, currentOwner, currentPos, _tree);

                var childEnd = currentPos + currentGreen.FullWidth;
                GreenNode? next = null;
                var nextSlot = -1;
                var nextPos = 0;
                for (var i = currentGreen.SlotCount - 1; i >= 0; i--)
                {
                    var child = currentGreen.GetSlot(i);
                    if (child is null) continue;
                    childEnd -= child.FullWidth;
                    if (child.FullWidth > 0)
                    {
                        next = child;
                        nextSlot = i;
                        nextPos = childEnd;
                        break;
                    }
                }

                if (next is null) return default;
                if (next.IsList)
                {
                    currentListSlot = nextSlot;
                }
                else if (next is not GreenToken)
                {
                    currentOwner = !currentGreen.IsList
                        ? currentOwner.GetNodeAt(nextSlot, nextPos)
                        : currentOwner.GetListElement(currentListSlot, (GreenSyntaxList)currentGreen, nextSlot, nextPos);
                    currentListSlot = -1;
                }

                currentGreen = next;
                currentPos = nextPos;
            }
        }

        var stack = new Stack<(SyntaxNode Owner, GreenNode Green, GreenSyntaxList? List, int Pos, int ParentSlot, int SlotIndex)>();
        stack.Push((this, Green, null, Position, -1, -1));

        while (stack.Count > 0)
        {
            var (owner, green, list, pos, parentSlot, slotIndex) = stack.Pop();

            if (green is GreenToken token)
                return new SyntaxToken(token, owner, pos, _tree);

            var nextOwner = owner;
            if (slotIndex >= 0 && !green.IsList)
            {
                nextOwner = list is not null
                    ? owner.GetListElement(parentSlot, list, slotIndex, pos)
                    : owner.GetNodeAt(slotIndex, pos);
            }

            var isList = green.IsList;
            var childList = isList ? (GreenSyntaxList)green : null;
            var childParentSlot = isList ? parentSlot : -1;
            var childPos = pos;
            var slotCount = green.SlotCount;
            for (var i = 0; i < slotCount; i++)
            {
                var slot = green.GetSlot(i);
                if (slot is null) continue;
                var nextParentSlot = slot.IsList ? i : childParentSlot;
                stack.Push((nextOwner, slot, childList, childPos, nextParentSlot, i));
                childPos += slot.FullWidth;
            }
        }

        return default;
    }

    /// <summary>
    /// Iteratively locates the token immediately following or preceding <paramref name="childGreen"/> at
    /// <paramref name="childPos"/> inside the syntax tree (stack-safe at arbitrary depth).
    /// </summary>
    internal SyntaxToken GetAdjacentToken(GreenNode childGreen, int childPos, bool forward, bool includeZeroWidth)
    {
        SyntaxNode? current = this;
        var targetGreen = childGreen;
        var targetPos = childPos;

        while (current is not null)
        {
            var foundIndex = -1;
            var foundListIndex = -1;
            var pos = current.Position;
            var slotCount = current.Green.SlotCount;

            for (var i = 0; i < slotCount; i++)
            {
                var slot = current.Green.GetSlot(i);
                if (slot is null) continue;

                if (slot.IsList)
                {
                    var elemPos = pos;
                    for (var j = 0; j < slot.SlotCount; j++)
                    {
                        var elem = slot.GetSlot(j);
                        if (elem is null) continue;
                        if (ReferenceEquals(elem, targetGreen) && elemPos == targetPos)
                        {
                            foundIndex = i;
                            foundListIndex = j;
                            break;
                        }
                        elemPos += elem.FullWidth;
                    }
                    if (foundIndex >= 0) break;
                }
                else if (ReferenceEquals(slot, targetGreen) && pos == targetPos)
                {
                    foundIndex = i;
                    break;
                }

                pos += slot.FullWidth;
            }

            if (foundIndex >= 0)
            {
                var adjacent = forward
                    ? FindSiblingTokenForward(current, foundIndex, foundListIndex, includeZeroWidth)
                    : FindSiblingTokenBackward(current, foundIndex, foundListIndex, includeZeroWidth);
                if (adjacent.Kind != SyntaxKind.None)
                    return adjacent;
            }

            targetGreen = current.Green;
            targetPos = current.Position;
            current = current.Parent;
        }

        return default;
    }

    private SyntaxToken FindSiblingTokenForward(SyntaxNode owner, int startSlot, int startListIndex, bool includeZeroWidth)
    {
        var slotPos = owner.GetSlotOffset(startSlot);
        var slotCount = owner.Green.SlotCount;

        for (var i = startSlot; i < slotCount; i++)
        {
            var slot = owner.Green.GetSlot(i);
            if (slot is null) continue;

            if (slot.IsList)
            {
                var firstElem = i == startSlot ? startListIndex + 1 : 0;
                var elemPos = slotPos;
                for (var j = 0; j < slot.SlotCount; j++)
                {
                    var elem = slot.GetSlot(j);
                    if (elem is null) continue;
                    if (j >= firstElem)
                    {
                        var token = FirstTokenInSlot(owner, elem, elemPos, directSlotIndex: -1, includeZeroWidth);
                        if (token.Kind != SyntaxKind.None) return token;
                    }
                    elemPos += elem.FullWidth;
                }
            }
            else if (i > startSlot)
            {
                var token = FirstTokenInSlot(owner, slot, slotPos, directSlotIndex: i, includeZeroWidth);
                if (token.Kind != SyntaxKind.None) return token;
            }

            slotPos += slot.FullWidth;
        }

        return default;
    }

    private SyntaxToken FindSiblingTokenBackward(SyntaxNode owner, int startSlot, int startListIndex, bool includeZeroWidth)
    {
        var slotPos = owner.GetSlotOffset(startSlot);

        for (var i = startSlot; i >= 0; i--)
        {
            var slot = owner.Green.GetSlot(i);
            if (slot is null)
            {
                if (i > 0) slotPos -= owner.Green.GetSlot(i - 1)?.FullWidth ?? 0;
                continue;
            }

            if (slot.IsList)
            {
                var lastElem = i == startSlot ? startListIndex - 1 : slot.SlotCount - 1;
                if (lastElem >= 0)
                {
                    var elemPos = slotPos + slot.FullWidth;
                    for (var j = slot.SlotCount - 1; j >= 0; j--)
                    {
                        var elem = slot.GetSlot(j);
                        if (elem is null) continue;
                        elemPos -= elem.FullWidth;
                        if (j <= lastElem)
                        {
                            var token = LastTokenInSlot(owner, elem, elemPos, directSlotIndex: -1, includeZeroWidth);
                            if (token.Kind != SyntaxKind.None) return token;
                        }
                    }
                }
            }
            else if (i < startSlot)
            {
                var token = LastTokenInSlot(owner, slot, slotPos, directSlotIndex: i, includeZeroWidth);
                if (token.Kind != SyntaxKind.None) return token;
            }

            if (i > 0) slotPos -= owner.Green.GetSlot(i - 1)?.FullWidth ?? 0;
        }

        return default;
    }

    private SyntaxToken FirstTokenInSlot(SyntaxNode owner, GreenNode slot, int pos, int directSlotIndex, bool includeZeroWidth)
    {
        if (!includeZeroWidth && slot.FullWidth == 0) return default;
        if (slot is GreenToken tok) return new SyntaxToken(tok, owner, pos, _tree);
        var node = directSlotIndex >= 0
            ? owner.GetNodeAt(directSlotIndex, pos)
            : ((GreenSyntaxNode)slot).CreateRed(owner, pos, _tree);
        if (includeZeroWidth) return node.GetFirstToken(includeZeroWidth: true);

        // Any node with FullWidth > 0 contains at least one non-zero-width token, so direct descent needs no stack.
        SyntaxNode currentOwner = node;
        GreenNode currentGreen = node.Green;
        var currentPos = node.Position;
        while (true)
        {
            if (currentGreen is GreenToken found)
                return new SyntaxToken(found, currentOwner, currentPos, _tree);

            var childPos = currentPos;
            var slotCount = currentGreen.SlotCount;
            GreenNode? next = null;
            var nextSlot = -1;
            for (var i = 0; i < slotCount; i++)
            {
                var child = currentGreen.GetSlot(i);
                if (child is null) continue;
                if (child.FullWidth > 0)
                {
                    next = child;
                    nextSlot = i;
                    break;
                }
                childPos += child.FullWidth;
            }
            if (next is null) return default;
            if (!next.IsList && next is GreenSyntaxNode nextNode)
            {
                currentOwner = !currentGreen.IsList
                    ? currentOwner.GetNodeAt(nextSlot, childPos)
                    : nextNode.CreateRed(currentOwner, childPos, _tree);
            }
            currentGreen = next;
            currentPos = childPos;
        }
    }

    private SyntaxToken LastTokenInSlot(SyntaxNode owner, GreenNode slot, int pos, int directSlotIndex, bool includeZeroWidth)
    {
        if (!includeZeroWidth && slot.FullWidth == 0) return default;
        if (slot is GreenToken tok) return new SyntaxToken(tok, owner, pos, _tree);
        var node = directSlotIndex >= 0
            ? owner.GetNodeAt(directSlotIndex, pos)
            : ((GreenSyntaxNode)slot).CreateRed(owner, pos, _tree);
        if (includeZeroWidth) return node.GetLastToken(includeZeroWidth: true);

        SyntaxNode currentOwner = node;
        GreenNode currentGreen = node.Green;
        var currentPos = node.Position;
        while (true)
        {
            if (currentGreen is GreenToken found)
                return new SyntaxToken(found, currentOwner, currentPos, _tree);

            var childEnd = currentPos + currentGreen.FullWidth;
            GreenNode? next = null;
            var nextSlot = -1;
            var nextPos = 0;
            for (var i = currentGreen.SlotCount - 1; i >= 0; i--)
            {
                var child = currentGreen.GetSlot(i);
                if (child is null) continue;
                childEnd -= child.FullWidth;
                if (child.FullWidth > 0)
                {
                    next = child;
                    nextSlot = i;
                    nextPos = childEnd;
                    break;
                }
            }
            if (next is null) return default;
            if (!next.IsList && next is GreenSyntaxNode nextNode)
            {
                currentOwner = !currentGreen.IsList
                    ? currentOwner.GetNodeAt(nextSlot, nextPos)
                    : nextNode.CreateRed(currentOwner, nextPos, _tree);
            }
            currentGreen = next;
            currentPos = nextPos;
        }
    }

    public IReadOnlyList<DaxDiagnostic> GetDiagnostics()
    {
        if (!Green.ContainsDiagnostics) return Array.Empty<DaxDiagnostic>();
        var collected = new List<DaxDiagnostic>();
        DiagnosticCollector.Collect(Green, collected);
        return DiagnosticCollector.Sorted(collected);
    }

    /// <summary>
    /// Returns <c>true</c> if this syntax subtree and <paramref name="other"/> have identical structure,
    /// token kinds, missing flags, and token text. When <paramref name="ignoreTrivia"/> is <c>true</c>
    /// (the default), comments and whitespace are ignored. Runs iteratively (stack-safe at arbitrary depth).
    /// </summary>
    public bool IsEquivalentTo(SyntaxNode? other, bool ignoreTrivia = true)
    {
        if (other is null) return false;
        if (ReferenceEquals(Green, other.Green)) return true;
        return AreGreenNodesEquivalent(Green, other.Green, ignoreTrivia);
    }

    internal static bool AreGreenNodesEquivalent(GreenNode leftRoot, GreenNode rightRoot, bool ignoreTrivia)
    {
        if (ReferenceEquals(leftRoot, rightRoot)) return true;

        var stack = new Stack<(GreenNode Left, GreenNode Right)>();
        stack.Push((leftRoot, rightRoot));

        while (stack.Count > 0)
        {
            var (a, b) = stack.Pop();
            if (ReferenceEquals(a, b)) continue;
            if (a.Kind != b.Kind || a.IsToken != b.IsToken || a.IsList != b.IsList || a.SlotCount != b.SlotCount)
                return false;

            if (a is GreenToken ta)
            {
                var tb = (GreenToken)b;
                if (ta.IsMissing != tb.IsMissing || !string.Equals(ta.Text, tb.Text, StringComparison.Ordinal))
                    return false;

                if (!ignoreTrivia)
                {
                    if (!CompareTriviaLists(ta.LeadingTrivia, tb.LeadingTrivia, stack) ||
                        !CompareTriviaLists(ta.TrailingTrivia, tb.TrailingTrivia, stack))
                        return false;
                }
                continue;
            }

            var count = a.SlotCount;
            for (var i = count - 1; i >= 0; i--)
            {
                var sa = a.GetSlot(i);
                var sb = b.GetSlot(i);
                if (ReferenceEquals(sa, sb)) continue;
                if (sa is null || sb is null) return false;
                stack.Push((sa, sb));
            }
        }

        return true;
    }

    private static bool CompareTriviaLists(
        IReadOnlyList<GreenTrivia> left,
        IReadOnlyList<GreenTrivia> right,
        Stack<(GreenNode Left, GreenNode Right)> stack)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        for (var i = 0; i < left.Count; i++)
        {
            var ta = left[i];
            var tb = right[i];
            if (ReferenceEquals(ta, tb)) continue;
            if (ta.Kind != tb.Kind || ta.HasStructure != tb.HasStructure) return false;
            if (ta.HasStructure)
            {
                stack.Push((ta.Structure!, tb.Structure!));
            }
            else if (!string.Equals(ta.Text, tb.Text, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    public string ToFullString() => Green.ToFullString();

    public override string ToString()
    {
        var full = Green.ToFullString();
        var start = Green.GetLeadingTriviaWidth();
        var length = Green.FullWidth - start - Green.GetTrailingTriviaWidth();
        return full.Substring(start, length);
    }

    public void WriteTo(TextWriter writer)
    {
        if (writer is null) throw new ArgumentNullException(nameof(writer));
        writer.Write(ToFullString());
    }

    public abstract void Accept(DaxSyntaxVisitor visitor);
    public abstract TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor);

    // ---- slot access & update helpers ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected int GetSlotOffset(int index)
    {
        var offset = Position;
        for (var i = 0; i < index; i++) offset += Green.GetSlot(i)?.FullWidth ?? 0;
        return offset;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxToken GetToken(int index)
        => Green.GetSlot(index) is GreenToken token
            ? new SyntaxToken(token, this, GetSlotOffset(index), _tree)
            : default;

    internal virtual SyntaxNode GetNodeAt(int index, int position)
        => throw new InvalidOperationException($"{Kind} has no child node at slot {index}.");

    internal virtual SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => throw new InvalidOperationException($"{Kind} has no child syntax list at slot {parentSlot}.");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetInlineSlot0(ref SyntaxNode? field)
        => field ?? GetInlineSlotSlow(ref field, 0, Position);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetInlineSlot(ref SyntaxNode? field, int index)
        => field ?? GetInlineSlotSlow(ref field, index, GetSlotOffset(index));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode? GetInlineOptionalSlot(ref SyntaxNode? field, int index)
    {
        if (field is { } fast) return fast;
        return Green.GetSlot(index) is GreenSyntaxNode green && !green.IsList
            ? GetInlineSlotSlow(ref field, index, GetSlotOffset(index))
            : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetInlineSlotAt(ref SyntaxNode? field, int index, int position)
        => field ?? GetInlineSlotSlow(ref field, index, position);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetInlineSlotSlow(ref SyntaxNode? field, int index, int position)
    {
        var existing = Volatile.Read(ref field);
        if (existing is not null) return existing;

        var created = ((GreenSyntaxNode)Green.GetSlot(index)!).CreateRed(this, position, _tree);
        return Interlocked.CompareExchange(ref field, created, null) ?? created;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetSingleListElement(ref object? field, GreenSyntaxList list, int listSlot, int position)
    {
        var cache = field;
        var slotCount = list.SlotCount;
        var isSeparated = slotCount >= 2 && list.GetSlot(1) is GreenToken;
        if (slotCount == 1 || (slotCount == 2 && isSeparated))
        {
            if (cache is SyntaxNode single)
                return single;
        }
        else if (cache is SyntaxNode?[] directList)
        {
            var cacheIndex = isSeparated ? (listSlot >> 1) : listSlot;
            if (directList[cacheIndex] is { } fast)
                return fast;
        }

        return GetSingleListElementSlow(ref field, list, listSlot, position);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetSingleListElementSlow(ref object? field, GreenSyntaxList list, int listSlot, int position)
    {
        var slotCount = list.SlotCount;
        var isSeparated = slotCount >= 2 && list.GetSlot(1) is GreenToken;
        if (slotCount == 1 || (slotCount == 2 && isSeparated))
        {
            if (Volatile.Read(ref field) is SyntaxNode existingSingle)
                return existingSingle;

            var singleItem = ((GreenSyntaxNode)list.GetSlot(0)!).CreateRed(this, position, _tree);
            return (SyntaxNode)(Interlocked.CompareExchange(ref field, singleItem, null) ?? singleItem);
        }

        var cacheIndex = isSeparated ? (listSlot >> 1) : listSlot;
        var cacheLength = isSeparated ? ((slotCount + 1) >> 1) : slotCount;
        var directList = Volatile.Read(ref field) as SyntaxNode?[];
        if (directList is null)
        {
            var createdList = new SyntaxNode?[cacheLength];
            directList = (SyntaxNode?[])(Interlocked.CompareExchange(ref field, createdList, null) ?? createdList);
        }

        var existingDirect = Volatile.Read(ref directList[cacheIndex]);
        if (existingDirect is not null) return existingDirect;

        var directItem = ((GreenSyntaxNode)list.GetSlot(listSlot)!).CreateRed(this, position, _tree);
        return Interlocked.CompareExchange(ref directList[cacheIndex], directItem, null) ?? directItem;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private object?[] EnsureMultiArray(ref object?[]? field)
    {
        var existing = Volatile.Read(ref field);
        if (existing is not null) return existing;

        var created = new object?[Green.SlotCount];
        return Interlocked.CompareExchange(ref field, created, null) ?? created;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode? GetMultiNode(ref object?[]? field, int index)
    {
        var arr = field;
        if (arr is not null && arr[index] is SyntaxNode fast)
            return fast;
        return Green.GetSlot(index) is GreenSyntaxNode green && !green.IsList
            ? GetMultiNodeAtSlow(ref field, index, GetSlotOffset(index))
            : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetRequiredMultiNode(ref object?[]? field, int index)
        => GetMultiNode(ref field, index)
           ?? throw new InvalidOperationException($"{Kind} slot {index} is required but the green slot is null.");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetMultiNodeAt(ref object?[]? field, int index, int position)
    {
        var arr = field;
        if (arr is not null && arr[index] is SyntaxNode fast)
            return fast;
        return GetMultiNodeAtSlow(ref field, index, position);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetMultiNodeAtSlow(ref object?[]? field, int index, int position)
    {
        var cache = EnsureMultiArray(ref field);
        if (Volatile.Read(ref cache[index]) is SyntaxNode existing)
            return existing;

        var node = ((GreenSyntaxNode)Green.GetSlot(index)!).CreateRed(this, position, _tree);
        return (SyntaxNode)(Interlocked.CompareExchange(ref cache[index], node, null) ?? node);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetMultiListElement(ref object?[]? field, int parentSlot, GreenSyntaxList list, int listSlot, int position)
    {
        var arr = field;
        if (arr is not null)
        {
            var slotCount = list.SlotCount;
            var isSeparated = slotCount >= 2 && list.GetSlot(1) is GreenToken;
            if (slotCount == 1 || (slotCount == 2 && isSeparated))
            {
                if (arr[parentSlot] is SyntaxNode fastSingle)
                    return fastSingle;
            }
            else if (arr[parentSlot] is SyntaxNode?[] listCache)
            {
                var cacheIndex = isSeparated ? (listSlot >> 1) : listSlot;
                if (listCache[cacheIndex] is { } fast)
                    return fast;
            }
        }

        return GetMultiListElementSlow(ref field, parentSlot, list, listSlot, position);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetMultiListElementSlow(ref object?[]? field, int parentSlot, GreenSyntaxList list, int listSlot, int position)
    {
        var cache = EnsureMultiArray(ref field);
        var slotCount = list.SlotCount;
        var isSeparated = slotCount >= 2 && list.GetSlot(1) is GreenToken;
        if (slotCount == 1 || (slotCount == 2 && isSeparated))
        {
            if (Volatile.Read(ref cache[parentSlot]) is SyntaxNode existing)
                return existing;
            var created = ((GreenSyntaxNode)list.GetSlot(0)!).CreateRed(this, position, _tree);
            return (SyntaxNode)(Interlocked.CompareExchange(ref cache[parentSlot], created, null) ?? created);
        }

        var cacheIndex = isSeparated ? (listSlot >> 1) : listSlot;
        var cacheLength = isSeparated ? ((slotCount + 1) >> 1) : slotCount;
        var listCache = Volatile.Read(ref cache[parentSlot]) as SyntaxNode?[];
        if (listCache is null)
        {
            var createdArr = new SyntaxNode?[cacheLength];
            listCache = (SyntaxNode?[])(Interlocked.CompareExchange(ref cache[parentSlot], createdArr, null) ?? createdArr);
        }

        var existingItem = Volatile.Read(ref listCache[cacheIndex]);
        if (existingItem is not null) return existingItem;

        var item = ((GreenSyntaxNode)list.GetSlot(listSlot)!).CreateRed(this, position, _tree);
        return Interlocked.CompareExchange(ref listCache[cacheIndex], item, null) ?? item;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxList<TNode> GetList<TNode>(int index) where TNode : SyntaxNode
        => Green.GetSlot(index) is GreenSyntaxList list
            ? new SyntaxList<TNode>(list, this, GetSlotOffset(index), _tree, index)
            : default;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SeparatedSyntaxList<TNode> GetSeparatedList<TNode>(int index) where TNode : SyntaxNode
        => Green.GetSlot(index) is GreenSyntaxList list
            ? new SeparatedSyntaxList<TNode>(list, this, GetSlotOffset(index), _tree, index)
            : default;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxTokenList GetTokenList(int index)
        => Green.GetSlot(index) is GreenSyntaxList list
            ? new SyntaxTokenList(list, this, GetSlotOffset(index), _tree)
            : default;

    private protected TNode Detached<TNode>(GreenNode? s0) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, s0, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, s0, s1, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1, GreenNode? s2) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, s0, s1, s2, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, s0, s1, s2, s3, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1, GreenNode? s2, GreenNode? s3, GreenNode? s4) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, s0, s1, s2, s3, s4, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(params GreenNode?[] slots) where TNode : SyntaxNode
        => (TNode)GreenSyntaxNode.Create(Kind, slots, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected static GreenToken RequiredGreen(SyntaxToken token, string parameterName)
        => token.Green ?? throw new ArgumentException("A required token child cannot be a default SyntaxToken.", parameterName);

    private protected static GreenSyntaxNode RequiredGreen(SyntaxNode node, string parameterName)
        => node?.Green ?? throw new ArgumentNullException(parameterName);

    private static void PushFastFrame(ref FastWalkFrame[] stack, ref int depth, in FastWalkFrame frame)
    {
        if (depth == stack.Length)
        {
            var next = ArrayPool<FastWalkFrame>.Shared.Rent(stack.Length * 2);
            Array.Copy(stack, next, depth);
            ArrayPool<FastWalkFrame>.Shared.Return(stack, clearArray: true);
            stack = next;
        }
        stack[depth++] = frame;
    }

    private static bool TryNextChildNode(ref FastWalkFrame frame, out SyntaxNode childNode)
    {
        var owner = frame.Owner;
        var green = owner.Green;
        var slotCount = green.SlotCount;

        while (frame.SlotIndex < slotCount)
        {
            var slot = green.GetSlot(frame.SlotIndex);
            if (slot is null) { frame.SlotIndex++; continue; }

            if (slot.IsToken)
            {
                frame.Position += slot.FullWidth;
                frame.SlotIndex++;
                continue;
            }

            if (slot.IsList)
            {
                if (frame.ListIndex < 0)
                {
                    frame.ListIndex = 0;
                    frame.ListPosition = frame.Position;
                }

                var list = (GreenSyntaxList)slot;
                var listCount = list.SlotCount;
                while (frame.ListIndex < listCount)
                {
                    var elemIdx = frame.ListIndex++;
                    var elem = list.GetSlot(elemIdx);
                    if (elem is null) continue;
                    var elemPos = frame.ListPosition;
                    frame.ListPosition += elem.FullWidth;
                    if (elem.IsToken) continue;
                    childNode = owner.GetListElement(frame.SlotIndex, list, elemIdx, elemPos);
                    return true;
                }

                frame.Position += slot.FullWidth;
                frame.SlotIndex++;
                frame.ListIndex = -1;
                continue;
            }

            var slotIdx = frame.SlotIndex++;
            var slotPos = frame.Position;
            frame.Position += slot.FullWidth;
            childNode = owner.GetNodeAt(slotIdx, slotPos);
            return true;
        }

        childNode = null!;
        return false;
    }

    private static bool TryNextFastChild(ref FastWalkFrame frame, out SyntaxNodeOrToken child)
    {
        var owner = frame.Owner;
        var green = owner.Green;
        var slotCount = green.SlotCount;

        while (frame.SlotIndex < slotCount)
        {
            var slot = green.GetSlot(frame.SlotIndex);
            if (slot is null) { frame.SlotIndex++; continue; }

            if (slot.IsList)
            {
                if (frame.ListIndex < 0)
                {
                    frame.ListIndex = 0;
                    frame.ListPosition = frame.Position;
                }

                var list = (GreenSyntaxList)slot;
                var listCount = list.SlotCount;
                while (frame.ListIndex < listCount)
                {
                    var elemIdx = frame.ListIndex++;
                    var elem = list.GetSlot(elemIdx);
                    if (elem is null) continue;
                    var elemPos = frame.ListPosition;
                    frame.ListPosition += elem.FullWidth;
                    child = elem is GreenToken tok
                        ? new SyntaxNodeOrToken(new SyntaxToken(tok, owner, elemPos, owner._tree))
                        : new SyntaxNodeOrToken(owner.GetListElement(frame.SlotIndex, list, elemIdx, elemPos));
                    return true;
                }

                frame.Position += slot.FullWidth;
                frame.SlotIndex++;
                frame.ListIndex = -1;
                continue;
            }

            var slotIdx = frame.SlotIndex++;
            var slotPos = frame.Position;
            frame.Position += slot.FullWidth;
            child = slot is GreenToken token
                ? new SyntaxNodeOrToken(new SyntaxToken(token, owner, slotPos, owner._tree))
                : new SyntaxNodeOrToken(owner.GetNodeAt(slotIdx, slotPos));
            return true;
        }

        child = default;
        return false;
    }

    private struct FastWalkFrame
    {
        internal readonly SyntaxNode Owner;
        internal int SlotIndex;
        internal int ListIndex;
        internal int Position;
        internal int ListPosition;

        internal FastWalkFrame(SyntaxNode owner)
        {
            Owner = owner;
            SlotIndex = 0;
            ListIndex = -1;
            Position = owner.Position;
            ListPosition = 0;
        }
    }

    private enum WalkFrameKind : byte
    {
        Node = 0,
        Trivia = 1,
        Token = 2
    }

    private struct NodeWalkFrame
    {
        internal readonly SyntaxNode? Owner;
        internal readonly SyntaxTriviaList Trivia;
        internal readonly SyntaxToken Token;
        internal readonly WalkFrameKind Kind;
        internal int SlotIndex;
        internal int ListIndex;
        internal int Position;
        internal int ListPosition;

        private NodeWalkFrame(SyntaxNode? owner, SyntaxTriviaList trivia, SyntaxToken token, WalkFrameKind kind, int position)
        {
            Owner = owner;
            Trivia = trivia;
            Token = token;
            Kind = kind;
            SlotIndex = 0;
            ListIndex = -1;
            Position = position;
            ListPosition = 0;
        }

        internal static NodeWalkFrame ForNode(SyntaxNode node) => new(node, default, default, WalkFrameKind.Node, node.Position);
        internal static NodeWalkFrame ForTrivia(SyntaxTriviaList trivia) => new(null, trivia, default, WalkFrameKind.Trivia, 0);
        internal static NodeWalkFrame ForToken(SyntaxToken token) => new(null, default, token, WalkFrameKind.Token, 0);
    }
}

/// <summary>Iteratively collects attached diagnostics from a green subtree, pruning clean subtrees.</summary>
internal static class DiagnosticCollector
{
    internal static void Collect(GreenNode green, List<DaxDiagnostic> into)
    {
        if (!green.ContainsDiagnostics) return;

        var stack = new Stack<GreenNode>();
        stack.Push(green);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node.Diagnostics is { } own) into.AddRange(own);

            if (node is GreenToken token)
            {
                for (var i = token.TrailingTrivia.Count - 1; i >= 0; i--)
                    if (token.TrailingTrivia[i].ContainsDiagnostics) stack.Push(token.TrailingTrivia[i]);
                for (var i = token.LeadingTrivia.Count - 1; i >= 0; i--)
                    if (token.LeadingTrivia[i].ContainsDiagnostics) stack.Push(token.LeadingTrivia[i]);
                continue;
            }

            if (node is GreenTrivia trivia)
            {
                if (trivia.Structure is { ContainsDiagnostics: true } structure) stack.Push(structure);
                continue;
            }

            for (var i = node.SlotCount - 1; i >= 0; i--)
                if (node.GetSlot(i) is { ContainsDiagnostics: true } slot)
                    stack.Push(slot);
        }
    }

    internal static IReadOnlyList<DaxDiagnostic> Sorted(List<DaxDiagnostic> diagnostics)
        => diagnostics.Count <= 1 ? diagnostics : diagnostics.OrderBy(d => d.Span.Start).ToArray();
}
