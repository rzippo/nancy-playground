using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;
using Unipi.Nancy.Expressions;
using ParserProgram = Unipi.Nancy.Playground.MppgParser.Program;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Checks caching in Nancy.Expressions C# produced by the Roslyn syntax-tree converter and the legacy string converter.
/// </summary>
/// <remarks>
/// Runtime cases compile and execute the generated C#.
/// <see cref="GeneratedEvaluationsUseTheSelectedCachePolicy"/> also checks cache state and the computed curve.
/// Plot cases inspect and compile the generated code without rendering images or TikZ output.
/// Compilation uses the test process's assemblies; these tests do not exercise file-based package restoration.
/// </remarks>
[Collection(ConvertCommandOutputCollection.Name)]
public class ConversionCachePolicyTests
{
    // The unnamed sum inside f is the intermediate whose cache is inspected.
    // The named root f must keep its value when a later computation consumes it; g is the other curve used by deviations and comparisons.
    private const string Declarations = """
        f := (bucket(1, 2) + bucket(3, 4)) * ratency(2, 3)
        g := ratency(10, 1)
        """;

    /// <summary>
    /// Supplies cache settings for both converters and statements that compute f.
    /// </summary>
    /// <remarks>
    /// The unnamed sum stays cached when clearing is disabled or the threshold exceeds its curve's element count.
    /// It is cleared when clearing is enabled and the threshold is zero.
    /// </remarks>
    public static TheoryData<bool, bool, int, string, bool> EvaluationCacheCases
    {
        get
        {
            var cases = new TheoryData<bool, bool, int, string, bool>();
            foreach (var useCodeTrees in new[] { false, true })
            foreach (var statement in new[] { "f", "h := ratency(hdev(f, g), 1)", "assert(f >= g)", "f(1)", "assert(f is finite)" })
            {
                // With release disabled, the sum stays cached even though threshold zero makes it eligible.
                cases.Add(useCodeTrees, false, 0, statement, true);
                // Threshold zero makes this nonempty curve eligible for release.
                cases.Add(useCodeTrees, true, 0, statement, false);
                // A threshold above this fixture's size protects the sum as cheap to retain.
                cases.Add(useCodeTrees, true, int.MaxValue, statement, true);
            }
            return cases;
        }
    }

    /// <summary>
    /// A generated evaluation preserves the assigned variable and expected curve while applying the selected policy to its unnamed sum.
    /// </summary>
    [Theory]
    [MemberData(nameof(EvaluationCacheCases))]
    public void GeneratedEvaluationsUseTheSelectedCachePolicy(
        bool useCodeTrees, bool clearOperands, int cheapThreshold, string statement, bool expectedIntermediateRetained)
    {
        var policy = new CacheSettings
        {
            ClearOperandsWhenComputed = clearOperands,
            CheapCacheElementThreshold = cheapThreshold
        };
        var code = ParserProgram.ToNancyCode(
            Declarations + "\n" + statement,
            useNancyExpressions: true, useCodeTrees: useCodeTrees, syntaxVersion: null, force: false, cacheSettings: policy);
        var inspection = """
            if (f.Name != "f" || !f.IsComputed)
                throw new InvalidOperationException("The assigned variable lost its name or cached value.");
            var intermediate = ((Unipi.Nancy.Expressions.CurveNAryExpression)f)
                .Operands.OfType<Unipi.Nancy.Expressions.Nodes.AdditionExpression>().Single();
            // Record cache state before reading Value: a read can recompute a value whose cache was cleared.
            var retained = intermediate.IsComputed;
            // MPPG bucket(rate, burst) reverses the SigmaRhoArrivalCurve(sigma, rho) constructor arguments.
            var expected = Curve.Convolution(
                Curve.Addition(new SigmaRhoArrivalCurve(2, 1), new SigmaRhoArrivalCurve(4, 3)),
                new RateLatencyServiceCurve(2, 3));
            if (!Curve.Equivalent(expected, f.Value))
                throw new InvalidOperationException("The generated expression computed an unexpected curve.");
            return retained ? 1 : 0;
            """;

        Assert.Equal(expectedIntermediateRetained ? 1 : 0, CompileAndExecute(code, inspection));
    }

