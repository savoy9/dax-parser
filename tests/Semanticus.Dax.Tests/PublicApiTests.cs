using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using Semanticus.Dax.Syntax;
using Xunit;

namespace Semanticus.Dax.Tests;

/// <summary>
/// Deterministic v1.x public API stability guard and XML documentation check.
/// Any accidental breaking change to a public type, member, or signature fails immediately.
/// </summary>
public sealed class PublicApiTests
{
    [Fact]
    public void Public_api_surface_matches_approved_snapshot()
    {
        var actual = BuildPublicApiSnapshot(typeof(DaxSyntaxTree).Assembly);

        using var stream = typeof(PublicApiTests).Assembly
            .GetManifestResourceStream("Semanticus.Dax.Tests.PublicApi.txt");
        Assert.NotNull(stream);

        using var reader = new StreamReader(stream!, Encoding.UTF8);
        var expected = reader.ReadToEnd().Replace("\r\n", "\n").TrimEnd('\n');

        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            var expectedLines = expected.Split('\n');
            var actualLines = actual.Split('\n');
            var removed = expectedLines.Except(actualLines, StringComparer.Ordinal).Take(15).ToArray();
            var added = actualLines.Except(expectedLines, StringComparer.Ordinal).Take(15).ToArray();
            var message = new StringBuilder();
            message.AppendLine("Public API surface differs from PublicApi.txt.");
            if (removed.Length > 0)
            {
                message.AppendLine("Removed / changed:");
                foreach (var line in removed) message.AppendLine("  - " + line);
            }
            if (added.Length > 0)
            {
                message.AppendLine("Added:");
                foreach (var line in added) message.AppendLine("  + " + line);
            }
            Assert.Fail(message.ToString());
        }
    }

    [Fact]
    public void Every_public_type_has_xml_documentation()
    {
        var asm = typeof(DaxSyntaxTree).Assembly;
        var xmlPath = Path.ChangeExtension(asm.Location, ".xml");
        Assert.True(File.Exists(xmlPath), $"Expected XML documentation file at {xmlPath}");

        var doc = XDocument.Load(xmlPath);
        var documentedTypes = doc.Descendants("member")
            .Select(m => m.Attribute("name")?.Value)
            .Where(n => n is not null && n.StartsWith("T:", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var missing = new List<string>();
        foreach (var type in GetPublicTypes(asm))
        {
            var xmlId = "T:" + type.FullName!.Replace('+', '.');
            if (!documentedTypes.Contains(xmlId))
                missing.Add(xmlId);
        }

        Assert.True(missing.Count == 0,
            "Public types missing XML documentation:\n" + string.Join("\n", missing));
    }

    internal static string BuildPublicApiSnapshot(Assembly assembly)
    {
        var sb = new StringBuilder();
        var types = GetPublicTypes(assembly);

        foreach (var type in types)
        {
            sb.AppendLine(FormatTypeHeader(type));

            if (type.IsEnum)
            {
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static)
                    .OrderBy(f => Convert.ToInt64(f.GetRawConstantValue()))
                    .ThenBy(f => f.Name, StringComparer.Ordinal))
                {
                    sb.Append("  ").Append(field.Name).Append(" = ").Append(field.GetRawConstantValue()).AppendLine();
                }
                continue;
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            var members = new List<string>();

            foreach (var ctor in type.GetConstructors(flags))
            {
                if (!IsExternallyVisible(ctor)) continue;
                var vis = ctor.IsPublic ? "public" : "protected";
                members.Add($"  {vis} {FormatTypeName(type, shortName: true)}({FormatParameters(ctor.GetParameters())})");
            }

            foreach (var field in type.GetFields(flags))
            {
                if (!IsExternallyVisible(field)) continue;
                var vis = field.IsPublic ? "public" : "protected";
                var mods = field.IsLiteral ? "const" : (field.IsStatic ? "static " : "") + (field.IsInitOnly ? "readonly" : "");
                mods = mods.Trim();
                var modPrefix = mods.Length > 0 ? mods + " " : "";
                var val = field.IsLiteral ? $" = {FormatConstValue(field.GetRawConstantValue())}" : "";
                members.Add($"  {vis} {modPrefix}{FormatTypeName(field.FieldType)} {field.Name}{val}");
            }

            foreach (var prop in type.GetProperties(flags))
            {
                var getter = prop.GetGetMethod(nonPublic: true);
                var setter = prop.GetSetMethod(nonPublic: true);
                var getVis = getter is not null && IsExternallyVisible(getter);
                var setVis = setter is not null && IsExternallyVisible(setter);
                if (!getVis && !setVis) continue;

                var primary = getVis ? getter! : setter!;
                var vis = primary.IsPublic ? "public" : "protected";
                var mods = FormatMethodModifiers(primary);
                var accessors = new List<string>(2);
                if (getVis) accessors.Add("get;");
                if (setVis) accessors.Add(IsInitOnly(setter!) ? "init;" : "set;");
                var indexParams = prop.GetIndexParameters();
                var propName = indexParams.Length > 0 ? $"this[{FormatParameters(indexParams)}]" : prop.Name;
                members.Add($"  {vis} {mods}{FormatTypeName(prop.PropertyType)} {propName} {{ {string.Join(" ", accessors)} }}");
            }

            foreach (var method in type.GetMethods(flags))
            {
                if (!IsExternallyVisible(method)) continue;
                if (method.IsSpecialName && !method.Name.StartsWith("op_", StringComparison.Ordinal)) continue;
                if (method.GetCustomAttribute<CompilerGeneratedAttribute>() is not null) continue;

                var vis = method.IsPublic ? "public" : "protected";
                var mods = FormatMethodModifiers(method);
                var genericArgs = method.IsGenericMethodDefinition
                    ? "<" + string.Join(", ", method.GetGenericArguments().Select(a => a.Name)) + ">"
                    : "";
                members.Add($"  {vis} {mods}{FormatTypeName(method.ReturnType)} {method.Name}{genericArgs}({FormatParameters(method.GetParameters())})");
            }

            members.Sort(StringComparer.Ordinal);
            foreach (var line in members)
                sb.AppendLine(line);
        }

        return sb.ToString().Replace("\r\n", "\n").TrimEnd('\n');
    }

    private static List<Type> GetPublicTypes(Assembly assembly)
        => assembly.GetTypes()
            .Where(t => (t.IsPublic || t.IsNestedPublic) && t.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

    private static bool IsExternallyVisible(MethodBase method)
        => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;

    private static bool IsExternallyVisible(FieldInfo field)
        => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly;

    private static bool IsInitOnly(MethodInfo setter)
        => setter.ReturnParameter.GetRequiredCustomModifiers().Any(m => m == typeof(IsExternalInit));

    private static string FormatTypeHeader(Type type)
    {
        var sb = new StringBuilder("public ");
        if (type.IsEnum)
        {
            sb.Append("enum ").Append(FormatTypeName(type));
            var underlying = Enum.GetUnderlyingType(type);
            if (underlying != typeof(int)) sb.Append(" : ").Append(FormatTypeName(underlying));
            return sb.ToString();
        }
        if (type.IsInterface)
        {
            sb.Append("interface ").Append(FormatTypeName(type));
        }
        else if (type.IsValueType)
        {
            if (type.GetCustomAttribute<IsReadOnlyAttribute>() is not null) sb.Append("readonly ");
            sb.Append("struct ").Append(FormatTypeName(type));
        }
        else
        {
            if (type.IsAbstract && type.IsSealed) sb.Append("static class ");
            else if (type.IsAbstract) sb.Append("abstract class ");
            else if (type.IsSealed) sb.Append("sealed class ");
            else sb.Append("class ");
            sb.Append(FormatTypeName(type));
        }

        var bases = new List<string>();
        if (!type.IsValueType && !type.IsInterface && type.BaseType is { } bt && bt != typeof(object))
            bases.Add(FormatTypeName(bt));
        foreach (var iface in type.GetInterfaces().Select(i => FormatTypeName(i)).OrderBy(n => n, StringComparer.Ordinal))
            bases.Add(iface);
        if (bases.Count > 0)
            sb.Append(" : ").Append(string.Join(", ", bases));

        return sb.ToString();
    }

    private static string FormatMethodModifiers(MethodInfo method)
    {
        if (method.IsStatic) return "static ";
        if (method.IsAbstract) return "abstract ";
        if (method.IsVirtual && !method.IsFinal)
        {
            var isOverride = method.GetBaseDefinition().DeclaringType != method.DeclaringType;
            return isOverride ? "override " : "virtual ";
        }
        return "";
    }

    private static string FormatParameters(ParameterInfo[] parameters)
        => string.Join(", ", parameters.Select(FormatParameter));

    private static string FormatParameter(ParameterInfo p)
    {
        var prefix = "";
        if (p.IsOut) prefix = "out ";
        else if (p.ParameterType.IsByRef) prefix = p.IsIn ? "in " : "ref ";
        else if (p.GetCustomAttribute<ParamArrayAttribute>() is not null) prefix = "params ";

        var pType = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
        var def = p.HasDefaultValue ? $" = {FormatConstValue(p.DefaultValue)}" : "";
        return $"{prefix}{FormatTypeName(pType)} {p.Name}{def}";
    }

    private static string FormatConstValue(object? value) => value switch
    {
        null => "null",
        string s => $"\"{s}\"",
        bool b => b ? "true" : "false",
        char c => $"'{c}'",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "default"
    };

    private static string FormatTypeName(Type type, bool shortName = false)
    {
        if (type == typeof(void)) return "void";
        if (type == typeof(bool)) return "bool";
        if (type == typeof(byte)) return "byte";
        if (type == typeof(sbyte)) return "sbyte";
        if (type == typeof(short)) return "short";
        if (type == typeof(ushort)) return "ushort";
        if (type == typeof(int)) return "int";
        if (type == typeof(uint)) return "uint";
        if (type == typeof(long)) return "long";
        if (type == typeof(ulong)) return "ulong";
        if (type == typeof(float)) return "float";
        if (type == typeof(double)) return "double";
        if (type == typeof(decimal)) return "decimal";
        if (type == typeof(char)) return "char";
        if (type == typeof(string)) return "string";
        if (type == typeof(object)) return "object";

        if (type.IsGenericParameter) return type.Name;
        if (type.IsArray) return FormatTypeName(type.GetElementType()!) + "[]";

        if (type.IsNested && !shortName && type.DeclaringType is { } declaring)
        {
            var declArgs = declaring.IsGenericType ? declaring.GetGenericArguments().Length : 0;
            var allArgs = type.IsGenericType ? type.GetGenericArguments() : Array.Empty<Type>();
            var declFormatted = declaring.IsGenericType && type.IsGenericType && !type.IsGenericTypeDefinition
                ? FormatTypeName(declaring.MakeGenericType(allArgs.Take(declArgs).ToArray()))
                : FormatTypeName(declaring);
            var ownName = StripArity(type.Name);
            var ownArgs = allArgs.Skip(declArgs).ToArray();
            if (ownArgs.Length > 0)
                ownName += "<" + string.Join(", ", ownArgs.Select(a => FormatTypeName(a))) + ">";
            return declFormatted + "." + ownName;
        }

        var name = shortName
            ? StripArity(type.Name)
            : StripArity(type.Namespace is { Length: > 0 } ns ? ns + "." + type.Name : type.Name);

        if (type.IsGenericType)
        {
            var args = type.GetGenericArguments();
            if (type.GetGenericTypeDefinition() == typeof(Nullable<>))
                return FormatTypeName(args[0]) + "?";
            name += "<" + string.Join(", ", args.Select(a => FormatTypeName(a))) + ">";
        }
        return name;
    }

    private static string StripArity(string name)
    {
        var tick = name.IndexOf('`');
        return tick >= 0 ? name.Substring(0, tick) : name;
    }
}
