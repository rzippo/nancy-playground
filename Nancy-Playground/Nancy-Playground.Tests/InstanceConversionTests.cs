using Unipi.Nancy.Playground.MppgParser;
using ParserProgram = Unipi.Nancy.Playground.MppgParser.Program;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>Checks that conversion retains the syntax used to parse a program.</summary>
public class InstanceConversionTests
{
    /// <summary>Pairs a fallback version with a forced override of a newer directive.</summary>
    public static TheoryData<string, bool> Versions => new()
    {
        { "floor := 3\nfloor", false },
        { "#!syntax version 1.3\nfloor := 3\nfloor", true }
    };

    /// <summary>Checks both text generators and the syntax tree for a name reserved in newer versions.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void ConversionUsesTheEffectiveVersion(string text, bool force)
    {
        var program = ParserProgram.FromText(text, SyntaxVersion.V1_2, force);
        Assert.Empty(program.Errors);
        Assert.NotEmpty(program.ToNancyCode(true, false));
        Assert.NotEmpty(program.ToNancyCode(true, true));
        Assert.NotEmpty(program.ToNancyCodeTree(true).Members);
    }
}
