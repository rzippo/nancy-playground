using System.ComponentModel;
using Spectre.Console.Cli;
using Unipi.Nancy.Expressions;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Options shared by commands that evaluate MPPG statements.
/// </summary>
public class EvaluationCommandSettings : CommonExecutionSettings
{
    /// <summary>
    /// Whether evaluation releases intermediate curve values after use.
    /// </summary>
    [CommandOption("--cache")]
    [Description("Which computed values are kept. KeepAll (default) disables automatic operand release; ClearIntermediates releases eligible unnamed curve values after use. Applies to newly computed values; cached results are reused.")]
    public CacheMode CacheMode { get; init; } = Cli.CacheMode.KeepAll;

    /// <summary>
    /// The cache policy to install before executing the session.
    /// </summary>
    public CacheSettings ToCacheSettings()
        => CacheMode.ToCacheSettings();
}

/// <summary>
/// Whether evaluation releases intermediate curve values after use.
/// </summary>
public enum CacheMode
{
    /// <summary>
    /// Releases eligible unnamed curve values after the expression using them is computed.
    /// Named values, input leaves, rational values and curves within the dependency's cheap-cache threshold are retained.
    /// </summary>
    ClearIntermediates,
    /// <summary>
    /// Disables automatic operand release, overriding node cache policies for the evaluation.
    /// </summary>
    KeepAll
}

internal static class CacheModeExtensions
{
    /// <summary>Returns the operand release policy for <paramref name="mode"/>.</summary>
    public static CacheSettings ToCacheSettings(this CacheMode mode)
        => mode switch
        {
            CacheMode.KeepAll => new CacheSettings { ClearOperandsWhenComputed = false },
            CacheMode.ClearIntermediates => new CacheSettings { ClearOperandsWhenComputed = true },
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown cache mode.")
        };
}
