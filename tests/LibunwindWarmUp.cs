using System.Runtime.CompilerServices;

/// <summary>
/// Throws and catches one exception before any test runs. Ubuntu's .NET package uses the system's libunwind (1.8.3), whose first use is
/// not thread-safe: when several tests threw the process's first exceptions at the same moment, the test host died with "Internal CLR
/// error (0x80131506)". Microsoft's own runtime, which the released game carries, has it mended. docs/rig.md, last section. Can go
/// when Ubuntu's libunwind8 has libunwind's pull request 993. In every test project through Directory.Build.props.
/// </summary>
internal static class LibunwindWarmUp
{
#pragma warning disable CA2255 // a module initializer in a library: a test project is one, and it must run before the first test
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Run()
    {
        if (!OperatingSystem.IsLinux())
            return;
        try
        {
            throw new InvalidOperationException("warm-up");
        }
        catch (InvalidOperationException)
        {
        }
    }
}
