using System.Runtime.CompilerServices;
using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Roslyn-style immutable tree replacement helpers (<see cref="ReplaceNode{TRoot}"/>,
/// <see cref="ReplaceNodes{TRoot, TNode}"/>, <see cref="ReplaceToken{TRoot}"/>, and
/// <see cref="ReplaceTokens{TRoot}"/>). All operations run iteratively without recursion
/// or reflection and preserve structural sharing across untouched subtrees.
/// </summary>
public static class SyntaxNodeExtensions
{
    /// <summary>
    /// Returns a new tree rooted at a copy of <paramref name="root"/> with <paramref name="oldNode"/>
    /// replaced by <paramref name="newNode"/>. Preserves untouched green subtrees and runs iteratively.
    /// </summary>
    public static TRoot ReplaceNode<TRoot>(this TRoot root, SyntaxNode oldNode, SyntaxNode newNode)
        where TRoot : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        if (oldNode is null) throw new ArgumentNullException(nameof(oldNode));
        if (newNode is null) throw new ArgumentNullException(nameof(newNode));

        var rootKey = new NodeKey(root.Green, root.Position);
        var oldKey = new NodeKey(oldNode.Green, oldNode.Position);

        if (oldKey.Equals(rootKey))
        {
            if (ReferenceEquals(oldNode.Green, newNode.Green)) return root;
            return newNode as TRoot
                ?? throw new ArgumentException(
                    $"Replacement node of type '{newNode.GetType().Name}' cannot replace root of type '{typeof(TRoot).Name}'.",
                    nameof(newNode));
        }

        var marked = new HashSet<NodeKey>();
        if (!MarkAncestors(oldNode.Parent, rootKey, marked))
            throw new ArgumentException("The node to replace is not part of this syntax tree.", nameof(oldNode));

        if (ReferenceEquals(oldNode.Green, newNode.Green)) return root;

        var targets = new Dictionary<NodeKey, SyntaxNode>(1) { [oldKey] = oldNode };
        var rebuilt = RebuildIteratively(root, marked, targets, (_, _) => newNode, null, null);
        return WrapRoot<TRoot>(root, rebuilt);
    }

    /// <summary>
    /// Returns a new tree rooted at a copy of <paramref name="root"/> with every node in <paramref name="nodes"/>
    /// replaced by the result of <paramref name="computeReplacementNode"/>. When replaced nodes are nested,
    /// inner nodes are rewritten first and passed as the second argument (<c>rewrittenNode</c>) to the outer callback.
    /// </summary>
    public static TRoot ReplaceNodes<TRoot, TNode>(
        this TRoot root,
        IEnumerable<TNode> nodes,
        Func<TNode, TNode, SyntaxNode> computeReplacementNode)
        where TRoot : SyntaxNode
        where TNode : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (computeReplacementNode is null) throw new ArgumentNullException(nameof(computeReplacementNode));

        var rootKey = new NodeKey(root.Green, root.Position);
        var marked = new HashSet<NodeKey>();
        var targets = new Dictionary<NodeKey, SyntaxNode>();

        foreach (var node in nodes)
        {
            if (node is null) throw new ArgumentException("Nodes sequence cannot contain a null element.", nameof(nodes));
            var key = new NodeKey(node.Green, node.Position);
            if (!key.Equals(rootKey) && !MarkAncestors(node.Parent, rootKey, marked))
                throw new ArgumentException("One or more nodes to replace are not part of this syntax tree.", nameof(nodes));
            targets[key] = node;
        }

        if (targets.Count == 0) return root;

        var rebuilt = RebuildIteratively(
            root,
            marked,
            targets,
            (orig, rewritten) => computeReplacementNode((TNode)orig, (TNode)rewritten),
            null,
            null);
        return WrapRoot<TRoot>(root, rebuilt);
    }

    /// <summary>
    /// Returns a new tree rooted at a copy of <paramref name="root"/> with <paramref name="oldToken"/>
    /// replaced by <paramref name="newToken"/>. Preserves untouched green subtrees and runs iteratively.
    /// </summary>
    public static TRoot ReplaceToken<TRoot>(this TRoot root, SyntaxToken oldToken, SyntaxToken newToken)
        where TRoot : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        if (oldToken.Green is null) throw new ArgumentException("A default SyntaxToken cannot be replaced.", nameof(oldToken));
        if (newToken.Green is null) throw new ArgumentException("A default SyntaxToken cannot be used as a replacement.", nameof(newToken));

        var rootKey = new NodeKey(root.Green, root.Position);
        var marked = new HashSet<NodeKey>();
        if (!MarkAncestors(oldToken.Parent, rootKey, marked))
            throw new ArgumentException("The token to replace is not part of this syntax tree.", nameof(oldToken));

        if (ReferenceEquals(oldToken.Green, newToken.Green)) return root;

        var targets = new Dictionary<NodeKey, SyntaxToken>(1) { [new NodeKey(oldToken.Green, oldToken.Position)] = oldToken };
        var rebuilt = RebuildIteratively(root, marked, null, null, targets, (_, _) => newToken);
        return WrapRoot<TRoot>(root, rebuilt);
    }

    /// <summary>
    /// Returns a new tree rooted at a copy of <paramref name="root"/> with every token in <paramref name="tokens"/>
    /// replaced by the result of <paramref name="computeReplacementToken"/>. Runs iteratively without recursion.
    /// </summary>
    public static TRoot ReplaceTokens<TRoot>(
        this TRoot root,
        IEnumerable<SyntaxToken> tokens,
        Func<SyntaxToken, SyntaxToken, SyntaxToken> computeReplacementToken)
        where TRoot : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        if (tokens is null) throw new ArgumentNullException(nameof(tokens));
        if (computeReplacementToken is null) throw new ArgumentNullException(nameof(computeReplacementToken));

        var rootKey = new NodeKey(root.Green, root.Position);
        var marked = new HashSet<NodeKey>();
        var targets = new Dictionary<NodeKey, SyntaxToken>();

        foreach (var token in tokens)
        {
            if (token.Green is null) throw new ArgumentException("Tokens sequence cannot contain a default SyntaxToken.", nameof(tokens));
            if (!MarkAncestors(token.Parent, rootKey, marked))
                throw new ArgumentException("One or more tokens to replace are not part of this syntax tree.", nameof(tokens));
            targets[new NodeKey(token.Green, token.Position)] = token;
        }

        if (targets.Count == 0) return root;

        var rebuilt = RebuildIteratively(root, marked, null, null, targets, computeReplacementToken);
        return WrapRoot<TRoot>(root, rebuilt);
    }

    /// <summary>
    /// Returns a copy of <paramref name="node"/> with its leading trivia copied from <paramref name="source"/>'s
    /// first token and its trailing trivia copied from <paramref name="source"/>'s last token.
    /// Useful when pairing with <see cref="ReplaceNode{TRoot}"/> to preserve surrounding formatting.
    /// </summary>
    public static TNode WithTriviaFrom<TNode>(this TNode node, SyntaxNode source)
        where TNode : SyntaxNode
    {
        if (node is null) throw new ArgumentNullException(nameof(node));
        if (source is null) throw new ArgumentNullException(nameof(source));

        var first = node.GetFirstToken();
        if (first.Kind == SyntaxKind.None) return node;
        var last = node.GetLastToken();

        var srcFirst = source.GetFirstToken();
        var srcLast = source.GetLastToken();
        var leading = srcFirst.Kind != SyntaxKind.None ? (IEnumerable<SyntaxTrivia>)srcFirst.LeadingTrivia : Array.Empty<SyntaxTrivia>();
        var trailing = srcLast.Kind != SyntaxKind.None ? (IEnumerable<SyntaxTrivia>)srcLast.TrailingTrivia : Array.Empty<SyntaxTrivia>();

        if (first == last)
            return node.ReplaceToken(first, first.WithLeadingTrivia(leading).WithTrailingTrivia(trailing));

        return node.ReplaceTokens(
            [first, last],
            (orig, _) => orig == first ? orig.WithLeadingTrivia(leading) : orig.WithTrailingTrivia(trailing));
    }

    /// <summary>
    /// Returns a copy of <paramref name="node"/> with leading trivia removed from its first token and
    /// trailing trivia removed from its last token.
    /// </summary>
    public static TNode WithoutTrivia<TNode>(this TNode node)
        where TNode : SyntaxNode
    {
        if (node is null) throw new ArgumentNullException(nameof(node));

        var first = node.GetFirstToken();
        if (first.Kind == SyntaxKind.None) return node;
        var last = node.GetLastToken();

        if (!first.HasLeadingTrivia && !last.HasTrailingTrivia) return node;

        if (first == last)
            return node.ReplaceToken(first, first.WithoutTrivia());

        if (first.HasLeadingTrivia && last.HasTrailingTrivia)
        {
            return node.ReplaceTokens(
                [first, last],
                (orig, _) => orig == first
                    ? orig.WithLeadingTrivia(Array.Empty<SyntaxTrivia>())
                    : orig.WithTrailingTrivia(Array.Empty<SyntaxTrivia>()));
        }

        return first.HasLeadingTrivia
            ? node.ReplaceToken(first, first.WithLeadingTrivia(Array.Empty<SyntaxTrivia>()))
            : node.ReplaceToken(last, last.WithTrailingTrivia(Array.Empty<SyntaxTrivia>()));
    }

    /// <summary>
    /// Returns a copy of <paramref name="root"/> with all <see cref="SyntaxKind.EndOfLineTrivia"/> items
    /// normalized to <paramref name="newLine"/> (default <c>"\n"</c>). Returns <paramref name="root"/> unchanged
    /// when all line endings already match. Runs iteratively without recursion.
    /// </summary>
    public static TRoot NormalizeLineEndings<TRoot>(this TRoot root, string newLine = "\n")
        where TRoot : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        var normalizedTrivia = SyntaxTrivia.EndOfLine(newLine);

        List<SyntaxToken>? tokensToUpdate = null;
        foreach (var token in root.DescendantTokens())
        {
            if (NeedsLineEndingNormalization(token.LeadingTrivia, newLine) ||
                NeedsLineEndingNormalization(token.TrailingTrivia, newLine))
            {
                (tokensToUpdate ??= new List<SyntaxToken>()).Add(token);
            }
        }

        if (tokensToUpdate is null) return root;

        return root.ReplaceTokens(tokensToUpdate, (orig, _) =>
        {
            var updated = orig;
            if (NeedsLineEndingNormalization(orig.LeadingTrivia, newLine))
                updated = updated.WithLeadingTrivia(ReplaceLineEndings(orig.LeadingTrivia, normalizedTrivia));
            if (NeedsLineEndingNormalization(orig.TrailingTrivia, newLine))
                updated = updated.WithTrailingTrivia(ReplaceLineEndings(orig.TrailingTrivia, normalizedTrivia));
            return updated;
        });
    }

    private static bool NeedsLineEndingNormalization(SyntaxTriviaList list, string newLine)
    {
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            if (item.Kind == SyntaxKind.EndOfLineTrivia && !string.Equals(item.Text, newLine, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static List<SyntaxTrivia> ReplaceLineEndings(SyntaxTriviaList list, SyntaxTrivia normalized)
    {
        var result = new List<SyntaxTrivia>(list.Count);
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            result.Add(item.Kind == SyntaxKind.EndOfLineTrivia ? normalized : item);
        }
        return result;
    }

    /// <summary>
    /// Extracts and parses the contiguous <c>///</c> documentation comment block immediately preceding
    /// <paramref name="node"/>, or returns <c>null</c> if no documentation comment is attached.
    /// </summary>
    public static DaxDocComment? GetDocumentationComment(this SyntaxNode node)
        => DaxDocComment.Parse(node);

    /// <summary>
    /// Enumerates all comment trivia (<c>//</c>, <c>--</c>, <c>///</c>, and <c>/* ... */</c>) inside
    /// <paramref name="root"/> in source order without recursion.
    /// </summary>
    public static IEnumerable<SyntaxTrivia> GetComments(this SyntaxNode root)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        return GetCommentsCore(root);
    }

    private static IEnumerable<SyntaxTrivia> GetCommentsCore(SyntaxNode root)
    {
        foreach (var trivia in root.DescendantTrivia())
            if (DaxSyntaxFacts.IsCommentTrivia(trivia.Kind))
                yield return trivia;
    }

    /// <summary>
    /// Returns a new tree rooted at a copy of <paramref name="root"/> with all comment trivia removed
    /// while preserving whitespace, line endings, and code tokens. Returns <paramref name="root"/> unchanged
    /// when no comments are present. Runs iteratively without recursion.
    /// </summary>
    public static TRoot WithoutComments<TRoot>(this TRoot root)
        where TRoot : SyntaxNode
    {
        if (root is null) throw new ArgumentNullException(nameof(root));

        List<SyntaxToken>? tokensWithComments = null;
        foreach (var token in root.DescendantTokens())
        {
            if (ContainsComment(token.LeadingTrivia) || ContainsComment(token.TrailingTrivia))
                (tokensWithComments ??= new List<SyntaxToken>()).Add(token);
        }

        if (tokensWithComments is null) return root;

        return root.ReplaceTokens(tokensWithComments, static (orig, _) =>
        {
            var updated = orig;
            if (ContainsComment(orig.LeadingTrivia))
                updated = updated.WithLeadingTrivia(StripComments(orig.LeadingTrivia));
            if (ContainsComment(orig.TrailingTrivia))
                updated = updated.WithTrailingTrivia(StripComments(orig.TrailingTrivia));
            return updated;
        });
    }

    /// <summary>
    /// Enumerates all <see cref="CallExpressionSyntax"/> nodes in <paramref name="root"/>, optionally filtered
    /// case-insensitively by <paramref name="functionName"/> (for example, <c>"IFERROR"</c> or <c>"Demo.Total"</c>).
    /// </summary>
    public static IEnumerable<CallExpressionSyntax> GetFunctionCalls(this SyntaxNode root, string? functionName = null)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        return GetFunctionCallsCore(root, functionName);
    }

    private static IEnumerable<CallExpressionSyntax> GetFunctionCallsCore(SyntaxNode root, string? functionName)
    {
        foreach (var node in root.DescendantNodes())
        {
            if (node is CallExpressionSyntax call &&
                (functionName is null || call.FunctionName.Equals(functionName, StringComparison.OrdinalIgnoreCase)))
            {
                yield return call;
            }
        }
    }

    /// <summary>
    /// Enumerates all table-qualified column or measure references (<c>'Table'[Column]</c> or <c>Table[Column]</c>)
    /// in expression positions within <paramref name="root"/>, excluding definition header targets
    /// (such as <c>MEASURE 'Sales'[Total] = ...</c>).
    /// </summary>
    public static IEnumerable<QualifiedNameSyntax> GetQualifiedReferences(this SyntaxNode root)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        return GetQualifiedReferencesCore(root);
    }

    private static IEnumerable<QualifiedNameSyntax> GetQualifiedReferencesCore(SyntaxNode root)
    {
        foreach (var node in root.DescendantNodes())
            if (node is QualifiedNameSyntax qualified && !IsDefinitionTarget(qualified))
                yield return qualified;
    }

    /// <summary>
    /// Enumerates all standalone unqualified bracketed references (<c>[Measure]</c> or <c>[Column]</c>) in
    /// expression positions within <paramref name="root"/>, excluding qualified member parts
    /// (<c>'Sales'[Amount]</c>), variation suffixes (<c>.[Date]</c>) and definition header targets.
    /// </summary>
    public static IEnumerable<BracketedNameSyntax> GetUnqualifiedBracketedReferences(this SyntaxNode root)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        return GetUnqualifiedBracketedReferencesCore(root);
    }

    private static IEnumerable<BracketedNameSyntax> GetUnqualifiedBracketedReferencesCore(SyntaxNode root)
    {
        foreach (var node in root.DescendantNodes())
        {
            if (node is BracketedNameSyntax bracketed &&
                bracketed.Parent is not (QualifiedNameSyntax or VariationExpressionSyntax) &&
                !IsDefinitionTarget(bracketed))
            {
                yield return bracketed;
            }
        }
    }

    /// <summary>
    /// Enumerates all declared <c>VAR</c> identifier tokens in <paramref name="root"/> (both local
    /// <see cref="VariableDeclarationSyntax"/> and query <see cref="QueryVariableDefinitionSyntax"/>) in source order.
    /// </summary>
    public static IEnumerable<SyntaxToken> GetDeclaredVariables(this SyntaxNode root)
    {
        if (root is null) throw new ArgumentNullException(nameof(root));
        return GetDeclaredVariablesCore(root);
    }

    private static IEnumerable<SyntaxToken> GetDeclaredVariablesCore(SyntaxNode root)
    {
        foreach (var node in root.DescendantNodes())
        {
            if (node is VariableDeclarationSyntax localVar)
                yield return localVar.Identifier;
            else if (node is QueryVariableDefinitionSyntax queryVar)
                yield return queryVar.Identifier;
        }
    }

    private static bool IsDefinitionTarget(SyntaxNode node) => node.Parent switch
    {
        MeasureDefinitionSyntax m => ReferenceEquals(m.Name.Green, node.Green) && m.Name.Position == node.Position,
        ColumnDefinitionSyntax c => ReferenceEquals(c.Name.Green, node.Green) && c.Name.Position == node.Position,
        TableDefinitionSyntax t => ReferenceEquals(t.Name.Green, node.Green) && t.Name.Position == node.Position,
        FunctionDefinitionSyntax f => ReferenceEquals(f.Name.Green, node.Green) && f.Name.Position == node.Position,
        MParameterDefinitionSyntax mp => ReferenceEquals(mp.Name.Green, node.Green) && mp.Name.Position == node.Position,
        EntityDefinitionSyntax e => ReferenceEquals(e.Name.Green, node.Green) && e.Name.Position == node.Position,
        FormulaDefinitionCompilationUnitSyntax fd => fd.TargetName is { } target && ReferenceEquals(target.Green, node.Green) && target.Position == node.Position,
        _ => false
    };

    private static bool ContainsComment(SyntaxTriviaList list)
    {
        for (var i = 0; i < list.Count; i++)
            if (DaxSyntaxFacts.IsCommentTrivia(list[i].Kind))
                return true;
        return false;
    }

    private static List<SyntaxTrivia> StripComments(SyntaxTriviaList list)
    {
        var kept = new List<SyntaxTrivia>(list.Count);
        for (var i = 0; i < list.Count; i++)
            if (!DaxSyntaxFacts.IsCommentTrivia(list[i].Kind))
                kept.Add(list[i]);
        return kept;
    }

    private static bool MarkAncestors(SyntaxNode? parent, NodeKey rootKey, HashSet<NodeKey> marked)
    {
        var chain = new List<NodeKey>();
        for (var current = parent; current is not null; current = current.Parent)
        {
            var key = new NodeKey(current.Green, current.Position);
            if (marked.Contains(key))
            {
                for (var i = 0; i < chain.Count; i++) marked.Add(chain[i]);
                return true;
            }

            chain.Add(key);
            if (key.Equals(rootKey))
            {
                for (var i = 0; i < chain.Count; i++) marked.Add(chain[i]);
                return true;
            }
        }

        return false;
    }

    private static GreenNode RebuildIteratively(
        SyntaxNode root,
        HashSet<NodeKey> marked,
        Dictionary<NodeKey, SyntaxNode>? nodeTargets,
        Func<SyntaxNode, SyntaxNode, SyntaxNode>? computeNode,
        Dictionary<NodeKey, SyntaxToken>? tokenTargets,
        Func<SyntaxToken, SyntaxToken, SyntaxToken>? computeToken)
    {
        var stack = new Stack<RebuildFrame>();
        stack.Push(new RebuildFrame(root.Green, root.Position, parentSlot: -1));

        while (true)
        {
            var frame = stack.Pop();

            if (frame.NextSlot < frame.SlotCount)
            {
                var slotIndex = frame.NextSlot++;
                var slot = frame.Green.GetSlot(slotIndex);
                var slotPos = frame.ChildPosition;
                if (slot is null)
                {
                    stack.Push(frame);
                    continue;
                }

                frame.ChildPosition += slot.FullWidth;

                if (slot is GreenToken token)
                {
                    if (tokenTargets is not null && tokenTargets.TryGetValue(new NodeKey(token, slotPos), out var origToken))
                    {
                        var replacement = computeToken!(origToken, origToken);
                        if (replacement.Green is null)
                            throw new InvalidOperationException("Replacement token callback returned a default SyntaxToken.");
                        if (!ReferenceEquals(replacement.Green, token))
                            frame.SetUpdatedSlot(slotIndex, replacement.Green);
                    }
                    stack.Push(frame);
                    continue;
                }

                var childNode = (GreenSyntaxNode)slot;
                var shouldDescend = childNode.IsList;
                if (!shouldDescend)
                {
                    var key = new NodeKey(childNode, slotPos);
                    shouldDescend = marked.Contains(key) || (nodeTargets is not null && nodeTargets.ContainsKey(key));
                }

                stack.Push(frame);
                if (shouldDescend)
                    stack.Push(new RebuildFrame(childNode, slotPos, parentSlot: slotIndex));
                continue;
            }

            GreenNode resultGreen = frame.Changed ? RebuildGreen(frame.Green, frame.UpdatedSlots!) : frame.Green;

            if (!frame.Green.IsList && nodeTargets is not null &&
                nodeTargets.TryGetValue(new NodeKey(frame.Green, frame.Position), out var origNode))
            {
                var rewrittenNode = frame.Changed
                    ? ((GreenSyntaxNode)resultGreen).CreateRed(null, 0, root.SyntaxTree)
                    : origNode;
                var replacement = computeNode!(origNode, rewrittenNode);
                if (replacement is null)
                    throw new InvalidOperationException("Replacement node callback returned null.");
                resultGreen = replacement.Green;
            }

            if (stack.Count == 0)
                return resultGreen;

            var parent = stack.Pop();
            if (!ReferenceEquals(resultGreen, parent.Green.GetSlot(frame.ParentSlot)))
                parent.SetUpdatedSlot(frame.ParentSlot, resultGreen);
            stack.Push(parent);
        }
    }

    private static GreenSyntaxNode RebuildGreen(GreenSyntaxNode original, GreenNode?[] slots)
    {
        if (original.IsList)
            return GreenSyntaxList.Create(slots, original.Diagnostics);

        return GreenSyntaxNode.Create(original.Kind, slots, original.Diagnostics);
    }

    private static TRoot WrapRoot<TRoot>(TRoot originalRoot, GreenNode rebuilt) where TRoot : SyntaxNode
    {
        if (ReferenceEquals(rebuilt, originalRoot.Green)) return originalRoot;
        var red = ((GreenSyntaxNode)rebuilt).CreateRed(null, 0, originalRoot.SyntaxTree);
        return red as TRoot
            ?? throw new InvalidOperationException(
                $"Rebuilt root of type '{red.GetType().Name}' is not assignable to '{typeof(TRoot).Name}'.");
    }

    private struct RebuildFrame
    {
        internal readonly GreenSyntaxNode Green;
        internal readonly int Position;
        internal readonly int SlotCount;
        internal readonly int ParentSlot;
        internal int NextSlot;
        internal int ChildPosition;
        internal GreenNode?[]? UpdatedSlots;
        internal bool Changed;

        internal RebuildFrame(GreenSyntaxNode green, int position, int parentSlot)
        {
            Green = green;
            Position = position;
            SlotCount = green.SlotCount;
            ParentSlot = parentSlot;
            NextSlot = 0;
            ChildPosition = position;
            UpdatedSlots = null;
            Changed = false;
        }

        internal void SetUpdatedSlot(int index, GreenNode? value)
        {
            if (UpdatedSlots is null)
            {
                UpdatedSlots = new GreenNode?[SlotCount];
                for (var i = 0; i < SlotCount; i++)
                    UpdatedSlots[i] = Green.GetSlot(i);
            }
            UpdatedSlots[index] = value;
            Changed = true;
        }
    }

    private readonly struct NodeKey(GreenNode green, int position) : IEquatable<NodeKey>
    {
        private readonly GreenNode _green = green;
        private readonly int _position = position;

        public bool Equals(NodeKey other) => ReferenceEquals(_green, other._green) && _position == other._position;
        public override bool Equals(object? obj) => obj is NodeKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(_green), _position);
    }
}
