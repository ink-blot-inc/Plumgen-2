using CommunityToolkit.Mvvm.ComponentModel;

namespace Plumgen.App.Shell;

/// <summary>shares status messages and errors across all tabs.</summary>
public sealed partial class StatusBarViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Message { get; private set; } = "";

    /// <summary>true while the message is an error (shown in red).</summary>
    [ObservableProperty]
    public partial bool IsError { get; private set; }

    public void Show(string message)
    {
        Message = message;
        IsError = false;
    }

    public void ShowError(string message)
    {
        Message = message;
        IsError = true;
    }
}
