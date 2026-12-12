using System.Globalization;
using Unipi.Nancy.Expressions;

namespace Unipi.Nancy.Playground.MppgParser.Visitors.CodeGeneration;

/// <summary>
/// Emits a cache-only evaluation argument without introducing generated variable names.
/// </summary>
internal static class CachePolicyCode
{
    /// <summary>Returns C# for an evaluation argument that sets only the cache policy in <paramref name="settings"/>.</summary>
    public static string ExpressionSettings(CacheSettings settings)
        => "new global::Unipi.Nancy.Expressions.ExpressionSettings { CacheSettings = " +
           "new global::Unipi.Nancy.Expressions.CacheSettings { ClearOperandsWhenComputed = " +
           (settings.ClearOperandsWhenComputed ? "true" : "false") +
           ", CheapCacheElementThreshold = " + settings.CheapCacheElementThreshold.ToString(CultureInfo.InvariantCulture) + " } }";
}
