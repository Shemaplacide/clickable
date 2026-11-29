using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Clickable.App.Interop;
using Clickable.Core.Shortcuts;

namespace Clickable.App.Platform;

/// <summary>
/// Registers the system-wide pause/resume shortcut with <c>RegisterHotKey</c>, using a hidden message-only
/// window on the UI thread. If another app already owns the combination, registration fails cleanly and the
/// settings window shows the conflict instead of silently not working.
/// </summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int HotkeyId = 0x434C; // "CL"
    private static readonly nint MessageOnlyParent = new(-3); // HWND_MESSAGE

    private readonly HwndSource _window;
    private bool _registered;

    public GlobalHotkey()
    {
        _window = new HwndSource(new HwndSourceParameters("Clickable hotkey") { ParentWindow = MessageOnlyParent, Width = 0, Height = 0 });
        _window.AddHook(WindowProc);
    }

    /// <summary>Raised on the UI thread when the shortcut is pressed.</summary>
    public event Action? Pressed;

    public HotkeyGesture? Current { get; private set; }

    /// <summary>Registers <paramref name="gesture"/> (or clears the shortcut when null).</summary>
    /// <returns>An error message for the user, or null on success.</returns>
    public string? Register(HotkeyGesture? gesture)
    {
        Unregister();
        if (gesture is null)
        {
            return null;
        }

        uint modifiers = (uint)gesture.Modifiers | NativeMethods.MOD_NOREPEAT;
        if (NativeMethods.RegisterHotKey(_window.Handle, HotkeyId, modifiers, (uint)gesture.VirtualKey))
        {
            _registered = true;
            Current = gesture;
            return null;
        }

        int error = Marshal.GetLastPInvokeError();
        DiagnosticLog.Warn($"Pause shortcut could not be registered (error {error}).");
        return error == NativeMethods.ERROR_HOTKEY_ALREADY_REGISTERED
            ? $"{gesture} is already used by another app. Choose a different shortcut."
            : $"Windows did not accept {gesture} as a shortcut (error {error}).";
    }

    public void Dispose()
    {
        Unregister();
        _window.RemoveHook(WindowProc);
        _window.Dispose();
    }

    private void Unregister()
    {
        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
            _registered = false;
        }

        Current = null;
    }

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.WM_HOTKEY && wParam == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }

        return 0;
    }
}
