namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// The command lines that build and run a converted program.
/// </summary>
/// <remarks>
/// A converted program pins its dependencies with <c>#:package</c>, which dotnet materializes as PackageReference items carrying a version.
/// Central package management, which the catalog above this tree enables, rejects those with NU1008, so the generated project opts out of it.
/// </remarks>
static class ConvertedProgram
{
    private const string OutsideCentralPackageManagement = "-p:ManagePackageVersionsCentrally=false";

    public static string[] BuildArguments(string programPath, string buildDir) =>
        ["build", programPath, "-o", buildDir, OutsideCentralPackageManagement];

    /// <summary>
    /// Skips the calling test when no installed SDK can build a file-based app, which is what a converted program is.
    /// </summary>
    /// <remarks>
    /// Without this the whole conversion half of the suite fails with an SDK-resolution error that says nothing about
    /// the test, on any machine whose newest SDK predates file-based apps.
    /// </remarks>
    public static void SkipUnlessRunnable()
    {
        if (FileBasedApps.UnrunnableReason is { } reason)
            Assert.Skip($"Cannot build a converted program: {reason}.");
    }
}
