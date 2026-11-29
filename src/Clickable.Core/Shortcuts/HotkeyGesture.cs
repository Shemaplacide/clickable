using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Clickable.Core.Keyboard;

namespace Clickable.Core.Shortcuts;

/// <summary>Modifier flags with the same values as the Win32 <c>RegisterHotKey</c> MOD_* constants.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Ctrl = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>A global keyboard shortcut such as Ctrl+Alt+Shift+K.</summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, int VirtualKey)
{
    private static readonly Dictionary<int, string> KeyNames = BuildKeyNames();
    private static readonly Dictionary<string, int> KeysByName =
        KeyNames.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Combinations Windows reserves for itself or that would be unsafe to capture.</summary>
    private static readonly HashSet<(HotkeyModifiers, int)> Reserved = new()
    {
        (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, VirtualKeys.Delete),
        (HotkeyModifiers.Win, 'L'),
        (HotkeyModifiers.Win, 'D'),
        (HotkeyModifiers.Win, 'E'),
        (HotkeyModifiers.Win, 'R'),
        (HotkeyModifiers.Win, 'I'),
        (HotkeyModifiers.Win, 'X'),
        (HotkeyModifiers.Win, 'V'),
        (HotkeyModifiers.Win, VirtualKeys.Tab),
        (HotkeyModifiers.Alt, VirtualKeys.Tab),
        (HotkeyModifiers.Alt, 0x73), // Alt+F4
        (HotkeyModifiers.Ctrl, VirtualKeys.Escape),
        (HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, VirtualKeys.Escape),
    };

    public static HotkeyGesture Default { get; } = Parse(Settings.AppSettings.DefaultPauseShortcut);

    /// <summary>Parses text like "Ctrl+Alt+K". Returns an error message, or null on success.</summary>
    public static string? TryParse(string text, out HotkeyGesture? gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Enter a shortcut.";
        }

        HotkeyModifiers modifiers = HotkeyModifiers.None;
        int? key = null;
        foreach (string rawPart in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (rawPart.ToUpperInvariant())
            {
                case "CTRL" or "CONTROL":
                    modifiers |= HotkeyModifiers.Ctrl;
                    break;
                case "ALT":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "SHIFT":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "WIN" or "WINDOWS":
                    modifiers |= HotkeyModifiers.Win;
                    break;
                default:
                    if (key is not null || !KeysByName.TryGetValue(rawPart, out int vk))
                    {
                        return $"'{rawPart}' is not a supported key.";
                    }

                    key = vk;
                    break;
            }
        }

        if (key is not int virtualKey)
        {
            return "Add a key after the modifiers, for example Ctrl+Alt+K.";
        }

        var candidate = new HotkeyGesture(modifiers, virtualKey);
        string? problem = candidate.Validate();
        if (problem is null)
        {
            gesture = candidate;
        }

        return problem;
    }

    public static HotkeyGesture Parse(string text) =>
        TryParse(text, out HotkeyGesture? gesture) is string error ? throw new FormatException(error) : gesture!;

    /// <summary>Creates a gesture from a key press captured in the shortcut box.</summary>
    public static string? TryCreate(HotkeyModifiers modifiers, int virtualKey, out HotkeyGesture? gesture)
    {
        gesture = null;
        if (!KeyNames.ContainsKey(virtualKey))
        {
            return "That key cannot be used in a shortcut.";
        }

        var candidate = new HotkeyGesture(modifiers, virtualKey);
        string? problem = candidate.Validate();
        if (problem is null)
        {
            gesture = candidate;
        }

        return problem;
    }

    /// <summary>Whether <paramref name="virtualKey"/> may be the main key of a shortcut.</summary>
    public static bool IsSupportedKey(int virtualKey) => KeyNames.ContainsKey(virtualKey);

    /// <summary>Returns a reason the gesture is unsuitable, or null if it can be registered.</summary>
    public string? Validate()
    {
        if (!KeyNames.ContainsKey(VirtualKey))
        {
            return "That key cannot be used in a shortcut.";
        }

        if ((Modifiers & (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Win)) == 0)
        {
            return "Include Ctrl, Alt or Windows so the shortcut does not interfere with normal typing.";
        }

        if (Reserved.Contains((Modifiers, VirtualKey)))
        {
            return "Windows reserves that combination. Choose another.";
        }

        return null;
    }

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(KeyNames.TryGetValue(VirtualKey, out string? name) ? name : "?");
        return string.Join("+", parts);
    }

    private static Dictionary<int, string> BuildKeyNames()
    {
        var names = new Dictionary<int, string>();
        for (char c = 'A'; c <= 'Z'; c++)
        {
            names[c] = c.ToString();
        }

        for (char c = '0'; c <= '9'; c++)
        {
            names[c] = c.ToString();
        }

        for (int i = 1; i <= 24; i++)
        {
            names[VirtualKeys.F1 + i - 1] = "F" + i.ToString(CultureInfo.InvariantCulture);
        }

        names[VirtualKeys.Space] = "Space";
        names[VirtualKeys.Insert] = "Insert";
        names[VirtualKeys.Delete] = "Delete";
        names[VirtualKeys.Home] = "Home";
        names[VirtualKeys.End] = "End";
        names[VirtualKeys.PageUp] = "PageUp";
        names[VirtualKeys.PageDown] = "PageDown";
        names[VirtualKeys.Pause] = "Pause";
        names[VirtualKeys.Up] = "Up";
        names[VirtualKeys.Down] = "Down";
        names[VirtualKeys.Left] = "Left";
        names[VirtualKeys.Right] = "Right";
        names[VirtualKeys.Tab] = "Tab";
        names[VirtualKeys.Escape] = "Esc";
        return names;
    }
}