    /// <summary>
    /// False selects the legacy string generator; true selects the Roslyn syntax-tree generator.
    /// </summary>
    public static TheoryData<bool> Generators => new() { false, true };

    /// <summary>Checks that generated subadditivity assertions leave f unevaluated while finiteness computes g.</summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void GeneratedAssertionsComputeOnlyTheConvolutionThatNeedsItsValue(bool useCodeTrees)
    {
        const string script = """
            f := bucket(2, 3) * bucket(3, 5)
            g := bucket(3, 4) * bucket(4, 6)
            assert(f is subadditive)
            assert(f is not subadditive)
            assert(g is finite)
            """;
        var code = ParserProgram.ToNancyCode(script, true, useCodeTrees);
        Assert.Equal(0, CompileAndExecute(code, "return !f.IsComputed && g.IsComputed ? 0 : 1;"));
    }

    /// <summary>
    /// Reassigning f preserves its variable name and cached value when hdev consumes it while clearing is enabled.
    /// </summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void ReassignedVariablesKeepTheirCacheWhenConsumed(bool useCodeTrees)
    {
        var code = ParserProgram.ToNancyCode(
            Declarations + "\nf := f * ratency(3, 4)\nh := ratency(hdev(f, g), 1)",
            useNancyExpressions: true, useCodeTrees: useCodeTrees, syntaxVersion: null, force: false,
            cacheSettings: new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = 0 });

