using System;
using Microsoft.Win32;

namespace Clickable.App.Platform;

/// <summary>
/// Manages "Start with Windows" through the per-user Run key
/// (HKCU\Software\Microsoft\Windows\CurrentVersion\Run). No administrator rights are needed, and the
/// entry appears in Task Manager's Startup apps page where the user can also turn it off.
/// </summary>
internal static class StartupRegistration
{
    public const string ValueName = "Clickable";
    public const string AutostartArgument = "--autostart";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static string Command => $"\"{AppPaths.ExecutablePath}\" {AutostartArgument}";

    public static bool IsRegistered()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string;
    }

    /// <summary>
    /// True when the user disabled Clickable in Task Manager → Startup apps. Windows then ignores the Run
    /// entry, so the settings window explains why "Start with Windows" has no effect.
    /// </summary>
    public static bool IsDisabledInTaskManager()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath);
        // The first byte is even (02) when enabled and odd (03) when disabled.
        return key?.GetValue(ValueName) is byte[] { Length: > 0 } data && (data[0] & 1) == 1;
    }

    /// <summary>Creates, refreshes or removes the Run entry so that it matches <paramref name="enabled"/>.</summary>
    public static void Apply(bool enabled)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                // Rewritten every start so the entry follows the app if it is moved or reinstalled elsewhere.
                if (key.GetValue(ValueName) as string != Command)
                {
                    key.SetValue(ValueName, Command, RegistryValueKind.String);
                }
            }
            else if (key.GetValue(ValueName) is not null)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            DiagnosticLog.Warn($"Could not update the startup entry: {ex.Message}");
        }
    }
}
