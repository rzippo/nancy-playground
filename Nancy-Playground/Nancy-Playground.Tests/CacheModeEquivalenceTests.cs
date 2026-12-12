using System.Globalization;
using System.Text;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Playground.MppgParser;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Checks matching output for both cache modes on the run-mode scripts.
/// </summary>
public class CacheModeEquivalenceTests
{
    /// <summary>Pairs each script directory with both run modes.</summary>
    public static TheoryData<string, RunMode> TestCases()
    {
        var data = new TheoryData<string, RunMode>();
        foreach (var dir in RunModeEquivalenceTests.TestDirs())
        foreach (var runMode in new[] { RunMode.PerStatement, RunMode.ExpressionsBased })
            data.Add(dir, runMode);
        return data;
    }

    private static (int ExitCode, string Output) Run(string scriptPath, RunMode runMode, CacheMode cacheMode)
    {
        var console = new TestConsole();
        console.Profile.Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var app = new CommandAppTester(console: console);
        app.Configure(config => config.AddCommand<RunCommand>("run"));

        var result = app.Run(
            "run",
            scriptPath,
            "--output-mode", "ConvertReferencePrints",
            "--run-mode", runMode.ToString(),
            "--cache", cacheMode.ToString(),
            "--deterministic",
            "--no-welcome");
        return (result.ExitCode, console.Output.Replace("\r\n", "\n").Trim());
    }

    /// <summary>Checks that both cache policies produce the same successful script output.</summary>
    [Theory]
    [MemberData(nameof(TestCases))]
    public void ClearIntermediatesAndKeepAllProduceSameResults(string caseDir, RunMode runMode)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var scriptPath = Path.Combine(caseDir, "script.mppg");

        var clearing = Run(scriptPath, runMode, CacheMode.ClearIntermediates);
        var keeping = Run(scriptPath, runMode, CacheMode.KeepAll);

        Assert.Equal(0, clearing.ExitCode);
        Assert.Equal(0, keeping.ExitCode);
        Assert.Equal(keeping.Output, clearing.Output);
    }

    /// <summary>Pairs each CLI policy with its expected intermediate retention.</summary>
    public static TheoryData<CacheMode, bool> CachePolicies => new()
    {
        { CacheMode.KeepAll, true },
        { CacheMode.ClearIntermediates, false }
    };

    /// <summary>Checks how the selected CLI mode overrides a conflicting node policy.</summary>
    [Theory]
    [MemberData(nameof(CachePolicies))]
    public void CacheModeControlsIntermediateRetention(CacheMode cacheMode, bool retained)
    {
        var policy = new RunCommand.Settings { CacheMode = cacheMode }.ToCacheSettings();

        Assert.Equal(retained, RetainsIntermediate(policy, nodeClears: retained));
    }

    /// <summary>Supplies the initial settings for run and interactive sessions.</summary>
    public static TheoryData<EvaluationCommandSettings> DefaultSettings => new()
    {
        (EvaluationCommandSettings)new RunCommand.Settings(),
        (EvaluationCommandSettings)new InteractiveCommand.Settings()
    };

    /// <summary>Checks that both execution commands start with KeepAll.</summary>
    [Theory]
    [MemberData(nameof(DefaultSettings))]
    public void ExecutionCommandsRetainIntermediateValuesByDefault(EvaluationCommandSettings settings)
    {
        Assert.Equal(CacheMode.KeepAll, settings.CacheMode);
        Assert.True(RetainsIntermediate(settings.ToCacheSettings(), nodeClears: true));
    }

    private static bool RetainsIntermediate(CacheSettings policy, bool nodeClears)
    {
        var leaf = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "");
        var intermediate = leaf.Negate();
        var root = intermediate.Negate(settings: new ExpressionSettings
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = nodeClears, CheapCacheElementThreshold = 0 }
        });
        var state = new State
        {
            // The small fixture must be eligible for release to distinguish the policies.
            CacheSettings = policy with { CheapCacheElementThreshold = 0 }
        };

        new Expression(root).Compute(state);

        return intermediate.IsComputed;
    }

    /// <summary>Lists the commands and whether their help should offer the cache option.</summary>
    public static TheoryData<string, bool> CommandCacheOptions => new()
    {
        { "run", true },
        { "interactive", true },
        { "convert", true },
        { "manual", false }
    };

    /// <summary>Checks which commands advertise the cache option.</summary>
    [Theory]
    [MemberData(nameof(CommandCacheOptions))]
    public void HelpOffersCachePolicyForExecutionAndConversion(string command, bool offersCachePolicy)
    {
        var console = new TestConsole();
        var app = new CommandAppTester(console: console);
        app.Configure(config =>
        {
            config.AddCommand<RunCommand>("run");
            config.AddCommand<InteractiveCommand>("interactive");
            config.AddCommand<ConvertCommand>("convert");
            config.AddCommand<ManualCommand>("manual");
        });

        var result = app.Run(command, "--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(offersCachePolicy, console.Output.Contains("--cache", StringComparison.Ordinal));
    }

    /// <summary>Lists commands that lack an expression target by default.</summary>
    public static TheoryData<string> NonEvaluatingCommands => new() { "convert", "manual" };

    /// <summary>Checks that manual and plain Nancy conversion reject the cache option.</summary>
    [Theory]
    [MemberData(nameof(NonEvaluatingCommands))]
    public void CommandsRejectCachePoliciesWithoutAnExpressionTarget(string command)
    {
        var console = new TestConsole();
        var app = new CommandAppTester(console: console);
        app.Configure(config =>
        {
            config.AddCommand<ConvertCommand>("convert");
            config.AddCommand<ManualCommand>("manual");
        });

        var result = app.Run(command, "unused.mppg", "--cache", "KeepAll");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("cache", console.Output, StringComparison.OrdinalIgnoreCase);
    }
}
