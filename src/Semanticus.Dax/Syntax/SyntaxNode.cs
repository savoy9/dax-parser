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
    // Stores SyntaxNode for direct node slots and SyntaxNode?[] for list slots.
    private object?[]? _materializedNodes;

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

            if (!matched.IsList)
            {
                currentOwner = !currentGreen.IsList
                    ? currentOwner.GetNode(matchedSlot)!
                    : ((GreenSyntaxNode)matched).CreateRed(currentOwner, childPos, _tree);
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
    {
        if (!descendIntoTrivia)
            return DescendantNodesFast(descendIntoChildren);

        return DescendantNodesWithTrivia(descendIntoChildren);
    }

    private IEnumerable<SyntaxNode> DescendantNodesFast(Func<SyntaxNode, bool>? descendIntoChildren)
    {
        if (descendIntoChildren is not null && !descendIntoChildren(this))
            yield break;

        var stack = new NodeWalkFrame[16];
        stack[0] = new NodeWalkFrame(this, 0, -1, Position, 0);
        var top = 1;

        while (top > 0)
        {
            var frame = stack[top - 1];
            var green = frame.Node.Green;

            if (frame.ListIndex >= 0)
            {
                var list = (GreenSyntaxList)green.GetSlot(frame.SlotIndex)!;
                var listCount = list.SlotCount;
                SyntaxNode? nextChild = null;
                var nextPos = 0;

                while (frame.ListIndex < listCount)
                {
                    var elemIdx = frame.ListIndex++;
                    var elem = list.GetSlot(elemIdx);
                    if (elem is null) continue;
                    var elemPos = frame.ListPosition;
                    frame.ListPosition = elemPos + elem.FullWidth;
                    if (elem.IsToken) continue;

                    nextChild = frame.Node.GetListElement(frame.SlotIndex, list, elemIdx, elemPos);
                    nextPos = elemPos;
                    break;
                }

                if (nextChild is not null)
                {
                    stack[top - 1] = frame;
                    yield return nextChild;
                    if (descendIntoChildren is null || descendIntoChildren(nextChild))
                    {
                        if (top == stack.Length) Array.Resize(ref stack, stack.Length * 2);
                        stack[top++] = new NodeWalkFrame(nextChild, 0, -1, nextPos, 0);
                    }
                    continue;
                }

                frame.ListIndex = -1;
                frame.SlotPosition += list.FullWidth;
                frame.SlotIndex++;
                stack[top - 1] = frame;
                continue;
            }

            var slotCount = green.SlotCount;
            SyntaxNode? childNode = null;
            var childPos = 0;
            var enteredList = false;

            while (frame.SlotIndex < slotCount)
            {
                var slot = green.GetSlot(frame.SlotIndex);
                if (slot is null) { frame.SlotIndex++; continue; }

                if (slot.IsList)
                {
                    frame.ListIndex = 0;
                    frame.ListPosition = frame.SlotPosition;
                    enteredList = true;
                    break;
                }

                var slotIdx = frame.SlotIndex++;
                var slotPos = frame.SlotPosition;
                frame.SlotPosition = slotPos + slot.FullWidth;
                if (slot.IsToken) continue;

                childNode = frame.Node.GetNodeAt(slotIdx, slotPos);
                childPos = slotPos;
                break;
            }

            if (enteredList)
            {
                stack[top - 1] = frame;
                continue;
            }

            if (childNode is not null)
            {
                stack[top - 1] = frame;
                yield return childNode;
                if (descendIntoChildren is null || descendIntoChildren(childNode))
                {
                    if (top == stack.Length) Array.Resize(ref stack, stack.Length * 2);
                    stack[top++] = new NodeWalkFrame(childNode, 0, -1, childPos, 0);
                }
                continue;
            }

            top--;
        }
    }

    private IEnumerable<SyntaxNode> DescendantNodesWithTrivia(Func<SyntaxNode, bool>? descendIntoChildren)
    {
        foreach (var item in DescendantNodesAndTokensCore(descendIntoChildren, descendIntoTrivia: true, yieldTokens: false))
            if (item.AsNode() is { } node)
                yield return node;
    }

    /// <summary>
    /// Enumerates all descendant syntax nodes and tokens in depth-first pre-order without recursion.
    /// </summary>
    public IEnumerable<SyntaxNodeOrToken> DescendantNodesAndTokens(Func<SyntaxNode, bool>? descendIntoChildren = null, bool descendIntoTrivia = false)
        => DescendantNodesAndTokensCore(descendIntoChildren, descendIntoTrivia, yieldTokens: true);

    private IEnumerable<SyntaxNodeOrToken> DescendantNodesAndTokensCore(
        Func<SyntaxNode, bool>? descendIntoChildren,
        bool descendIntoTrivia,
        bool yieldTokens)
    {
        if (descendIntoChildren is not null && !descendIntoChildren(this))
            yield break;

        var stack = new WalkFrame[16];
        stack[0] = WalkFrame.ForNode(this);
        var top = 1;

        while (top > 0)
        {
            var frame = stack[top - 1];
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryAdvanceNodeFrame(ref frame, out var child, out var hasNext))
                {
                    top--;
                    continue;
                }

                if (!hasNext)
                {
                    stack[top - 1] = frame;
                    continue;
                }

                stack[top - 1] = frame;

                if (child.AsNode() is { } node)
                {
                    yield return child;
                    if (descendIntoChildren is null || descendIntoChildren(node))
                        PushFrame(ref stack, ref top, WalkFrame.ForNode(node));
                    continue;
                }

                var token = child.AsToken();
                if (descendIntoTrivia && token.Green is { ContainsStructuredTrivia: true } greenToken)
                {
                    if (greenToken.TrailingTrivia.Count > 0)
                        PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.TrailingTrivia, token, token.Position + greenToken.LeadingTriviaWidth + greenToken.Text.Length));
                    if (yieldTokens)
                        PushFrame(ref stack, ref top, WalkFrame.Emit(token));
                    if (greenToken.LeadingTrivia.Count > 0)
                        PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.LeadingTrivia, token, token.Position));
                }
                else if (yieldTokens)
                {
                    yield return child;
                }
                continue;
            }

            if (frame.Kind == WalkFrameKind.Trivia)
            {
                var triviaList = frame.TriviaList!;
                if (frame.SlotIndex >= triviaList.Count)
                {
                    top--;
                    continue;
                }

                var trivia = triviaList[frame.SlotIndex++];
                var triviaPos = frame.SlotPosition;
                frame.SlotPosition = triviaPos + trivia.FullWidth;
                stack[top - 1] = frame;

                if (trivia.Structure is not null)
                {
                    var structure = new SyntaxTrivia(trivia, frame.Token, triviaPos, _tree).GetStructure();
                    if (structure is not null)
                    {
                        yield return new SyntaxNodeOrToken(structure);
                        if (descendIntoChildren is null || descendIntoChildren(structure))
                            PushFrame(ref stack, ref top, WalkFrame.ForNode(structure));
                    }
                }
                continue;
            }

            top--;
            yield return new SyntaxNodeOrToken(frame.Token);
        }
    }

    public IEnumerable<SyntaxToken> DescendantTokens(bool descendIntoStructuredTrivia = false)
    {
        var observer = DescendantTokenVisitObserver.Value;
        var stack = new WalkFrame[16];
        stack[0] = WalkFrame.ForNode(this);
        var top = 1;

        while (top > 0)
        {
            var frame = stack[top - 1];
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryAdvanceNodeFrame(ref frame, out var child, out var hasNext))
                {
                    top--;
                    continue;
                }

                if (!hasNext)
                {
                    stack[top - 1] = frame;
                    continue;
                }

                stack[top - 1] = frame;
                observer?.Invoke(child);

                if (child.AsNode() is { } node)
                {
                    PushFrame(ref stack, ref top, WalkFrame.ForNode(node));
                    continue;
                }

                var token = child.AsToken();
                if (descendIntoStructuredTrivia && token.Green is { ContainsStructuredTrivia: true } greenToken)
                {
                    if (greenToken.TrailingTrivia.Count > 0)
                        PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.TrailingTrivia, token, token.Position + greenToken.LeadingTriviaWidth + greenToken.Text.Length));
                    PushFrame(ref stack, ref top, WalkFrame.Emit(token));
                    if (greenToken.LeadingTrivia.Count > 0)
                        PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.LeadingTrivia, token, token.Position));
                }
                else
                {
                    yield return token;
                }
                continue;
            }

            if (frame.Kind == WalkFrameKind.Trivia)
            {
                var triviaList = frame.TriviaList!;
                if (frame.SlotIndex >= triviaList.Count)
                {
                    top--;
                    continue;
                }

                var trivia = triviaList[frame.SlotIndex++];
                var triviaPos = frame.SlotPosition;
                frame.SlotPosition = triviaPos + trivia.FullWidth;
                stack[top - 1] = frame;

                if (trivia.Structure is not null)
                {
                    var structure = new SyntaxTrivia(trivia, frame.Token, triviaPos, _tree).GetStructure();
                    if (structure is not null)
                        PushFrame(ref stack, ref top, WalkFrame.ForNode(structure));
                }
                continue;
            }

            top--;
            yield return frame.Token;
        }
    }

    public IEnumerable<SyntaxTrivia> DescendantTrivia(bool descendIntoStructuredTrivia = false)
    {
        if (!descendIntoStructuredTrivia)
        {
            foreach (var token in DescendantTokens())
            {
                foreach (var trivia in token.LeadingTrivia) yield return trivia;
                foreach (var trivia in token.TrailingTrivia) yield return trivia;
            }
            yield break;
        }

        var stack = new WalkFrame[16];
        stack[0] = WalkFrame.ForNode(this);
        var top = 1;

        while (top > 0)
        {
            var frame = stack[top - 1];
            if (frame.Kind == WalkFrameKind.Node)
            {
                if (!TryAdvanceNodeFrame(ref frame, out var child, out var hasNext))
                {
                    top--;
                    continue;
                }

                if (!hasNext)
                {
                    stack[top - 1] = frame;
                    continue;
                }

                stack[top - 1] = frame;

                if (child.AsNode() is { } node)
                {
                    PushFrame(ref stack, ref top, WalkFrame.ForNode(node));
                }
                else
                {
                    var token = child.AsToken();
                    if (token.Green is { } greenToken)
                    {
                        if (greenToken.TrailingTrivia.Count > 0)
                            PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.TrailingTrivia, token, token.Position + greenToken.LeadingTriviaWidth + greenToken.Text.Length));
                        if (greenToken.LeadingTrivia.Count > 0)
                            PushFrame(ref stack, ref top, WalkFrame.ForTrivia(greenToken.LeadingTrivia, token, token.Position));
                    }
                }
                continue;
            }

            var triviaList = frame.TriviaList!;
            if (frame.SlotIndex >= triviaList.Count)
            {
                top--;
                continue;
            }

            var greenTrivia = triviaList[frame.SlotIndex++];
            var triviaPos = frame.SlotPosition;
            frame.SlotPosition = triviaPos + greenTrivia.FullWidth;
            stack[top - 1] = frame;

            var current = new SyntaxTrivia(greenTrivia, frame.Token, triviaPos, _tree);
            yield return current;
            if (greenTrivia.Structure is not null && current.GetStructure() is { } structure)
                PushFrame(ref stack, ref top, WalkFrame.ForNode(structure));
        }
    }

    public SyntaxToken GetFirstToken(bool includeZeroWidth = false)
    {
        foreach (var token in DescendantTokens())
            if (includeZeroWidth || token.FullSpan.Length > 0)
                return token;
        return default;
    }

    public SyntaxToken GetLastToken(bool includeZeroWidth = false)
    {
        if (!includeZeroWidth && Green.FullWidth == 0) return default;

        var stack = new Stack<(SyntaxNode Parent, GreenNode Green, int Pos, bool IsRoot)>();
        stack.Push((this, Green, Position, true));

        while (stack.Count > 0)
        {
            var (parent, green, pos, isRoot) = stack.Pop();
            if (!includeZeroWidth && green.FullWidth == 0) continue;

            if (green is GreenToken token)
                return new SyntaxToken(token, parent, pos, _tree);

            var owner = isRoot ? parent : green.IsList ? parent : ((GreenSyntaxNode)green).CreateRed(parent, pos, _tree);
            var childPos = pos;
            for (var i = 0; i < green.SlotCount; i++)
            {
                var slot = green.GetSlot(i);
                if (slot is null) continue;
                if (includeZeroWidth || slot.FullWidth > 0)
                    stack.Push((owner, slot, childPos, false));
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
            ? owner.GetNode(directSlotIndex)!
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
                    ? currentOwner.GetNode(nextSlot)!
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
            ? owner.GetNode(directSlotIndex)!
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
                    ? currentOwner.GetNode(nextSlot)!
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private object?[] EnsureMaterializedArray()
        => _materializedNodes ?? Interlocked.CompareExchange(ref _materializedNodes, new object?[Green.SlotCount], null) ?? _materializedNodes!;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SyntaxNode GetNodeAt(int index, int position)
    {
        var cache = _materializedNodes;
        if (cache is not null && cache[index] is SyntaxNode fast)
            return fast;

        return GetNodeAtSlow(index, position);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetNodeAtSlow(int index, int position)
    {
        var cache = EnsureMaterializedArray();
        if (Volatile.Read(ref cache[index]) is SyntaxNode existing)
            return existing;

        var green = (GreenSyntaxNode)Green.GetSlot(index)!;
        var created = green.CreateRed(this, position, _tree);
        return (SyntaxNode)(Interlocked.CompareExchange(ref cache[index], created, null) ?? created);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
    {
        if (list.SlotCount == 1)
            return GetSingleListElement(parentSlot, list, position);

        var cache = _materializedNodes;
        if (cache is not null && cache[parentSlot] is SyntaxNode?[] listCache && listCache[listSlot] is { } fast)
            return fast;

        return GetListElementSlow(parentSlot, list, listSlot, position);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SyntaxNode GetSingleListElement(int parentSlot, GreenSyntaxList list, int position)
    {
        var cache = _materializedNodes;
        if (cache is not null && cache[parentSlot] is SyntaxNode fast)
            return fast;

        return GetSingleListElementSlow(parentSlot, list, position);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetSingleListElementSlow(int parentSlot, GreenSyntaxList list, int position)
    {
        var cache = EnsureMaterializedArray();
        if (Volatile.Read(ref cache[parentSlot]) is SyntaxNode existing)
            return existing;

        var created = ((GreenSyntaxNode)list.GetSlot(0)!).CreateRed(this, position, _tree);
        return (SyntaxNode)(Interlocked.CompareExchange(ref cache[parentSlot], created, null) ?? created);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode GetListElementSlow(int parentSlot, GreenSyntaxList list, int listSlot, int position)
    {
        var cache = EnsureMaterializedArray();
        var listCache = Volatile.Read(ref cache[parentSlot]) as SyntaxNode?[];
        if (listCache is null)
        {
            var createdArr = new SyntaxNode?[list.SlotCount];
            listCache = (SyntaxNode?[])(Interlocked.CompareExchange(ref cache[parentSlot], createdArr, null) ?? createdArr);
        }

        var existing = Volatile.Read(ref listCache[listSlot]);
        if (existing is not null) return existing;

        var created = ((GreenSyntaxNode)list.GetSlot(listSlot)!).CreateRed(this, position, _tree);
        return Interlocked.CompareExchange(ref listCache[listSlot], created, null) ?? created;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode? GetNode(int index)
    {
        var cache = _materializedNodes;
        if (cache is not null && cache[index] is SyntaxNode fast)
            return fast;

        return GetNodeSlow(index);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private SyntaxNode? GetNodeSlow(int index)
    {
        if (Green.GetSlot(index) is not GreenSyntaxNode green || green.IsList) return null;

        var cache = EnsureMaterializedArray();
        if (Volatile.Read(ref cache[index]) is SyntaxNode existing)
            return existing;

        var created = green.CreateRed(this, GetSlotOffset(index), _tree);
        return (SyntaxNode)(Interlocked.CompareExchange(ref cache[index], created, null) ?? created);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private protected SyntaxNode GetRequiredNode(int index)
        => GetNode(index) ?? throw new InvalidOperationException($"{Kind} slot {index} is required but the green slot is null.");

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
        => (TNode)new GreenSyntaxNode(Kind, s0, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1) where TNode : SyntaxNode
        => (TNode)new GreenSyntaxNode(Kind, s0, s1, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(GreenNode? s0, GreenNode? s1, GreenNode? s2) where TNode : SyntaxNode
        => (TNode)new GreenSyntaxNode(Kind, s0, s1, s2, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected TNode Detached<TNode>(params GreenNode?[] slots) where TNode : SyntaxNode
        => (TNode)new GreenSyntaxNode(Kind, slots, Green.Diagnostics).CreateRed(null, 0, _tree);

    private protected static GreenToken RequiredGreen(SyntaxToken token, string parameterName)
        => token.Green ?? throw new ArgumentException("A required token child cannot be a default SyntaxToken.", parameterName);

    private protected static GreenSyntaxNode RequiredGreen(SyntaxNode node, string parameterName)
        => node?.Green ?? throw new ArgumentNullException(parameterName);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void PushFrame(ref WalkFrame[] stack, ref int top, WalkFrame frame)
    {
        if (top == stack.Length) Array.Resize(ref stack, stack.Length * 2);
        stack[top++] = frame;
    }

    private static bool TryAdvanceNodeFrame(ref WalkFrame frame, out SyntaxNodeOrToken child, out bool hasNext)
    {
        var node = frame.Node!;
        var green = node.Green;

        if (frame.ListIndex >= 0)
        {
            var list = (GreenSyntaxList)green.GetSlot(frame.SlotIndex)!;
            var listCount = list.SlotCount;
            while (frame.ListIndex < listCount)
            {
                var elemIdx = frame.ListIndex++;
                var elem = list.GetSlot(elemIdx);
                if (elem is null) continue;
                var elemPos = frame.ListPosition;
                frame.ListPosition = elemPos + elem.FullWidth;
                child = elem is GreenToken tok
                    ? new SyntaxNodeOrToken(new SyntaxToken(tok, node, elemPos, node._tree))
                    : new SyntaxNodeOrToken(node.GetListElement(frame.SlotIndex, list, elemIdx, elemPos));
                hasNext = true;
                return true;
            }

            frame.ListIndex = -1;
            frame.SlotPosition += list.FullWidth;
            frame.SlotIndex++;
            child = default;
            hasNext = false;
            return true;
        }

        var slotCount = green.SlotCount;
        while (frame.SlotIndex < slotCount)
        {
            var slot = green.GetSlot(frame.SlotIndex);
            if (slot is null) { frame.SlotIndex++; continue; }

            if (slot.IsList)
            {
                frame.ListIndex = 0;
                frame.ListPosition = frame.SlotPosition;
                child = default;
                hasNext = false;
                return true;
            }

            var slotIdx = frame.SlotIndex++;
            var slotPos = frame.SlotPosition;
            frame.SlotPosition = slotPos + slot.FullWidth;
            child = slot is GreenToken tok
                ? new SyntaxNodeOrToken(new SyntaxToken(tok, node, slotPos, node._tree))
                : new SyntaxNodeOrToken(node.GetNodeAt(slotIdx, slotPos));
            hasNext = true;
            return true;
        }

        child = default;
        hasNext = false;
        return false;
    }

    private struct NodeWalkFrame(SyntaxNode node, int slotIndex, int listIndex, int slotPosition, int listPosition)
    {
        internal SyntaxNode Node = node;
        internal int SlotIndex = slotIndex;
        internal int ListIndex = listIndex;
        internal int SlotPosition = slotPosition;
        internal int ListPosition = listPosition;
    }

    private enum WalkFrameKind : byte
    {
        Node,
        Trivia,
        EmitToken
    }

    private struct WalkFrame
    {
        internal WalkFrameKind Kind;
        internal SyntaxNode? Node;
        internal IReadOnlyList<GreenTrivia>? TriviaList;
        internal SyntaxToken Token;
        internal int SlotIndex;
        internal int ListIndex;
        internal int SlotPosition;
        internal int ListPosition;

        internal static WalkFrame ForNode(SyntaxNode node) => new()
        {
            Kind = WalkFrameKind.Node,
            Node = node,
            SlotIndex = 0,
            ListIndex = -1,
            SlotPosition = node.Position,
            ListPosition = 0
        };

        internal static WalkFrame ForTrivia(IReadOnlyList<GreenTrivia> triviaList, SyntaxToken owner, int position) => new()
        {
            Kind = WalkFrameKind.Trivia,
            TriviaList = triviaList,
            Token = owner,
            SlotIndex = 0,
            SlotPosition = position
        };

        internal static WalkFrame Emit(SyntaxToken token) => new()
        {
            Kind = WalkFrameKind.EmitToken,
            Token = token
        };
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
