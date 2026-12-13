using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ParserProgram = Unipi.Nancy.Playground.MppgParser.Program;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>Checks how generated plot labels refer to MPPG variables.</summary>
public class GeneratedPlotTextTests
{
    /// <summary>Pairs both generators with the Nancy and Nancy.Expressions targets.</summary>
    public static TheoryData<bool, bool> Generators => new()
    {
        { false, false },
        { false, true },
        { true, false },
        { true, true },
    };

    /// <summary>Checks that each label preserves literal text and interpolates the variable's value.</summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void PlotLabelsComputeTheVariable(bool trees, bool expressions)
    {
        const string script = """
            d := 1 + 2
            f := bucket(1, 2)
            plot(f, main = "{" + d + "}", xlab = "\sigma=" + d, ylab = "y=" + d, gui = "no")
            """;
        var lines = ParserProgram.ToNancyCode(script, useNancyExpressions: expressions, useCodeTrees: trees);
        var token = TestContext.Current.CancellationToken;
        var root = CSharpSyntaxTree.ParseText(string.Join("\n", lines), cancellationToken: token).GetRoot(token);
        foreach (var label in new[] { "Title", "XLabel", "YLabel" })
        {
            var assignment = Assert.Single(root.DescendantNodes().OfType<AssignmentExpressionSyntax>(),
                a => a.Left.ToString() == label);
            var text = Assert.IsType<InterpolatedStringExpressionSyntax>(assignment.Right);
            Assert.False(text.ContainsDiagnostics);
            var interpolation = Assert.Single(text.Contents.OfType<InterpolationSyntax>());
            if (label == "Title")
            {
                Assert.Equal("{{", Assert.IsType<InterpolatedStringTextSyntax>(text.Contents.First()).TextToken.Text);
                Assert.Equal("}}", Assert.IsType<InterpolatedStringTextSyntax>(text.Contents.Last()).TextToken.Text);
            }
            if (label == "XLabel")
                Assert.Equal(@"\sigma=", Assert.IsType<InterpolatedStringTextSyntax>(text.Contents.First()).TextToken.ValueText);

            if (!expressions)
            {
                Assert.Equal("d", Assert.IsType<IdentifierNameSyntax>(interpolation.Expression).Identifier.ValueText);
                continue;
            }

            var call = Assert.IsType<InvocationExpressionSyntax>(interpolation.Expression);
            var member = Assert.IsType<MemberAccessExpressionSyntax>(call.Expression);
            Assert.Equal("d", member.Expression.ToString().Trim('(', ')'));
            Assert.Equal("Compute", member.Name.Identifier.ValueText);
            Assert.Empty(call.ArgumentList.Arguments);
        }
    }
}
