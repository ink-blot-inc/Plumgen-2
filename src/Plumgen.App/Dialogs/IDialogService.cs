using Plumgen.Core.Biomes;

namespace Plumgen.App.Dialogs;

/// <summary>modal prompt with a choice of buttons and an optional checkbox.</summary>
/// <param name="Buttons">the answers, e.g. ["yes", "no"]. the first is the default unless explicit consent is required.</param>
/// <param name="CheckBoxText">an optional checkbox below the message, e.g. "don't ask again".</param>
/// <param name="RequiresConsent">show agree and decline actions and focus decline when opening.</param>
public sealed record Question(string Title, string Message, IReadOnlyList<string> Buttons, string? CheckBoxText = null, bool RequiresConsent = false);

/// <summary>describes the pending edit so the user can choose which biomes and prop categories to change.</summary>
/// <param name="AttributeName">e.g. "<c>MaxScale</c>".</param>
/// <param name="Change">e.g. "set to 2" or "multiplied by 2".</param>
/// <param name="SelectedBiome">the selected biome's name.</param>
/// <param name="BiomeCount">how many biomes there are.</param>
/// <param name="SelectedCategory">the selected prop's list (ticked at first).</param>
public sealed record BulkEditQuestion(string AttributeName, string Change, string SelectedBiome, int BiomeCount, PropCategory SelectedCategory);

/// <summary>biomes and prop categories targeted by a bulk edit.</summary>
public sealed record BulkEditChoice(bool AllBiomes, IReadOnlyList<PropCategory> Categories);

/// <summary>pick one or more items from a list, e.g. presets to load.</summary>
/// <param name="PickButton">the button's text, e.g. "add to biome list".</param>
public sealed record PickQuestion(string Title, string Message, IReadOnlyList<string> Items, string PickButton);

/// <summary>a question answered by typing, e.g. the name of a new tile type.</summary>
/// <param name="OkButton">the button's text, e.g. "add".</param>
public sealed record TextQuestion(string Title, string Message, string OkButton);

/// <summary>'generate several biomes': how many, and whether in blend mode.</summary>
public sealed record SeveralBiomes(int Count, bool BlendMode);

/// <summary>the user's answer to a <see cref="Question"/>.</summary>
/// <param name="Button">the position of the button clicked, or null if the window was closed (escape).</param>
/// <param name="IsChecked">whether the checkbox was ticked.</param>
public sealed record Answer(int? Button, bool IsChecked);

/// <summary>provides modal prompts for view models. tests can supply responses without opening windows.</summary>
public interface IDialogService
{
    Task<bool> ReviewImportAsync(BuildBiomes.ImportReviewViewModel review);

    Task<Answer> AskAsync(Question question);

    /// <summary>prompts for text and returns null on cancellation.</summary>
    Task<string?> AskTextAsync(TextQuestion question);

    /// <summary>returns selected items or an empty collection on cancellation.</summary>
    Task<IReadOnlyList<string>> PickAsync(PickQuestion question);

    /// <summary>shows the 'configure generated biomes' window for <paramref name="editor"/>; true if saved.</summary>
    Task<bool> EditGenerationConfigAsync(BuildBiomes.GenerationConfigViewModel editor);

    /// <summary>
    /// prompts for the source game version before import or template creation. returns null on cancellation.
    /// </summary>
    Task<Plumgen.GameFiles.Import.ImportGameVersion?> AskGameVersionAsync();

    /// <summary>asks how many biomes to generate (and blend mode); null if cancelled.</summary>
    Task<SeveralBiomes?> AskSeveralBiomesAsync();

    /// <summary>shows the 'validate all biomes' window for <paramref name="options"/>; true for 'validate'.</summary>
    Task<bool> AskValidationOptionsAsync(BuildBiomes.ValidateOptionsViewModel options);

    /// <summary>shows 'validate all biomes: advanced settings' for <paramref name="editor"/>; true if saved.</summary>
    Task<bool> EditValidationSettingsAsync(BuildBiomes.ValidationSettingsViewModel editor);

    /// <summary>returns the scope of the bulk edit or null on cancellation.</summary>
    Task<BulkEditChoice?> AskBulkEditAsync(BulkEditQuestion question);

    /// <summary>shows the quick start guide.</summary>
    Task ShowQuickStartAsync();

    /// <summary>shows 'about plumgen'.</summary>
    Task ShowAboutAsync(About.AboutViewModel about);

    /// <summary>prompts for a folder and returns null on cancellation.</summary>
    Task<string?> PickFolderAsync(string title);

    /// <summary>opens a supported file or folder with the system's default application.</summary>
    void OpenInSystem(string path);
}

/// <summary>shortcuts for the most common questions.</summary>
public static class DialogServiceExtensions
{
    /// <summary>returns true only for the first button. closing the dialog counts as declining.</summary>
    public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string title, string message, string yes = "Yes", string no = "No") =>
        (await dialogs.AskAsync(new Question(title, message, [yes, no]))).Button == 0;

    /// <summary>shows a message with a single confirmation button.</summary>
    public static Task TellAsync(this IDialogService dialogs, string title, string message) =>
        dialogs.AskAsync(new Question(title, message, ["OK"]));
}