        Assert.Equal(0, CompileAndExecute(code, "return f.Name == \"f\" && f.IsComputed ? 0 : 1;"));
    }

    /// <summary>
    /// Plot code supplies a settings argument at each Compute call and preserves the selected threshold, comment and title text.
    /// </summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void GeneratedPlotsPassPolicyToEveryComputeCall(bool useCodeTrees)
    {
        // These names and literal Compute() text guard against generated-name collisions and text-wide replacement.
        const string script = """
            # Preserve .Compute() in this comment
            cacheSettings := 3
            expressionSettings := cacheSettings + 2
            f := bucket(1, 2)
            plot(f, xlim = [cacheSettings, expressionSettings], main = "literal.Compute()" + expressionSettings, gui = "no")
            plotTikz(f, xlim = [cacheSettings, expressionSettings])
            """;
        // A distinctive nondefault threshold exposes accidental substitution of the library default.
        var code = ParserProgram.ToNancyCode(script,
            useNancyExpressions: true, useCodeTrees: useCodeTrees, syntaxVersion: null, force: false,
            cacheSettings: new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = 731 });
        var text = string.Join("\n", code);
        var syntax = CSharpSyntaxTree.ParseText(SourceForCompilation(code), cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);
        var computations = syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(call => call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText == "Compute")
            .ToList();

        Assert.Contains(computations, call =>
            call.Parent is InterpolationSyntax &&
            call.Expression is MemberAccessExpressionSyntax member &&
            member.Expression.ToString().Trim('(', ')') == "expressionSettings");
        // Runtime cases check release behavior; these assertions cover plot call sites and threshold emission.
        Assert.All(computations, call =>
        {
            var argument = Assert.Single(call.ArgumentList.Arguments);
            var assignments = argument.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                .ToDictionary(a => a.Left.ToString(), a => a.Right);
            Assert.True(assignments["ClearOperandsWhenComputed"].IsKind(SyntaxKind.TrueLiteralExpression));
            Assert.Equal(731, Assert.IsType<LiteralExpressionSyntax>(assignments["CheapCacheElementThreshold"]).Token.Value);
        });
        Assert.Contains("Preserve .Compute() in this comment", text, StringComparison.Ordinal);
        Assert.Contains(syntax.DescendantNodes().OfType<InterpolatedStringTextSyntax>(),
            literal => literal.TextToken.ValueText == "literal.Compute()");
        // Compilation checks plot API calls without opening a GUI or producing plot files.
        Compile(code, "");
    }

    /// <summary>
    /// Conversion without a policy emits bare Compute calls without explicit cache settings or added variable naming.
    /// </summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void OmittedCachePolicyEmitsUnconfiguredEvaluations(bool useCodeTrees)
    {
        var code = ParserProgram.ToNancyCode(Declarations + "\nf", useNancyExpressions: true, useCodeTrees: useCodeTrees);
        var syntax = CSharpSyntaxTree.ParseText(SourceForCompilation(code), cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);
        var invocations = syntax.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();
        var computations = invocations.Where(call => call.Expression is MemberAccessExpressionSyntax member
            && member.Name.Identifier.ValueText == "Compute").ToList();

        Assert.NotEmpty(computations);
        Assert.All(computations, call => Assert.Empty(call.ArgumentList.Arguments));
        Assert.DoesNotContain(invocations, call => call.Expression is MemberAccessExpressionSyntax member
            && member.Name.Identifier.ValueText == "WithName");
        Assert.DoesNotContain(syntax.DescendantNodes().OfType<ObjectCreationExpressionSyntax>(), creation =>
            creation.Type.ToString().EndsWith("ExpressionSettings", StringComparison.Ordinal)
            || creation.Type.ToString().EndsWith("CacheSettings", StringComparison.Ordinal));
        Assert.Equal(0, CompileAndExecute(code, "return 0;"));
    }

    /// <summary>
    /// The direct Curve target rejects a policy for expression caches, which that target does not use.
    /// </summary>
    [Theory]
    [MemberData(nameof(Generators))]
    public void PlainNancyConversionRejectsExpressionCacheSettings(bool useCodeTrees)
    {
        Assert.Throws<ArgumentException>(() => ParserProgram.ToNancyCode(
            Declarations, useNancyExpressions: false, useCodeTrees: useCodeTrees,
            syntaxVersion: null, force: false, cacheSettings: new CacheSettings()));
    }

    /// <summary>Checks that the syntax tree API rejects expression policies for plain Nancy.</summary>
    [Fact]
    public void PlainNancyTreeRejectsExpressionCacheSettings()
    {
        Assert.Throws<ArgumentException>(() => ParserProgram.ToNancyCodeTree(Declarations, false, null, false, new CacheSettings()));
    }

    /// <summary>Checks policy emission with a selected or forced version through each instance API.</summary>
    [Theory]
    [MemberData(nameof(InstanceConversionTests.Versions), MemberType = typeof(InstanceConversionTests))]
    public void InstanceConversionUsesTheSelectedVersionAndPolicy(string text, bool force)
    {
        var program = ParserProgram.FromText(text, Unipi.Nancy.Playground.MppgParser.SyntaxVersion.V1_2, force);
        Assert.Empty(program.Errors);
        var policy = new CacheSettings { CheapCacheElementThreshold = 731 };
        Assert.Contains("731", string.Join("\n", program.ToNancyCode(true, false, policy)), StringComparison.Ordinal);
        Assert.Contains("731", string.Join("\n", program.ToNancyCode(true, true, policy)), StringComparison.Ordinal);
        Assert.Contains("731", program.ToNancyCodeTree(true, policy).ToFullString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The legacy-conversion flag paired with each explicit CLI cache mode.
    /// </summary>
    public static TheoryData<bool, CacheMode> CliPolicies => new()
    {
        { false, CacheMode.KeepAll },
        { false, CacheMode.ClearIntermediates },
        { true, CacheMode.KeepAll },
        { true, CacheMode.ClearIntermediates }
    };

    /// <summary>
    /// Checks that convert --use-expressions accepts either --cache KeepAll or --cache ClearIntermediates.
    /// </summary>
    /// <remarks>
    /// Runs each option through the Roslyn syntax-tree converter and the legacy string converter.
    /// Checks that the generated C# sets ClearOperandsWhenComputed to false for KeepAll and true for ClearIntermediates.
    /// The generated program must compile and run successfully.
    /// </remarks>
    [Theory]
    [MemberData(nameof(CliPolicies))]
    public void ConvertAcceptsCachePoliciesForTheExpressionsTarget(bool legacy, CacheMode mode)
    {
        var directory = Directory.CreateTempSubdirectory("nancy-cache-convert-");
        try
        {
            var input = Path.Combine(directory.FullName, "input.mppg");
            var output = Path.Combine(directory.FullName, "output.cs");
            File.WriteAllText(input, Declarations + "\nf");
            var console = new TestConsole();
            var app = new CommandAppTester(console: console);
            app.Configure(config => config.AddCommand<ConvertCommand>("convert"));
            var arguments = new List<string>
            {
                "convert", input, "--use-expressions", "--cache", mode.ToString(),
                "--output-file", output, "--no-welcome"
            };
            if (legacy)
                arguments.Add("--legacy-string-conversion");

            var result = app.Run(arguments.ToArray());

            Assert.True(result.ExitCode == 0, console.Output);
            Assert.True(File.Exists(output));
            var code = File.ReadAllLines(output);
            var syntax = CSharpSyntaxTree.ParseText(SourceForCompilation(code), cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);
            var policyValues = syntax.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                .Where(assignment => assignment.Left.ToString() == "ClearOperandsWhenComputed")
                .Select(assignment => assignment.Right.ToString()).ToList();
            Assert.NotEmpty(policyValues);
            Assert.All(policyValues, value => Assert.Equal(mode == CacheMode.ClearIntermediates ? "true" : "false", value));
            // Cache-state behavior is covered above; this checks CLI emission and execution of the resulting program.
            Assert.Equal(0, CompileAndExecute(code, "return 0;"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Supplies the implicit usings used by the fixtures and removes file-based directives that Roslyn alone does not process.
    /// </summary>
    private static string SourceForCompilation(IEnumerable<string> code)
        => "using System;\nusing System.Linq;\n" + string.Join("\n", code.Where(line => !line.StartsWith("#:")));

    /// <summary>
    /// Compiles the generated program with optional trailing inspection statements against the test process's assembly references.
    /// </summary>
    /// <param name="code">The converter output, including any file-based directives.</param>
    /// <param name="inspection">C# appended in the same top-level scope, so it can inspect generated variables such as f.</param>
    private static byte[] Compile(IEnumerable<string> code, string inspection)
    {
        var source = SourceForCompilation(code) + "\n" + inspection;
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = paths.Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "ConvertedCachePolicy_" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));
        using var assembly = new MemoryStream();
        var result = compilation.Emit(assembly);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)) + "\n" + source);
        return assembly.ToArray();
    }

    /// <summary>
    /// Executes the compiled program in a collectible load context and returns the integer supplied by its appended inspection code.
    /// </summary>
    /// <remarks>
    /// The inspection must end with an integer return statement.
    /// This return value carries a test observation, such as 1 for a retained cache; it is not interpreted as a process success code.
    /// Each invocation builds and executes fresh expression objects, so earlier cases cannot warm their caches.
    /// </remarks>
    private static int CompileAndExecute(IEnumerable<string> code, string inspection)
    {
        var bytes = Compile(code, inspection);
        var context = new AssemblyLoadContext("Converted cache policy", isCollectible: true);
        try
        {
            using var assemblyStream = new MemoryStream(bytes);
            var assembly = context.LoadFromStream(assemblyStream);
            var entryPoint = assembly.EntryPoint;
            Assert.NotNull(entryPoint);
            return Assert.IsType<int>(entryPoint.Invoke(null, [Array.Empty<string>()]));
        }
        finally
        {
            context.Unload();
        }
    }
}
