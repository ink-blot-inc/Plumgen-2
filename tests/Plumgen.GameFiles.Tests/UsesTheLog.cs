namespace Plumgen.GameFiles.Tests;

/// <summary>serialize tests that write to the shared <see cref="Log"/>.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UsesTheLog
{
    public const string Name = "Uses the log";
}
