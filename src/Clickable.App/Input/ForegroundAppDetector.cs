using System;
using System.Collections.Generic;
using System.IO;
using Clickable.App.Interop;
using Clickable.Core.Audio;

namespace Clickable.App.Input;

/// <summary>
/// Finds the executable name of the app in the foreground, for the "excluded apps" feature.
/// Called on the dispatch thread (never in the hook callback) and only when exclusions are configured.
/// </summary>
/// <remarks>Only the process name is read — never window titles or contents.</remarks>
internal sealed unsafe class ForegroundAppDetector
{
    private const long CacheLifetimeMs = 30_000;
    private readonly Dictionary<uint, string> _namesByProcessId = new();
    private long _cacheCreatedMs = MonotonicClock.NowMs;

    /// <summary>Lowercase file name such as "notepad.exe", or null if it cannot be determined.</summary>
    public string? GetForegroundExecutableName()
    {
        nint window = NativeMethods.GetForegroundWindow();
        if (window == 0)
        {
            return null;
        }

        NativeMethods.GetWindowThreadProcessId(window, out uint processId);
        if (processId == 0)
        {
            return null;
        }

        // Process ids are reused, so the cache is short-lived.
        long now = MonotonicClock.NowMs;
        if (now - _cacheCreatedMs > CacheLifetimeMs || _namesByProcessId.Count > 64)
        {
            _namesByProcessId.Clear();
            _cacheCreatedMs = now;
        }

        if (!_namesByProcessId.TryGetValue(processId, out string? name))
        {
            name = QueryExecutableName(processId) ?? "";
            _namesByProcessId[processId] = name;
        }

        return name.Length == 0 ? null : name;
    }

    private static string? QueryExecutableName(uint processId)
    {
        nint process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            char* buffer = stackalloc char[1024];
            uint size = 1024;
            return NativeMethods.QueryFullProcessImageName(process, 0, buffer, ref size)
                ? Path.GetFileName(new string(buffer, 0, (int)size)).ToLowerInvariant()
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }
}
