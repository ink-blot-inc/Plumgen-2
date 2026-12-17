using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Plumgen.GameFiles;

namespace Plumgen.App.Dialogs;

/// <summary>opens modal dialogs over the active window.</summary>
/// <param name="owner">the window the questions belong to (they stay in front of it, and it waits for the answer).</param>
public sealed class DialogService(Func<Window?> owner) : IDialogService
{
    // nested dialogs belong to the most recently opened dialog.
    private readonly Stack<Window> _open = new();

    public async Task<Answer> AskAsync(Question question) =>
        await ShowAsync<Answer?>(new QuestionWindow(question)) ?? new Answer(null, false);

    public Task<string?> AskTextAsync(TextQuestion question) => ShowAsync<string?>(new TextInputWindow(question));

    public Task<BulkEditChoice?> AskBulkEditAsync(BulkEditQuestion question) => ShowAsync<BulkEditChoice?>(new BulkEditWindow(question));

    public async Task<IReadOnlyList<string>> PickAsync(PickQuestion question) =>
        await ShowAsync<IReadOnlyList<string>?>(new PickWindow(question)) ?? [];

    public Task<bool> EditGenerationConfigAsync(BuildBiomes.GenerationConfigViewModel editor) =>
        ShowAsync<bool>(new GenerationConfigWindow { DataContext = editor });

    public Task<SeveralBiomes?> AskSeveralBiomesAsync() => ShowAsync<SeveralBiomes?>(new SeveralBiomesWindow());

    public Task<bool> ReviewImportAsync(BuildBiomes.ImportReviewViewModel review) =>
        ShowAsync<bool>(new ImportReviewWindow { DataContext = review });

    public Task<Plumgen.GameFiles.Import.ImportGameVersion?> AskGameVersionAsync() =>
        ShowAsync<Plumgen.GameFiles.Import.ImportGameVersion?>(new GameVersionWindow());

    public Task<bool> AskValidationOptionsAsync(BuildBiomes.ValidateOptionsViewModel options) =>
        ShowAsync<bool>(new ValidateWindow { DataContext = options });

    public Task<bool> EditValidationSettingsAsync(BuildBiomes.ValidationSettingsViewModel editor) =>
        ShowAsync<bool>(new ValidationSettingsWindow { DataContext = editor });

    public Task ShowQuickStartAsync() => ShowAsync<bool>(new Help.QuickStartWindow());

    public Task ShowAboutAsync(About.AboutViewModel about) => ShowAsync<bool>(new About.AboutWindow { DataContext = about });

    public async Task<string?> PickFolderAsync(string title)
    {
        Window? parent = _open.Count > 0 ? _open.Peek() : owner();
        if (parent is null)
        {
            return null;
        }
        IReadOnlyList<IStorageFolder> folders = await parent.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public void OpenInSystem(string path)
    {
        if (!CanOpen(path))
        {
            Log.Warning($"Didn't open {path}: only folders, web pages and log/text files are opened");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Log.Warning($"Couldn't open {path}", e);
        }
    }

    /// <summary>
    /// restrict shell launches to approved links, folders and text files. opening a script or executable would run it.
    /// </summary>
    public static bool CanOpen(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out Uri? uri) && !uri.IsFile)
        {
            return uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                (path == About.AboutViewModel.Website ||
                 (uri.Host == "dotnet.microsoft.com" && (uri.AbsolutePath == "/download/dotnet" ||
                    uri.AbsolutePath.StartsWith("/download/dotnet/", StringComparison.Ordinal))) ||
                 (uri.Host == "aka.ms" && uri.AbsolutePath == "/dotnet-core-applaunch"));
        }
        if (!Path.IsPathFullyQualified(path) || path.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }
        return Directory.Exists(path)
            || (File.Exists(path) && Path.GetExtension(path).ToLowerInvariant() is ".log" or ".txt");
    }

    // use the topmost dialog as the owner, falling back to the main window. treat a missing owner as cancellation.
    private async Task<T?> ShowAsync<T>(Window window)
    {
        Window? parent = _open.Count > 0 ? _open.Peek() : owner();
        if (parent is null)
        {
            return default;
        }
        _open.Push(window);
        try
        {
            return await window.ShowDialog<T>(parent);
        }
        finally
        {
            _open.Pop();
        }
    }
}
