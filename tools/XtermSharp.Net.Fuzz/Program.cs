using SharpFuzz;

namespace XtermSharp.Net.Fuzz;

/// <summary>
/// libFuzzer entry point for the single engine target.
/// </summary>
/// <remarks>
/// <para>
/// Under libFuzzer this method is never reached with useful arguments: the engine
/// invokes the instrumented process with its own flags. Outside libFuzzer
/// (a plain <c>XtermSharp.Net.Fuzz &lt;inputfile&gt;</c> invocation) SharpFuzz falls
/// back to single-file replay mode and reads the input path from <c>args[1]</c>,
/// which is the reproducer workflow used by the fuzz scripts.
/// </para>
/// <para>
/// The target contract: nothing may escape <see cref="TerminalTarget.Run"/> except
/// <see cref="FuzzAssertionException"/>; any other exception is a finding and is
/// reported by libFuzzer as a crash artifact.
/// </para>
/// </remarks>
internal static class Program
{
    /// <summary>Runs the fuzz loop (or one replay file).</summary>
    /// <returns>Always 0; crashes surface as exceptions inside the target.</returns>
    private static int Main()
    {
        Fuzzer.LibFuzzer.Run(TerminalTarget.Run);
        return 0;
    }
}
