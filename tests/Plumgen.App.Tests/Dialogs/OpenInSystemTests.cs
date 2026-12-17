using Plumgen.App.Dialogs;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.Dialogs;

/// <summary>'open' never runs a program: only folders, web pages and log/text files are opened.</summary>
public class OpenInSystemTests
{
    [Fact]
    public void Opens_folders_web_pages_and_logs_but_never_programs()
    {
        using var folder = new TemporaryFolder();
        string log = folder.File("MBINCompiler_v7.04.1.log");
        string program = folder.File("MBINCompiler_v7.04.1.exe");
        string script = folder.File("run.bat");
        foreach (string file in new[] { log, program, script })
        {
            File.WriteAllText(file, "");
        }

        Assert.True(DialogService.CanOpen(folder.Path));
        Assert.True(DialogService.CanOpen(log));
        Assert.True(DialogService.CanOpen("https://dotnet.microsoft.com/download/dotnet/8.0"));
        Assert.True(DialogService.CanOpen("https://aka.ms/dotnet-core-applaunch?framework=Microsoft.NETCore.App"));
        Assert.True(DialogService.CanOpen(Plumgen.App.About.AboutViewModel.Website));
        Assert.False(DialogService.CanOpen("https://example.invalid/download/dotnet/8.0"));
        Assert.False(DialogService.CanOpen("http://dotnet.microsoft.com/download/dotnet/8.0"));
        Assert.False(DialogService.CanOpen("https://aka.ms/other"));
        Assert.False(DialogService.CanOpen(@"\\server\folder\file.txt"));
        Assert.False(DialogService.CanOpen(program));
        Assert.False(DialogService.CanOpen(script));
        Assert.False(DialogService.CanOpen("file:///C:/Windows/System32/calc.exe"));
        Assert.False(DialogService.CanOpen("calc.exe")); // not a full path: windows would look it up and run it
        Assert.False(DialogService.CanOpen(Path.Combine(folder.Path, "missing folder")));
    }
}
