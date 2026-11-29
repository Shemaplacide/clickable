using System.Windows;

namespace Clickable.App.UI;

/// <summary>Shown the first time the settings window is closed, to explain that Clickable keeps running.</summary>
internal sealed partial class TrayExplanationWindow : Window
{
    public TrayExplanationWindow()
    {
        InitializeComponent();
    }

    /// <summary>True when the user chose to exit instead of keeping Clickable in the tray.</summary>
    public bool ExitRequested { get; private set; }

    private void OnExitClicked(object sender, RoutedEventArgs e)
    {
        ExitRequested = true;
        DialogResult = true;
    }

    private void OnOkClicked(object sender, RoutedEventArgs e) => DialogResult = true;
}
