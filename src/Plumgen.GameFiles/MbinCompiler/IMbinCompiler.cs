namespace Plumgen.GameFiles.MbinCompiler;

/// <summary>
/// converts between binary mbin and editable mxml files. implementations can use the bundled library or a separate
/// compiler.
/// </summary>
public interface IMbinCompiler
{
    /// <summary>path to the compiler log for conversion failures.</summary>
    string LogFile { get; }

    /// <summary>converts every file in <paramref name="folders"/>. returns mbincompiler's exit code (0: no problems).</summary>
    Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default);

    /// <summary>checks runtime availability by querying the compiler version.</summary>
    Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default);
}
