using System;
using System.Windows;
using System.Windows.Input;
using Clickable.Core.Keyboard;
using Clickable.Core.Shortcuts;

namespace Clickable.App.UI;

/// <summary>The settings window. Logic lives in <see cref="MainViewModel"/>; this file handles raw key input.</summary>
internal sealed partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly AppController _controller;

    public MainWindow(MainViewModel viewModel, AppController controller)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _controller = controller;
        DataContext = viewModel;
        _viewModel.RestoreDefaultsRequested += ConfirmRestoreDefaults;
        SourceInitialized += (_, _) =>
        {
            _controller.Theme.ApplyTitleBar(this);
            FitToWorkArea();
        };
    }

    /// <summary>Keeps the window on screen on small or highly scaled displays (e.g. 200% on a 1080p laptop).</summary>
    private void FitToWorkArea()
    {
        Rect workArea = SystemParameters.WorkArea;
        Width = Math.Min(Width, workArea.Width - 32);
        Height = Math.Min(Height, workArea.Height - 32);
        MinWidth = Math.Min(MinWidth, Width);
        MinHeight = Math.Min(MinHeight, Height);
    }

    private void ConfirmRestoreDefaults()
    {
        MessageBoxResult answer = MessageBox.Show(
            this,
            "Restore all Clickable settings to their defaults?\n\nVolume, sound profile, key mapping, shortcut, excluded apps and startup options will be reset.",
            "Restore defaults",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes)
        {
            _controller.RestoreDefaults();
        }
    }

    private void OnTestAreaMouseDown(object sender, MouseButtonEventArgs e) => TestArea.Focus();

    /// <summary>
    /// Lights the matching tile. Keys are marked handled so Alt does not open menus and arrows do not scroll,
    /// except Tab, which still moves focus so keyboard users are never trapped in the test area.
    /// </summary>
    private void OnTestAreaKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };

        int virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (KeyClassifier.Classify(virtualKey) is KeyCategory category)
        {
            // WPF reports Caps Lock after Windows has toggled it.
            bool? capsOn = category == KeyCategory.CapsLock ? Keyboard.IsKeyToggled(Key.CapsLock) : null;
            _viewModel.ShowTestKey(category, capsOn);
        }

        e.Handled = key != Key.Tab;
    }

    private void OnExcludedAppKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.AddExcludedAppCommand.Execute(null);
            e.Handled = true;
        }
    }

    // The global shortcut is suspended while the shortcut box has focus, otherwise pressing the current
    // shortcut would pause sounds instead of being recorded.
    private void OnShortcutFocused(object sender, KeyboardFocusChangedEventArgs e) => _controller.SuspendPauseShortcut();

    private void OnShortcutUnfocused(object sender, KeyboardFocusChangedEventArgs e) => _controller.ResumePauseShortcut();

    private void OnShortcutKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        HotkeyModifiers modifiers = CurrentModifiers();

        // Plain Tab / Shift+Tab keep normal focus navigation.
        if (key == Key.Tab && (modifiers & ~HotkeyModifiers.Shift) == HotkeyModifiers.None)
        {
            return;
        }

        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return; // Wait for the main key.
        }

        if (key == Key.Escape && modifiers == HotkeyModifiers.None)
        {
            Keyboard.ClearFocus();
            return;
        }

        _viewModel.CaptureShortcut(modifiers, KeyInterop.VirtualKeyFromKey(key));
    }

    private static HotkeyModifiers CurrentModifiers()
    {
        HotkeyModifiers modifiers = HotkeyModifiers.None;
        ModifierKeys wpf = Keyboard.Modifiers;
        if (wpf.HasFlag(ModifierKeys.Control))
        {
            modifiers |= HotkeyModifiers.Ctrl;
        }

        if (wpf.HasFlag(ModifierKeys.Alt))
        {
            modifiers |= HotkeyModifiers.Alt;
        }

        if (wpf.HasFlag(ModifierKeys.Shift))
        {
            modifiers |= HotkeyModifiers.Shift;
        }

        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
        {
            modifiers |= HotkeyModifiers.Win;
        }

        return modifiers;
    }
}
