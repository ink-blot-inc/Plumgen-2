using Plumgen.App.BuildBiomes;
using Plumgen.App.Dialogs;

namespace Plumgen.App.Tests;

/// <summary>
/// records prompts and consumes queued responses in order. an empty queue simulates closing the dialog.
/// </summary>
public sealed class FakeDialogs : IDialogService
{
    public List<ImportReviewViewModel> ImportReviews { get; } = [];
    public Func<ImportReviewViewModel, bool>? ReviewFolders { get; set; }

    public Task<bool> ReviewImportAsync(ImportReviewViewModel review)
    {
        ImportReviews.Add(review);
        return Task.FromResult(ReviewFolders?.Invoke(review) ?? review.CanContinue);
    }

    private readonly Queue<Answer> _answers = [];
    private readonly Queue<BulkEditChoice?> _bulkEditChoices = [];
    private readonly Queue<IReadOnlyList<string>> _picks = [];
    private readonly Queue<Func<GenerationConfigViewModel, bool>> _configEdits = [];
    private readonly Queue<SeveralBiomes?> _severalBiomes = [];

    public List<GenerationConfigViewModel> ConfigEditsShown { get; } = [];

    public List<Question> Asked { get; } = [];

    public List<BulkEditQuestion> BulkEditsAsked { get; } = [];

    public List<PickQuestion> PicksAsked { get; } = [];

    /// <summary>the next "pick from a list" question gets these items (none = cancelled).</summary>
    public FakeDialogs Pick(params string[] items)
    {
        _picks.Enqueue(items);
        return this;
    }

    public Task<IReadOnlyList<string>> PickAsync(PickQuestion question)
    {
        PicksAsked.Add(question);
        return Task.FromResult(_picks.TryDequeue(out IReadOnlyList<string>? items) ? items : []);
    }

    /// <summary>the next question gets this answer (button position; null = window closed).</summary>
    public FakeDialogs Answer(int? button, bool isChecked = false)
    {
        _answers.Enqueue(new Answer(button, isChecked));
        return this;
    }

    /// <summary>the next bulk edit question gets this answer (null = cancelled).</summary>
    public FakeDialogs AnswerBulkEdit(BulkEditChoice? choice)
    {
        _bulkEditChoices.Enqueue(choice);
        return this;
    }

    public Task<BulkEditChoice?> AskBulkEditAsync(BulkEditQuestion question)
    {
        BulkEditsAsked.Add(question);
        return Task.FromResult(_bulkEditChoices.TryDequeue(out BulkEditChoice? choice) ? choice : null);
    }

    public Task<Answer> AskAsync(Question question)
    {
        Asked.Add(question);
        return Task.FromResult(_answers.TryDequeue(out Answer? answer) ? answer : new Answer(null, false));
    }

    /// <summary>
    /// applies <paramref name="edit"/> to the next generation dialog and returns the simulated save decision.
    /// </summary>
    public FakeDialogs EditGenerationConfig(Func<GenerationConfigViewModel, bool> edit)
    {
        _configEdits.Enqueue(edit);
        return this;
    }

    public Task<bool> EditGenerationConfigAsync(GenerationConfigViewModel editor)
    {
        ConfigEditsShown.Add(editor);
        return Task.FromResult(_configEdits.TryDequeue(out var edit) && edit(editor));
    }

    /// <summary>the next 'generate several biomes' question gets this answer (null = cancelled).</summary>
    public FakeDialogs AnswerSeveralBiomes(SeveralBiomes? choice)
    {
        _severalBiomes.Enqueue(choice);
        return this;
    }

    private readonly Queue<Plumgen.GameFiles.Import.ImportGameVersion?> _gameVersions = [];

    /// <summary>number of source version prompts.</summary>
    public int GameVersionsAsked { get; private set; }

    /// <summary>
    /// queues a source version or null for cancellation. the default response selects worlds part 2 or later.
    /// </summary>
    public FakeDialogs AnswerGameVersion(Plumgen.GameFiles.Import.ImportGameVersion? version)
    {
        _gameVersions.Enqueue(version);
        return this;
    }

    public Task<Plumgen.GameFiles.Import.ImportGameVersion?> AskGameVersionAsync()
    {
        GameVersionsAsked++;
        return Task.FromResult(_gameVersions.TryDequeue(out var version) ? version : Plumgen.GameFiles.Import.ImportGameVersion.WorldsPart2OrLater);
    }

    public Task<SeveralBiomes?> AskSeveralBiomesAsync() =>
        Task.FromResult(_severalBiomes.TryDequeue(out SeveralBiomes? choice) ? choice : null);

    private readonly Queue<Func<ValidateOptionsViewModel, bool>> _validateAnswers = [];
    private readonly Queue<Func<ValidationSettingsViewModel, bool>> _settingsEdits = [];

    public List<ValidateOptionsViewModel> ValidateWindowsShown { get; } = [];

    /// <summary>configures validation choices for the next dialog. an empty queue cancels validation.</summary>
    public FakeDialogs AnswerValidate(Func<ValidateOptionsViewModel, bool> answer)
    {
        _validateAnswers.Enqueue(answer);
        return this;
    }

    public Task<bool> AskValidationOptionsAsync(ValidateOptionsViewModel options)
    {
        ValidateWindowsShown.Add(options);
        return Task.FromResult(_validateAnswers.TryDequeue(out var answer) && answer(options));
    }

    /// <summary>the next advanced settings window: <paramref name="edit"/> types numbers, and says whether it's saved.</summary>
    public FakeDialogs EditValidationSettings(Func<ValidationSettingsViewModel, bool> edit)
    {
        _settingsEdits.Enqueue(edit);
        return this;
    }

    public Task<bool> EditValidationSettingsAsync(ValidationSettingsViewModel editor) =>
        Task.FromResult(_settingsEdits.TryDequeue(out var edit) && edit(editor));

    private readonly Queue<string?> _texts = [];

    public List<TextQuestion> TextsAsked { get; } = [];

    /// <summary>the next "type something" question gets this answer (null = cancelled).</summary>
    public FakeDialogs AnswerText(string? text)
    {
        _texts.Enqueue(text);
        return this;
    }

    public Task<string?> AskTextAsync(TextQuestion question)
    {
        TextsAsked.Add(question);
        return Task.FromResult(_texts.TryDequeue(out string? text) ? text : null);
    }

    private readonly Queue<string?> _folders = [];

    public List<string> FoldersAsked { get; } = [];

    /// <summary>the next "choose a folder" question gets this folder (null = cancelled).</summary>
    public FakeDialogs AnswerFolder(string? folder)
    {
        _folders.Enqueue(folder);
        return this;
    }

    public Task<string?> PickFolderAsync(string title)
    {
        FoldersAsked.Add(title);
        return Task.FromResult(_folders.TryDequeue(out string? folder) ? folder : null);
    }

    public int QuickStartsShown { get; private set; }

    public Task ShowQuickStartAsync()
    {
        QuickStartsShown++;
        return Task.CompletedTask;
    }

    public List<Plumgen.App.About.AboutViewModel> AboutsShown { get; } = [];

    public Task ShowAboutAsync(Plumgen.App.About.AboutViewModel about)
    {
        AboutsShown.Add(about);
        return Task.CompletedTask;
    }

    /// <summary>records open requests without starting external applications.</summary>
    public List<string> Opened { get; } = [];

    public void OpenInSystem(string path) => Opened.Add(path);
}
