using Plumgen.GameFiles;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App.Shell;

/// <summary>loads and saves <c>user_settings.json</c>.</summary>
/// <param name="path">the file; null: not saved anywhere (e.g. in tests).</param>
public sealed class SettingsStore(UserSettings settings, string? path, bool canSave = true)
{
    public UserSettings Settings { get; } = settings;

    /// <summary>settings that are never written to a file.</summary>
    public static SettingsStore InMemory() => new(new UserSettings(), null);

    /// <summary>logs write failures and returns false.</summary>
    public bool Save()
    {
        if (!canSave)
        {
            return false;
        }
        if (path is null)
        {
            return true;
        }
        try
        {
            Settings.Save(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Saving the settings to '{path}' failed.", e);
            return false;
        }
    }
}
