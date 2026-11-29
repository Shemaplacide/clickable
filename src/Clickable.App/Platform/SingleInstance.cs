using System;
using System.Threading;
using Clickable.App.Interop;

namespace Clickable.App.Platform;

/// <summary>
/// Ensures only one Clickable runs per Windows session, and lets a second launch ask the first one to
/// show its window (or to exit, which the installer uses before upgrading or uninstalling).
/// </summary>
/// <remarks>
/// The names below are fixed application identifiers, not device or user identifiers. The mutex name must
/// match <c>AppMutex</c> in installer/Clickable.iss.
/// </remarks>
internal sealed class SingleInstance : IDisposable
{
    public const string MutexName = "Clickable.SingleInstance.6F1C2A0E";
    private const string ActivateEventName = "Clickable.Activate.6F1C2A0E";
    private const string ExitEventName = "Clickable.Exit.6F1C2A0E";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private readonly EventWaitHandle _exitEvent;
    private readonly RegisteredWaitHandle _activateWait;
    private readonly RegisteredWaitHandle _exitWait;

    private SingleInstance(Mutex mutex, Action onActivate, Action onExit)
    {
        _mutex = mutex;
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        _activateWait = ThreadPool.RegisterWaitForSingleObject(_activateEvent, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
        _exitWait = ThreadPool.RegisterWaitForSingleObject(_exitEvent, (_, _) => onExit(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Becomes the primary instance, or returns null if another instance already is.</summary>
    /// <param name="onActivate">Called on a thread-pool thread when another launch asks us to show ourselves.</param>
    /// <param name="onExit">Called on a thread-pool thread when the installer asks us to exit.</param>
    public static SingleInstance? TryAcquire(Action onActivate, Action onExit)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        return new SingleInstance(mutex, onActivate, onExit);
    }

    /// <summary>Asks the running instance to show its window. Returns false if none is running.</summary>
    public static bool SignalActivate()
    {
        // Let the running instance bring its window to the front (Windows blocks focus stealing otherwise).
        NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);
        return TrySignal(ActivateEventName);
    }

    /// <summary>Asks the running instance to exit and waits up to <paramref name="timeout"/>.</summary>
    public static bool SignalExitAndWait(TimeSpan timeout)
    {
        if (!TrySignal(ExitEventName))
        {
            return true; // Nothing running.
        }

        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (!Mutex.TryOpenExisting(MutexName, out Mutex? existing))
            {
                return true;
            }

            existing.Dispose();
            Thread.Sleep(100);
        }

        return false;
    }

    public void Dispose()
    {
        _activateWait.Unregister(null);
        _exitWait.Unregister(null);
        _activateEvent.Dispose();
        _exitEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private static bool TrySignal(string eventName)
    {
        if (!EventWaitHandle.TryOpenExisting(eventName, out EventWaitHandle? handle))
        {
            return false;
        }

        using (handle)
        {
            return handle.Set();
        }
    }
}
