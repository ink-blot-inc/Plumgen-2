using Avalonia.Controls;
using Avalonia.Input;

namespace Plumgen.App.Dialogs;

/// <summary>the window of a <see cref="Question"/>: the message, an optional checkbox, and one button per answer.</summary>
public sealed partial class QuestionWindow : Window
{
    // needed by the xaml loader; the app uses the other constructor
    public QuestionWindow()
    {
        InitializeComponent();
    }

    public QuestionWindow(Question question) : this()
    {
        Title = question.Title;
        MessageText.Text = question.Message;
        if (question.CheckBoxText is { } checkBoxText)
        {
            Option.Content = checkBoxText;
            Option.IsVisible = true;
        }
        for (int i = 0; i < question.Buttons.Count; i++)
        {
            int position = i; // each button needs its own copy: the loop variable keeps changing
            var button = new Button { Content = question.Buttons[i], IsDefault = !question.RequiresConsent && i == 0, MinWidth = 80 };
            if (question.RequiresConsent)
            {
                button.Classes.Add(i == 0 ? "create" : "danger");
            }
            button.Click += (_, _) => Close(new Answer(position, Option.IsChecked == true));
            Buttons.Children.Add(button);
        }
        // treat escape and the window close button as cancellation.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(new Answer(null, false));
            }
        };
        Opened += (_, _) =>
        {
            Activate();
            Buttons.Children[question.RequiresConsent ? 1 : 0].Focus();
        };
    }
}
