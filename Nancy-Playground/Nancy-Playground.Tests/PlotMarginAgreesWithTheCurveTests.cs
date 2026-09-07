using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// What a plot draws past the requested <c>xlim</c> has to be the curve, not a projection of the last segment.
/// </summary>
/// <remarks>
/// The frame reaches a little past the data limit, and the gap used to be filled by continuing the slope of the last plotted segment.
/// Where <c>xlim</c> landed on a breakpoint the curve was then drawn going the wrong way, silently, at the right-hand end where a reader looks: one run drew a curve climbing at the old rate while printing the new value for the same point.
/// Fixed upstream in <c>Unipi.Nancy</c> 1.4.7, which samples the margin instead; this pins it from here, since nothing in this repository looked at what a plot drew before.
/// Reported as F12 in the backlog, planned in <c>projects/nancy/plans/PlotMarginExtrapolation</c>.
/// </remarks>
public class PlotMarginAgreesWithTheCurveTests
{
    /// <summary>
    /// A curve whose rate changes by a factor of twenty exactly at the requested limit, so a projection of the old slope cannot pass for the new value by accident.
    /// </summary>
    private const string BreakpointAtTheLimit = "uaf( [(0,0)1(1,1)[ [(1,1)20(+inf,+inf)[ )";

    /// <summary>
    /// A curve that is flat after the limit, the other way round: a projection would climb where the curve does not.
    /// </summary>
    private const string FlatAfterTheLimit = "upp( period( [(0,0)2(1/2,1)[ [(1/2,1)0(1,1)[ ), 1, 1 )";

    [Theory]
    [InlineData(BreakpointAtTheLimit, "[0, 1]")]
    [InlineData(FlatAfterTheLimit, "[0, 1/2]")]
    // a limit inside a segment, where a projection and the curve agree, so this one guards the fix from overshooting
    [InlineData(BreakpointAtTheLimit, "[0, 3/4]")]
    public void EveryDrawnPointIsTheCurveAtThatPoint(string curve, string xlim)
    {
        var drawn = DrawnCoordinates($"h := {curve}", $"plotTikz(h, xlim={xlim}, out=\"probe.tikz\")");

        Assert.NotEmpty(drawn);

        foreach (var (x, y) in drawn)
        {
            var atX = ValueAt(curve, x);
            Assert.True(
                Math.Abs(atX - y) < 1e-9,
                $"the plot draws ({x}, {y}) where the curve is {atX} at {x}");
        }
    }

    /// <summary>
    /// The margin is still drawn: the fix samples it rather than removing it, so the polyline reaches past the requested limit.
    /// </summary>
    [Fact]
    public void TheDrawingStillReachesPastTheRequestedLimit()
    {
        var drawn = DrawnCoordinates(
            $"h := {BreakpointAtTheLimit}",
            "plotTikz(h, xlim=[0, 1], out=\"probe.tikz\")");

        Assert.True(drawn[^1].X > 1.0, $"the drawing stops at {drawn[^1].X}, without a margin past 1");
    }

    /// <summary>
    /// Runs the script and reads back the coordinates of the curve's own polyline, which is the first one the TikZ carries.
    /// </summary>
    private static IReadOnlyList<(double X, double Y)> DrawnCoordinates(params string[] lines)
    {
        using var dir = new TemporaryDirectory();
        var scriptPath = Path.Combine(dir.Path, "script.mppg");
        File.WriteAllText(scriptPath, string.Join(Environment.NewLine, lines), Encoding.UTF8);

        Run(["run", scriptPath, "--deterministic", "--no-welcome", "--no-gui"]);

        var tikz = File.ReadAllText(Path.Combine(dir.Path, "probe.tikz"));
        var plot = Regex.Match(tikz, @"\\addplot\s*\[[^\]]*\]\s*coordinates\s*\{([^}]*)\}");
        Assert.True(plot.Success, $"no plotted coordinates in:{Environment.NewLine}{tikz}");

        return Regex.Matches(plot.Groups[1].Value, @"\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\)")
            .Select(m => (
                double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
            .ToList();
    }

    /// <summary>
    /// What the tool itself says the curve is at <paramref name="x"/>, so the two answers compared are both its own.
    /// </summary>
    private static double ValueAt(string curve, double x)
    {
        using var dir = new TemporaryDirectory();
        var scriptPath = Path.Combine(dir.Path, "value.mppg");
        var point = x.ToString("R", CultureInfo.InvariantCulture);
        File.WriteAllText(
            scriptPath,
            $"h := {curve}{Environment.NewLine}h({point}){Environment.NewLine}",
            Encoding.UTF8);

        var output = Run(["run", scriptPath, "--deterministic", "--no-welcome", "--no-gui"]);

        var printed = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault(line => Regex.IsMatch(line, @"^-?\d+(/\d+)?$"));

        Assert.NotNull(printed);
        var parts = printed!.Split('/');
        return parts.Length == 2
            ? double.Parse(parts[0], CultureInfo.InvariantCulture)
                / double.Parse(parts[1], CultureInfo.InvariantCulture)
            : double.Parse(parts[0], CultureInfo.InvariantCulture);
    }

    private static string Run(string[] args)
    {
        var console = new TestConsole();
        console.Profile.Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var app = new CommandAppTester(console: console);
        app.Configure(config => config.AddCommand<RunCommand>("run"));
        app.Run(args);

        return console.Output;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; }

        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), $"nancy-playground-plot-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
