using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Plumgen.App.Dialogs;
using Plumgen.App.Export;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Common;
using Plumgen.GameFiles;
using Plumgen.GameFiles.Tests;

namespace Plumgen.App.Tests.Export;

public sealed class CustomTreeConsentTests
{
    [AvaloniaFact]
    public async Task Only_agree_checks_the_box_and_enabling_again_requires_a_new_answer()
    {
        using var folder = new TemporaryFolder();
        var view = new ExportView();
        var window = new Window { Content = view, Width = 1400, Height = 850 };
        var model = new ExportViewModel(new Project(), new AppFolders(folder.Path), new StatusBarViewModel(),
            new DialogService(() => window), SettingsStore.InMemory(), ExportServices.Real(), new PythonRandom(1));
        view.DataContext = model;
        window.Show();
        var box = view.CustomHqTreesBox;

        static void Click(Window owner, Control target)
        {
            owner.UpdateLayout();
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), owner)!.Value;
            owner.MouseMove(center);
            owner.MouseDown(center, MouseButton.Left);
            owner.MouseUp(center, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        QuestionWindow Prompt()
        {
            Assert.True(box.IsEffectivelyEnabled);
            Click(window, box);
            Assert.False(model.CustomHqTrees);
            Assert.False(box.IsChecked);
            return Assert.IsType<QuestionWindow>(Assert.Single(window.OwnedWindows));
        }

        try
        {
            QuestionWindow prompt = Prompt();
            var decline = Assert.IsType<Button>(prompt.Buttons.Children[1]);
            Assert.Equal("No Way!", decline.Content);
            Assert.Contains("danger", decline.Classes);
            Click(prompt, decline);
            await model.ToggleCustomHqTreesCommand.ExecutionTask!;

            Prompt().Close();
            await model.ToggleCustomHqTreesCommand.ExecutionTask!;

            prompt = Prompt();
            prompt.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Empty(window.OwnedWindows);
            await model.ToggleCustomHqTreesCommand.ExecutionTask!;

            prompt = Prompt();
            var agree = Assert.IsType<Button>(prompt.Buttons.Children[0]);
            Assert.Equal("I Agree", agree.Content);
            Assert.Contains("create", agree.Classes);
            Assert.False(agree.IsDefault);
            Click(prompt, agree);
            await model.ToggleCustomHqTreesCommand.ExecutionTask!;
            Assert.True(model.CustomHqTrees);
            Assert.True(box.IsChecked);

            Click(window, box);
            Assert.False(box.IsChecked);
            Assert.Empty(window.OwnedWindows);

            Assert.True(box.Focus());
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            Assert.IsType<QuestionWindow>(Assert.Single(window.OwnedWindows)).Close();
            await model.ToggleCustomHqTreesCommand.ExecutionTask!;
            Assert.False(model.CustomHqTrees);
            Assert.True(box.IsEffectivelyEnabled);
        }
        finally
        {
            window.Close();
        }
    }
}
