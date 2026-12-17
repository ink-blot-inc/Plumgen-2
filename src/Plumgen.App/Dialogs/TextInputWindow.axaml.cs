using Avalonia.Controls;

namespace Plumgen.App.Dialogs;

/// <summary>returns the entered text for a <see cref="TextQuestion"/>, or null on cancellation.</summary>
public sealed partial class TextInputWindow : Window
{
    // the xaml loader needs a constructor without parameters
    public TextInputWindow()
        : this(new TextQuestion("", "", "OK"))
    {
    }

    public TextInputWindow(TextQuestion question)
    {
        InitializeComponent();
        Title = question.Title;
        MessageText.Text = question.Message;
        OkButton.Content = question.OkButton;
        OkButton.Click += (_, _) => Close(Answer.Text ?? "");
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) =>
        {
            Activate();
            Answer.Focus();
        };
    }
}
