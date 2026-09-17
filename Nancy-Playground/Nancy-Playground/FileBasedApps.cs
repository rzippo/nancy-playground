using System.Diagnostics;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Whether the machine can run the programs <c>convert</c> writes.
/// </summary>
/// <remarks>
/// A converted program is a file-based app, run as <c>dotnet run program.cs</c>, which the .NET SDK supports from
/// version 10. Conversion itself works anywhere: only running the result needs the SDK, so this answers a warning,
/// never a refusal.
/// </remarks>
internal static class FileBasedApps
{
    /// <summary>The first SDK major version that runs a file-based app.</summary>
    internal const int MinimumSdkMajorVersion = 10;

    private static Support? cached;

    /// <summary>What was found when the SDKs were last looked up, asking <c>dotnet</c> at most once per process.</summary>
    internal static Support Supported => cached ??= Look();

    /// <summary>The outcome of looking for an SDK that can run a file-based app.</summary>
    /// <param name="CanRun">Whether an SDK new enough to run one was found.</param>
    /// <param name="InstalledVersions">The SDK versions found, empty when none were or none could be listed.</param>
    /// <param name="Determined">Whether <c>dotnet</c> could be asked at all; when false, <paramref name="CanRun"/> says nothing.</param>
    internal readonly record struct Support(bool CanRun, IReadOnlyList<string> InstalledVersions, bool Determined);

    private static Support Look()
    {
        var versions = ListSdkVersions();
        if (versions is null)
            return new Support(CanRun: false, [], Determined: false);

        var canRun = versions.Any(version => MajorVersionOf(version) >= MinimumSdkMajorVersion);
        return new Support(canRun, versions, Determined: true);
    }

    /// <summary>The versions reported by <c>dotnet --list-sdks</c>, or null when it could not be run.</summary>
    private static IReadOnlyList<string>? ListSdkVersions()
    {
        try
        {
            var startInfo = new ProcessStartInfo("dotnet", "--list-sdks")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using var process = Process.Start(startInfo);
            if (process is null)
                return null;

            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(milliseconds: 5000))
            {
                try { process.Kill(entireProcessTree: true); } catch { /* it is already gone */ }
                return null;
            }

            if (process.ExitCode != 0)
                return null;

            // each line reads "10.0.401 [/usr/share/dotnet/sdk]"
            return output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => line.Split(' ', 2)[0])
                .Where(version => version.Length > 0)
                .ToList();
        }
        catch
        {
            // dotnet is not on PATH, or the platform forbids starting it
            return null;
        }
    }

    private static int MajorVersionOf(string version)
    {
        var head = version.Split('.', 2)[0];
        return int.TryParse(head, out var major) ? major : -1;
    }

    /// <summary>Why a converted program cannot be run here, or null when it can or when nothing could be established.</summary>
    internal static string? UnrunnableReason
    {
        get
        {
            var support = Supported;
            if (!support.Determined || support.CanRun)
                return null;

            var found = support.InstalledVersions.Count == 0
                ? "none found"
                : $"found {string.Join(", ", support.InstalledVersions)}";
            return $"running it needs the .NET {MinimumSdkMajorVersion} SDK or newer ({found})";
        }
    }
}
