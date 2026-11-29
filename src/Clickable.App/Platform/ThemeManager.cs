using System;
using System.Windows;
using System.Windows.Interop;
using Clickable.App.Interop;
using Clickable.Core.Settings;
using Microsoft.Win32;

namespace Clickable.App.Platform;

/// <summary>
/// Applies light, dark or system theme. Standard controls use WPF's built-in Windows 11 (Fluent) theme via
/// <see cref="Application.ThemeMode"/>; Clickable's own colours (cards, highlights) come from
/// Themes/Palette.Light.xaml or Palette.Dark.xaml, swapped to match.
/// </summary>
internal sealed class ThemeManager : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly Application _application;
    private ThemePreference _preference = ThemePreference.System;

    public ThemeManager(Application application)
    {
        _application = application;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public bool IsDark { get; private set; }

    public event Action? ThemeChanged;

    public void Apply(ThemePreference preference)
    {
        _preference = preference;
        bool highContrast = SystemParameters.HighContrast;
        IsDark = preference switch
        {
            ThemePreference.Dark => true,
            ThemePreference.Light => false,
            _ => SystemUsesDarkTheme(),
        };

        // With a Windows contrast theme active, the user's chosen system colours always win.
        _application.ThemeMode = highContrast ? ThemeMode.System : IsDark ? ThemeMode.Dark : ThemeMode.Light;
        string palette = highContrast ? "Palette.HighContrast.xaml" : IsDark ? "Palette.Dark.xaml" : "Palette.Light.xaml";
        ReplacePalette(new ResourceDictionary { Source = new Uri("Themes/" + palette, UriKind.Relative) });

        foreach (Window window in _application.Windows)
        {
            ApplyTitleBar(window);
        }

        ThemeChanged?.Invoke();
    }

    /// <summary>Dark title bar to match a dark window (Windows 10 20H1+ / Windows 11).</summary>
    public void ApplyTitleBar(Window window)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        if (handle != 0)
        {
            int value = IsDark ? 1 : 0;
            NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
        }
    }

    public void Dispose() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

    /// <summary>
    /// Swaps our palette dictionary in place. It is found by name rather than position because setting
    /// <see cref="Application.ThemeMode"/> adds WPF's own Fluent dictionaries to the same collection.
    /// </summary>
    private void ReplacePalette(ResourceDictionary palette)
    {
        var dictionaries = _application.Resources.MergedDictionaries;
        for (int i = 0; i < dictionaries.Count; i++)
        {
            if (dictionaries[i].Source?.OriginalString.Contains("Themes/Palette.", StringComparison.Ordinal) == true)
            {
                dictionaries[i] = palette;
                return;
            }
        }

        dictionaries.Add(palette);
    }

    private static bool SystemUsesDarkTheme()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        // Contrast themes and the Windows app mode both arrive as General/Color/Accessibility changes.
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.Accessibility)
        {
            _application.Dispatcher.BeginInvoke(() => Apply(_preference));
        }
    }
}
