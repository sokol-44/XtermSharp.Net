using System;
using System.IO;
using System.Linq;
using XtermSharp.Net.Skia.Fonts;

namespace XtermSharp.Net.Skia.Tests;

/// <summary>
/// Tests for terminal font source construction and validation.
/// </summary>
public class TerminalFontSourceTests
{
    [Fact]
    public void FromBytes_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => TerminalFontSource.FromBytes(ReadOnlyMemory<byte>.Empty));
    }

    [Fact]
    public void FromStreamFactory_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => TerminalFontSource.FromStreamFactory(null!));
    }

    [Fact]
    public void PublicApi_HasNoSkTypefaceOrSkDataOrPathInputs()
    {
        var assembly = typeof(TerminalFontSource).Assembly;
        var publicMembers = assembly.GetExportedTypes()
            .SelectMany(t => t.GetMethods().Where(m => m.DeclaringType == t).Cast<System.Reflection.MethodBase>()
                .Concat(t.GetConstructors()));

        foreach (var member in publicMembers)
        {
            foreach (var param in member.GetParameters())
            {
                var typeName = param.ParameterType.FullName ?? param.ParameterType.Name;
                var paramName = param.Name ?? string.Empty;

                Assert.DoesNotContain("SKTypeface", typeName);
                Assert.DoesNotContain("SKData", typeName);
                Assert.DoesNotContain("SKStream", typeName);
                Assert.False(param.ParameterType == typeof(string) &&
                    paramName.Contains("path", StringComparison.OrdinalIgnoreCase),
                    $"{member.DeclaringType?.Name}.{member.Name} exposes string path parameter '{paramName}'.");
                Assert.NotEqual(typeof(FileInfo), param.ParameterType);
                Assert.NotEqual(typeof(Stream), param.ParameterType); // only Func<Stream> factory is allowed
            }
        }
    }
}
