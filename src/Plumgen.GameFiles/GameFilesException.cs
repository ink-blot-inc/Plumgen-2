namespace Plumgen.GameFiles;

/// <summary>reports a game file problem that prevents an operation from completing.</summary>
public sealed class GameFilesException : Exception
{
    public GameFilesException()
    {
    }

    public GameFilesException(string message)
        : base(message)
    {
    }

    public GameFilesException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
