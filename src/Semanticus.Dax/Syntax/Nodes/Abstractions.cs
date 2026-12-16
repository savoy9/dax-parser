using Semanticus.Dax.Syntax.Green;

namespace Semanticus.Dax.Syntax;

/// <summary>Base class for all five parse roots. Every root owns the terminal EOF token.</summary>
public abstract class CompilationUnitSyntax : SyntaxNode
{
    private protected CompilationUnitSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public abstract SyntaxToken EndOfFileToken { get; }
}

/// <summary>Anything that can appear in expression position.</summary>
public abstract class ExpressionSyntax : SyntaxNode
{
    private protected ExpressionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }
}

/// <summary>A name used directly as an expression or target.</summary>
public abstract class NameSyntax : ExpressionSyntax
{
    private protected NameSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }
}

/// <summary>An element of an argument list (supplied or omitted).</summary>
public abstract class BaseArgumentSyntax : SyntaxNode
{
    private protected BaseArgumentSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }
}

/// <summary>One word of a UDF parameter's type-hint run.</summary>
public abstract class ParameterHintSyntax : SyntaxNode
{
    private protected ParameterHintSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public abstract SyntaxToken Token { get; }
}

/// <summary>A top-level statement in a DAX query (<see cref="EvaluateStatementSyntax"/> or <see cref="UnknownStatementSyntax"/>).</summary>
public abstract class QueryStatementSyntax : SyntaxNode
{
    private protected QueryStatementSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }
}

/// <summary>A definition inside a query <c>DEFINE</c> section (<c>MEASURE</c>, <c>COLUMN</c>, <c>TABLE</c>, <c>VAR</c>, <c>FUNCTION</c>).</summary>
public abstract class QueryDefinitionSyntax : SyntaxNode
{
    private protected QueryDefinitionSyntax(GreenSyntaxNode green, SyntaxNode? parent, int position, DaxSyntaxTree tree)
        : base(green, parent, position, tree) { }

    public abstract SyntaxToken Keyword { get; }
    public abstract SyntaxToken EqualsToken { get; }
}
