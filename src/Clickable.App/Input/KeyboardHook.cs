using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Channels;
using Clickable.App.Interop;
using Clickable.App.Platform;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;

namespace Clickable.App.Input;

/// <summary>
/// Observes keyboard input system-wide with a low-level keyboard hook (WH_KEYBOARD_LL).
/// </summary>
/// <remarks>
/// <para><b>Observe only.</b> The callback always passes the event on with <c>CallNextHookEx</c> and never
/// blocks, changes or injects input. It records the virtual-key code and a few flags — never characters or
/// the window that received them — and forwards them to a bounded channel.</para>
/// <para><b>Fast callback.</b> Windows silently removes hooks that take longer than the LowLevelHooksTimeout
/// (about 300 ms–1 s). The callback therefore does almost nothing: it copies a few integers and writes to a
/// lock-free-ish bounded channel. Sound selection and audio work happen on other threads.</para>
/// <para><b>Dedicated thread.</b> Low-level hooks are called on the thread that installed them, and that thread
/// must pump messages. Using our own thread (rather than the UI thread) means a busy settings window can
/// never delay keystrokes for the whole system.</para>
/// <para><b>Limits.</b> Windows does not deliver events to this hook while an elevated (administrator) window
/// has focus, on secure screens (sign-in, lock screen, Ctrl+Alt+Del, UAC prompts), or for keys handled entirely
/// by keyboard firmware (most Fn combinations).</para>
/// </remarks>
internal sealed unsafe class KeyboardHook : IDisposable
{
    // The native callback is static (UnmanagedCallersOnly), so the active hook's channel lives here.
    private static ChannelWriter<KeyboardEvent>? s_writer;

    private readonly ChannelWriter<KeyboardEvent> _writer;
    private readonly ManualResetEventSlim _started = new();
    private Thread? _thread;
    private uint _threadId;
    private int _startError;

    public KeyboardHook(ChannelWriter<KeyboardEvent> writer)
    {
        _writer = writer;
    }

    public bool IsRunning => _thread is { IsAlive: true } && _startError == 0;

    /// <summary>Installs the hook on a new thread. Throws <see cref="Win32Exception"/> if Windows refuses.</summary>
    public void Start()
    {
        if (_thread is not null)
        {
            throw new InvalidOperationException("The keyboard hook is already running.");
        }

        s_writer = _writer;
        _thread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "Clickable keyboard hook",
            Priority = ThreadPriority.AboveNormal,
        };
        _thread.Start();
        _started.Wait();
        if (_startError != 0)
        {
            _thread.Join();
            _thread = null;
            throw new Win32Exception(_startError, "Could not install the keyboard hook.");
        }

        DiagnosticLog.Info("Keyboard hook installed.");
    }

    public void Dispose()
    {
        if (_thread is not null)
        {
            NativeMethods.PostThreadMessage(_threadId, NativeMethods.WM_QUIT, 0, 0);
            if (!_thread.Join(TimeSpan.FromSeconds(2)))
            {
                DiagnosticLog.Warn("Keyboard hook thread did not stop in time.");
            }

            _thread = null;
            DiagnosticLog.Info("Keyboard hook removed.");
        }

        s_writer = null;
        _started.Dispose();
    }

    private void RunMessageLoop()
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        nint hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL, &OnKeyboardEvent, NativeMethods.GetModuleHandle(null), 0);
        if (hook == 0)
        {
            _startError = Marshal.GetLastPInvokeError();
            _started.Set();
            return;
        }

        _started.Set();
        try
        {
            // GetMessage returns 0 for WM_QUIT (sent by Dispose) and -1 on error.
            while (NativeMethods.GetMessage(out _, 0, 0, 0) > 0)
            {
            }
        }
        finally
        {
            NativeMethods.UnhookWindowsHookEx(hook);
        }
    }

    [UnmanagedCallersOnly]
    private static nint OnKeyboardEvent(int code, nint message, nint data)
    {
        // An exception must never escape into Windows: catch everything and always continue the chain.
        try
        {
            ChannelWriter<KeyboardEvent>? writer = s_writer;
            if (code == NativeMethods.HC_ACTION && writer is not null)
            {
                var info = (NativeMethods.KeyboardHookData*)data;
                int virtualKey = (int)info->VirtualKey;
                bool isDown = message is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;

                // Caps Lock state is only read for the Caps Lock key, to keep the callback minimal.
                bool capsOn = virtualKey == NativeMethods.VK_CAPITAL
                    && (NativeMethods.GetKeyState(NativeMethods.VK_CAPITAL) & 1) != 0;

                writer.TryWrite(new KeyboardEvent(
                    virtualKey,
                    (int)info->ScanCode, // AltGr's synthetic Left Ctrl arrives with scan code 0x21D
                    isDown,
                    (info->Flags & NativeMethods.LLKHF_INJECTED) != 0,
                    capsOn,
                    MonotonicClock.NowMs));
            }
        }
#pragma warning disable CA1031 // Swallowing is required at a native callback boundary.
        catch
        {
        }
#pragma warning restore CA1031

        return NativeMethods.CallNextHookEx(0, code, message, data);
    }
}
