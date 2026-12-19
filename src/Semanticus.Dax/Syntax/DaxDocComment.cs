using System.Text;

namespace Semanticus.Dax.Syntax;

/// <summary>
/// Structured view of a leading <c>///</c> DAX documentation comment block (supporting both
/// <c>daxlib.org</c> / JSDoc-style <c>@param</c>, <c>@returns</c>, and custom <c>@tag</c> entries as well as
/// XML-style <c>&lt;summary&gt;</c>, <c>&lt;param name="..."&gt;</c>, and <c>&lt;returns&gt;</c> tags).
/// Underlying <see cref="SyntaxKind.DocumentationCommentTrivia"/> remains untouched and lossless in the syntax tree.
/// </summary>
public sealed class DaxDocComment
{
    internal DaxDocComment(
        string summary,
        IReadOnlyList<DaxDocParameter> parameters,
        string? returns,
        IReadOnlyList<DaxDocTag> tags,
        IReadOnlyList<string> rawLines)
    {
        Summary = summary;
        Parameters = parameters;
        Returns = returns;
        Tags = tags;
        RawLines = rawLines;
    }

    /// <summary>The trimmed summary description text (empty string if no summary lines are present).</summary>
    public string Summary { get; }

    /// <summary>Ordered parameter entries parsed from <c>@param</c> or <c>&lt;param&gt;</c> tags.</summary>
    public IReadOnlyList<DaxDocParameter> Parameters { get; }

    /// <summary>Return value description parsed from <c>@returns</c>, <c>@return</c>, or <c>&lt;returns&gt;</c>, or <c>null</c> if absent.</summary>
    public string? Returns { get; }

    /// <summary>All <c>@tag</c> entries in source order, including <c>param</c>, <c>returns</c>, and custom tags such as <c>author</c> or <c>example</c>.</summary>
    public IReadOnlyList<DaxDocTag> Tags { get; }

    /// <summary>The raw comment lines with the leading <c>///</c> prefix and at most one following space stripped.</summary>
    public IReadOnlyList<string> RawLines { get; }

    /// <summary>
    /// Extracts and parses the contiguous <c>///</c> documentation comment block immediately preceding
    /// <paramref name="node"/>, or returns <c>null</c> if no documentation comment is attached.
    /// </summary>
    public static DaxDocComment? Parse(SyntaxNode node)
    {
        if (node is null) throw new ArgumentNullException(nameof(node));

        var firstToken = node.GetFirstToken(includeZeroWidth: true);
        if (firstToken.Kind == SyntaxKind.None || !firstToken.HasLeadingTrivia)
            return null;

        var leading = firstToken.LeadingTrivia;
        List<string>? reversed = null;
        var consecutiveNewLines = 0;

        for (var i = leading.Count - 1; i >= 0; i--)
        {
            var trivia = leading[i];
            switch (trivia.Kind)
            {
                case SyntaxKind.WhitespaceTrivia:
                case SyntaxKind.ByteOrderMarkTrivia:
                    continue;
                case SyntaxKind.EndOfLineTrivia:
                    consecutiveNewLines++;
                    if (consecutiveNewLines > 1)
                        goto Done;
                    continue;
                case SyntaxKind.DocumentationCommentTrivia:
                    consecutiveNewLines = 0;
                    (reversed ??= new List<string>()).Add(StripDocPrefix(trivia.Text));
                    continue;
                default:
                    goto Done;
            }
        }

    Done:
        if (reversed is null || reversed.Count == 0)
            return null;

        reversed.Reverse();
        return ParseStrippedLines(reversed);
    }

    /// <summary>
    /// Parses a sequence of documentation comment lines (with or without leading <c>///</c> prefixes),
    /// returning <c>null</c> when <paramref name="lines"/> is empty.
    /// </summary>
    public static DaxDocComment? Parse(IEnumerable<string> lines)
    {
        if (lines is null) throw new ArgumentNullException(nameof(lines));

        var stripped = new List<string>();
        foreach (var line in lines)
        {
            if (line is null) throw new ArgumentException("Documentation lines cannot contain null.", nameof(lines));
            stripped.Add(StripDocPrefix(line));
        }

        return stripped.Count == 0 ? null : ParseStrippedLines(stripped);
    }

    private static string StripDocPrefix(string line)
    {
        var span = line.AsSpan().TrimStart();
        if (span.StartsWith("///", StringComparison.Ordinal))
        {
            span = span.Slice(3);
            if (span.Length > 0 && (span[0] == ' ' || span[0] == '\t'))
                span = span.Slice(1);
        }
        return span.TrimEnd().ToString();
    }

