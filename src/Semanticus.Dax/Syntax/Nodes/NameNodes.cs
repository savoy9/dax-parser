using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>An unquoted identifier name such as <c>Sales</c> or <c>NetSales</c>.</summary>
public sealed class IdentifierNameSyntax : NameSyntax
{
    internal IdentifierNameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxToken Identifier => GetToken(0);

    /// <summary>Unescaped identifier text (without trivia).</summary>
    public string ValueText => Identifier.ValueText;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitIdentifierName(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitIdentifierName(this);

    public IdentifierNameSyntax Update(SyntaxToken identifier)
        => identifier == Identifier ? this : Detached<IdentifierNameSyntax>(RequiredGreen(identifier, nameof(identifier)));

    public IdentifierNameSyntax WithIdentifier(SyntaxToken identifier) => Update(identifier);

    public static IdentifierNameSyntax Create(SyntaxToken identifier, DaxSyntaxTree? syntaxTree = null)
    {
        var green = RequiredGreen(identifier, nameof(identifier));
        var tree = syntaxTree ?? identifier.Tree ?? throw new ArgumentNullException(nameof(syntaxTree));
        return (IdentifierNameSyntax)GreenSyntaxNode.Create(SyntaxKind.IdentifierName, green).CreateRed(null, 0, tree);
    }
}

/// <summary>A single-quoted table or object name such as <c>'Sales Data'</c>.</summary>
public sealed class QuotedNameSyntax : NameSyntax
{
    internal QuotedNameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxToken Identifier => GetToken(0);

    /// <summary>Unescaped identifier text (without trivia).</summary>
    public string ValueText => Identifier.ValueText;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitQuotedName(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitQuotedName(this);

    public QuotedNameSyntax Update(SyntaxToken identifier)
        => identifier == Identifier ? this : Detached<QuotedNameSyntax>(RequiredGreen(identifier, nameof(identifier)));

    public QuotedNameSyntax WithIdentifier(SyntaxToken identifier) => Update(identifier);

    public static QuotedNameSyntax Create(SyntaxToken identifier, DaxSyntaxTree? syntaxTree = null)
    {
        var green = RequiredGreen(identifier, nameof(identifier));
        var tree = syntaxTree ?? identifier.Tree ?? throw new ArgumentNullException(nameof(syntaxTree));
        return (QuotedNameSyntax)GreenSyntaxNode.Create(SyntaxKind.QuotedName, green).CreateRed(null, 0, tree);
    }
}

/// <summary>A bracketed column or measure name such as <c>[Total Amount]</c>.</summary>
public sealed class BracketedNameSyntax : NameSyntax
{
    internal BracketedNameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override bool HasChildNodes => false;

    public SyntaxToken Identifier => GetToken(0);

    /// <summary>Unescaped identifier text (without trivia).</summary>
    public string ValueText => Identifier.ValueText;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitBracketedName(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitBracketedName(this);

    public BracketedNameSyntax Update(SyntaxToken identifier)
        => identifier == Identifier ? this : Detached<BracketedNameSyntax>(RequiredGreen(identifier, nameof(identifier)));

    public BracketedNameSyntax WithIdentifier(SyntaxToken identifier) => Update(identifier);

    public static BracketedNameSyntax Create(SyntaxToken identifier, DaxSyntaxTree? syntaxTree = null)
    {
        var green = RequiredGreen(identifier, nameof(identifier));
        var tree = syntaxTree ?? identifier.Tree ?? throw new ArgumentNullException(nameof(syntaxTree));
        return (BracketedNameSyntax)GreenSyntaxNode.Create(SyntaxKind.BracketedName, green).CreateRed(null, 0, tree);
    }
}

/// <summary>A table-qualified column or measure reference such as <c>'Sales'[Amount]</c>.</summary>
public sealed class QualifiedNameSyntax : NameSyntax
{
    private SyntaxNode? _qualifier;
    private SyntaxNode? _name;

    internal QualifiedNameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public NameSyntax Qualifier => (NameSyntax)GetInlineSlot0(ref _qualifier);
    public BracketedNameSyntax Name => (BracketedNameSyntax)GetInlineSlot(ref _name, 1);

    internal override SyntaxNode GetNodeAt(int index, int position)
        => index == 0 ? GetInlineSlotAt(ref _qualifier, 0, position) : GetInlineSlotAt(ref _name, 1, position);

    /// <summary>Decoded table or qualifier name (for example, <c>Sales</c> from <c>'Sales'[Amount]</c>).</summary>
    public string QualifierName => Qualifier switch
    {
        IdentifierNameSyntax id => id.ValueText,
        QuotedNameSyntax q => q.ValueText,
        DottedNameSyntax d => d.ValueText,
        BracketedNameSyntax b => b.ValueText,
        _ => Qualifier.ToString()
    };

    /// <summary>Decoded column or measure name (for example, <c>Amount</c> from <c>'Sales'[Amount]</c>).</summary>
    public string ObjectName => Name.ValueText;

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitQualifiedName(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitQualifiedName(this);

    public QualifiedNameSyntax Update(NameSyntax qualifier, BracketedNameSyntax name)
        => qualifier == Qualifier && name == Name
            ? this
            : Detached<QualifiedNameSyntax>(RequiredGreen(qualifier, nameof(qualifier)), RequiredGreen(name, nameof(name)));

    public QualifiedNameSyntax WithQualifier(NameSyntax qualifier) => Update(qualifier, Name);
    public QualifiedNameSyntax WithName(BracketedNameSyntax name) => Update(Qualifier, name);
}

/// <summary>A dot-separated qualified name such as <c>PERCENTILE.INC</c> or <c>MyTeam.Margin</c>.</summary>
public sealed class DottedNameSyntax : NameSyntax
{
    private object? _segments;

    internal DottedNameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    internal override SyntaxNode GetListElement(int parentSlot, GreenSyntaxList list, int listSlot, int position)
        => GetSingleListElement(ref _segments, list, listSlot, position);

    public SeparatedSyntaxList<IdentifierNameSyntax> Segments => GetSeparatedList<IdentifierNameSyntax>(0);

    /// <summary>Dot-joined decoded segment names without trivia (for example, <c>PERCENTILE.INC</c> or <c>Demo.Total</c>).</summary>
    public string ValueText
    {
        get
        {
            var segments = Segments;
            var count = segments.Count;
            if (count == 0) return string.Empty;
            if (count == 1) return segments[0].ValueText;
            if (count == 2) return $"{segments[0].ValueText}.{segments[1].ValueText}";

            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < count; i++)
            {
                if (i > 0) sb.Append('.');
                sb.Append(segments[i].ValueText);
            }
            return sb.ToString();
        }
    }

    public override void Accept(DaxSyntaxVisitor visitor) => visitor.VisitDottedName(this);
    public override TResult? Accept<TResult>(DaxSyntaxVisitor<TResult> visitor) where TResult : default => visitor.VisitDottedName(this);

    public DottedNameSyntax Update(SeparatedSyntaxList<IdentifierNameSyntax> segments)
        => ReferenceEquals(segments.Green, Segments.Green) ? this : Detached<DottedNameSyntax>(segments.Green);

    public DottedNameSyntax WithSegments(SeparatedSyntaxList<IdentifierNameSyntax> segments) => Update(segments);
}
