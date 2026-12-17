namespace Plumgen.GameFiles.Tests;

[Collection(UsesTheLog.Name)]
public class LogTests
{
    [Fact]
    public void Writes_level_message_and_error_details()
    {
        using var folder = new TemporaryFolder();
        string logFile = folder.File("plumgen.log");
        Log.Start(logFile);

        Log.Info("Importing BIOMES folder 'Test'");
        Log.Error("Import failed.", new InvalidOperationException("no biomes found"));

        string log = File.ReadAllText(logFile);
        Assert.Contains("[INFO] Importing BIOMES folder 'Test'", log);
        Assert.Contains("[ERROR] Import failed.", log);
        Assert.Contains("System.InvalidOperationException: no biomes found", log);
    }

    [Fact]
    public void The_log_doesnt_name_the_users_account()
    {
        // redact local account names from shared diagnostics.
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string user = Environment.UserName;
        using var folder = new TemporaryFolder();
        string logFile = folder.File("plumgen.log");
        Log.Start(logFile);

        Log.Info($"Importing '{Path.Combine(home, "Documents", "PLUMGEN")}' (also {home.Replace('\\', '/')}/x and ({home}))");
        Log.Error("Failed", new IOException($"Can't read D:{Path.DirectorySeparatorChar}Games{Path.DirectorySeparatorChar}{user}{Path.DirectorySeparatorChar}PCBANKS"));

        string log = File.ReadAllText(logFile);
        Assert.Contains($"'%USERPROFILE%{Path.DirectorySeparatorChar}Documents{Path.DirectorySeparatorChar}PLUMGEN'", log, StringComparison.Ordinal);
        Assert.Contains("(also %USERPROFILE%/x and (%USERPROFILE%))", log, StringComparison.Ordinal);
        Assert.Contains($"Games{Path.DirectorySeparatorChar}<USER>{Path.DirectorySeparatorChar}PCBANKS", log, StringComparison.Ordinal);
        Assert.DoesNotContain(home, log, StringComparison.OrdinalIgnoreCase);
        // only the whole folder name: a longer one that starts the same is kept
        Assert.Equal($"{home}x{Path.DirectorySeparatorChar}a", Log.Private($"{home}x{Path.DirectorySeparatorChar}a"));
    }

    [Fact]
    public void Removes_email_addresses_and_signed_download_parameters()
    {
        Assert.Equal("Contact <EMAIL> at https://example.invalid/file", Log.Private("Contact sample@example.invalid at https://example.invalid/file?signature=private"));
    }

    [Fact]
    public void A_log_that_got_too_big_is_kept_as_the_old_log()
    {
        using var folder = new TemporaryFolder();
        string logFile = folder.File("plumgen.log");
        File.WriteAllText(logFile, new string('x', (int)Log.MaxSizeInBytes + 1));

        Log.Start(logFile);
        Log.Info("new session");

        Assert.Equal(Log.MaxSizeInBytes + 1, new FileInfo(Log.OldLogPath(logFile)).Length);
        Assert.DoesNotContain("x", File.ReadAllText(logFile));
    }

    [Fact]
    public void A_log_that_cant_be_written_doesnt_throw()
    {
        using var folder = new TemporaryFolder();
        Log.Start(folder.File(Path.Combine("missing folder", "plumgen.log")));

        Log.Error("this goes nowhere"); // no exception = pass
    }
}
