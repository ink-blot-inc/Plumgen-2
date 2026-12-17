namespace Plumgen.GameFiles;

/// <summary>
/// progress for a background operation. a total of zero indicates that the number of steps is unknown.
/// </summary>
public readonly record struct WorkProgress(int Current, int Total, string Message);