    private static DaxDocComment ParseStrippedLines(List<string> rawLines)
    {
        var hasXml = false;
        var hasAtTag = false;
        for (var i = 0; i < rawLines.Count; i++)
        {
            var trimmed = rawLines[i].TrimStart();
            if (trimmed.StartsWith('@')) { hasAtTag = true; break; }
            if (trimmed.StartsWith("<summary>", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<param ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<returns>", StringComparison.OrdinalIgnoreCase))
            {
                hasXml = true;
            }
        }

        if (hasXml && !hasAtTag)
            return ParseXmlDoc(rawLines);

        return ParseAtTagDoc(rawLines);
    }

    private static DaxDocComment ParseAtTagDoc(List<string> rawLines)
    {
        var summaryLines = new List<string>();
        var rawTags = new List<(string Name, StringBuilder Value)>();

        for (var i = 0; i < rawLines.Count; i++)
        {
            var line = rawLines[i];
            var trimmed = line.Trim();

            if (TryParseAtTagLine(trimmed, out var tagName, out var tagValue))
            {
                var sb = new StringBuilder();
                if (tagValue.Length > 0) sb.Append(tagValue);
                rawTags.Add((tagName, sb));
                continue;
            }

            if (rawTags.Count == 0)
            {
                summaryLines.Add(line);
            }
            else
            {
                var current = rawTags[rawTags.Count - 1].Value;
                if (current.Length > 0 || trimmed.Length > 0)
                {
                    if (current.Length > 0) current.Append('\n');
                    current.Append(line);
                }
            }
        }

        var summary = JoinTrimmedLines(summaryLines);
        var tags = new List<DaxDocTag>(rawTags.Count);
        var parameters = new List<DaxDocParameter>();
        string? returns = null;

        for (var i = 0; i < rawTags.Count; i++)
        {
            var name = rawTags[i].Name;
            var value = rawTags[i].Value.ToString().Trim();
            tags.Add(new DaxDocTag(name, value));

            if (name.Equals("param", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseParamTag(value, out var param))
                    parameters.Add(param);
            }
            else if (name.Equals("returns", StringComparison.OrdinalIgnoreCase) ||
                     name.Equals("return", StringComparison.OrdinalIgnoreCase))
            {
                var cleaned = StripLeadingBraceType(value);
                returns = returns is null ? cleaned : string.Concat(returns, "\n", cleaned);
            }
        }

        return new DaxDocComment(summary, parameters, returns, tags, rawLines);
    }

    private static DaxDocComment ParseXmlDoc(List<string> rawLines)
    {
        var full = string.Join("\n", rawLines);
        var summary = ExtractXmlElement(full, "summary") ?? string.Empty;
        var returns = ExtractXmlElement(full, "returns");
        var parameters = ExtractXmlParams(full);
        return new DaxDocComment(summary, parameters, returns, Array.Empty<DaxDocTag>(), rawLines);
    }

    private static bool TryParseAtTagLine(string trimmed, out string tagName, out string value)
    {
        if (trimmed.Length < 2 || trimmed[0] != '@' || !char.IsLetter(trimmed[1]))
        {
            tagName = string.Empty;
            value = string.Empty;
            return false;
        }

        var end = 2;
        while (end < trimmed.Length && (char.IsLetterOrDigit(trimmed[end]) || trimmed[end] == '_' || trimmed[end] == '-'))
            end++;

        if (end < trimmed.Length && !char.IsWhiteSpace(trimmed[end]))
        {
            tagName = string.Empty;
            value = string.Empty;
            return false;
        }

        tagName = trimmed.Substring(1, end - 1);
        value = end < trimmed.Length ? trimmed.Substring(end).Trim() : string.Empty;
        return true;
    }

    private static bool TryParseParamTag(string value, out DaxDocParameter parameter)
    {
        var span = value.AsSpan().Trim();
        if (span.IsEmpty)
        {
            parameter = null!;
            return false;
        }

        string? type = null;
        if (span[0] == '{')
        {
            var close = span.IndexOf('}');
            if (close > 1)
            {
                type = span.Slice(1, close - 1).Trim().ToString();
                span = span.Slice(close + 1).TrimStart();
            }
        }

        if (span.IsEmpty)
        {
            parameter = null!;
            return false;
        }

        var nameEnd = 0;
        while (nameEnd < span.Length && !char.IsWhiteSpace(span[nameEnd]) && span[nameEnd] != ':' && span[nameEnd] != '-')
            nameEnd++;

        var name = span.Slice(0, nameEnd).ToString();
        var rest = span.Slice(nameEnd).TrimStart();
        if (rest.StartsWith("-", StringComparison.Ordinal) || rest.StartsWith(":", StringComparison.Ordinal))
            rest = rest.Slice(1).TrimStart();

        parameter = new DaxDocParameter(name, type, rest.ToString());
        return true;
    }

    private static string StripLeadingBraceType(string value)
    {
        var span = value.AsSpan().Trim();
        if (span.Length > 2 && span[0] == '{')
        {
            var close = span.IndexOf('}');
            if (close > 1)
            {
                var after = span.Slice(close + 1).TrimStart();
                if (after.StartsWith("-", StringComparison.Ordinal))
                    after = after.Slice(1).TrimStart();
                return after.ToString();
            }
        }
        return span.ToString();
    }

    private static string JoinTrimmedLines(List<string> lines)
    {
        var start = 0;
        while (start < lines.Count && string.IsNullOrWhiteSpace(lines[start])) start++;
        var end = lines.Count - 1;
        while (end >= start && string.IsNullOrWhiteSpace(lines[end])) end--;
        if (start > end) return string.Empty;
        if (start == end) return lines[start].Trim();

        var sb = new StringBuilder();
        for (var i = start; i <= end; i++)
        {
            if (i > start) sb.Append('\n');
            sb.Append(lines[i].TrimEnd());
        }
        return sb.ToString();
    }

    private static string? ExtractXmlElement(string text, string elementName)
    {
        var open = "<" + elementName + ">";
        var close = "</" + elementName + ">";
        var start = text.IndexOf(open, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return null;
        start += open.Length;
        var end = text.IndexOf(close, start, StringComparison.OrdinalIgnoreCase);
        if (end < 0) return null;
        return text.Substring(start, end - start).Trim();
    }

    private static List<DaxDocParameter> ExtractXmlParams(string text)
    {
        var result = new List<DaxDocParameter>();
        var pos = 0;
        while (pos < text.Length)
        {
            var open = text.IndexOf("<param ", pos, StringComparison.OrdinalIgnoreCase);
            if (open < 0) break;
            var tagClose = text.IndexOf('>', open);
            if (tagClose < 0) break;
            var endTag = text.IndexOf("</param>", tagClose + 1, StringComparison.OrdinalIgnoreCase);
            if (endTag < 0) break;

            var attrs = text.Substring(open + 7, tagClose - (open + 7));
            var name = ExtractXmlAttribute(attrs, "name");
            if (!string.IsNullOrEmpty(name))
            {
                var desc = text.Substring(tagClose + 1, endTag - (tagClose + 1)).Trim();
                result.Add(new DaxDocParameter(name, null, desc));
            }
            pos = endTag + 8;
        }
        return result;
    }

    private static string? ExtractXmlAttribute(string attrs, string attrName)
    {
        var idx = attrs.IndexOf(attrName, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;
        var eq = attrs.IndexOf('=', idx + attrName.Length);
        if (eq < 0) return null;
        var i = eq + 1;
        while (i < attrs.Length && char.IsWhiteSpace(attrs[i])) i++;
        if (i >= attrs.Length) return null;
        var quote = attrs[i];
        if (quote != '"' && quote != '\'') return null;
        var end = attrs.IndexOf(quote, i + 1);
        return end < 0 ? null : attrs.Substring(i + 1, end - (i + 1));
    }
}

/// <summary>A documented parameter entry from a <c>///</c> DAX documentation comment.</summary>
public sealed class DaxDocParameter
{
    internal DaxDocParameter(string name, string? type, string description)
    {
        Name = name;
        Type = type;
        Description = description;
    }

    /// <summary>The parameter identifier.</summary>
    public string Name { get; }

    /// <summary>Optional type annotation from <c>{Type}</c>, or <c>null</c> when omitted.</summary>
    public string? Type { get; }

    /// <summary>The trimmed parameter description.</summary>
    public string Description { get; }
}

/// <summary>A single <c>@tag</c> entry parsed from a <c>///</c> DAX documentation comment.</summary>
public sealed class DaxDocTag
{
    internal DaxDocTag(string name, string value)
    {
        Name = name;
        Value = value;
    }

    /// <summary>The tag name without the leading <c>@</c> (for example, <c>"param"</c>, <c>"returns"</c>, or <c>"author"</c>).</summary>
    public string Name { get; }

    /// <summary>The trimmed text associated with the tag.</summary>
    public string Value { get; }
}
