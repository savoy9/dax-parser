using System.Reflection;
using Semanticus.Dax.Syntax;
using Xunit;

namespace Semanticus.Dax.Tests;

public class AssemblyMetadataTests
{
    [Theory]
    [InlineData("IsAotCompatible")]
    [InlineData("IsTrimmable")]
    public void Parser_assembly_declares_compatibility(string key)
    {
        var metadata = typeof(DaxSyntaxTree).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>();
        Assert.Equal(bool.TrueString, Assert.Single(metadata, attribute => attribute.Key == key).Value);
    }
}
