using System;
using Microsoft.Win32;

namespace Clickable.App.Platform;

/// <summary>
/// Watches for lock/unlock, user switching, remote-session changes and sleep/resume. After any of these,
/// held-key state may be stale (key-ups are not delivered on secure screens) and the audio device may have
/// changed, so the app resets key tracking and reopens audio output.
/// </summary>
internal sealed class SessionMonitor : IDisposable
{
    public SessionMonitor()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    /// <summary>The session was unlocked, reconnected, or resumed: key state should be reset.</summary>
    public event Action? KeyStateInvalidated;

    /// <summary>The PC resumed from sleep or hibernation: audio output should be reopened.</summary>
    public event Action? Resumed;

    /// <summary>The PC is about to sleep: stop sounds now.</summary>
    public event Action? Suspending;

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        DiagnosticLog.Info($"Session change: {e.Reason}.");
        KeyStateInvalidated?.Invoke();
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        switch (e.Mode)
        {
            case PowerModes.Suspend:
                DiagnosticLog.Info("System is suspending.");
                Suspending?.Invoke();
                break;
            case PowerModes.Resume:
                DiagnosticLog.Info("System resumed.");
                KeyStateInvalidated?.Invoke();
                Resumed?.Invoke();
                break;
        }
    }
}
