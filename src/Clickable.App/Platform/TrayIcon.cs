using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Clickable.Core.Profiles;
using Forms = System.Windows.Forms;

namespace Clickable.App.Platform;

/// <summary>
/// The notification-area (system tray) icon and its menu: pause/resume, open settings, profile, exit.
/// </summary>
/// <remarks>
/// Uses Windows Forms' NotifyIcon, the standard implementation shipped with .NET; WPF has no equivalent.
/// It runs on the WPF UI thread, which pumps the Win32 messages NotifyIcon relies on.
/// </remarks>
internal sealed partial class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _toggleItem;
    private readonly Forms.ToolStripMenuItem _profileMenu;
    private readonly Icon _activeIcon;
    private readonly Icon _pausedIcon;

    public TrayIcon()
    {
        _activeIcon = LoadAppIcon();
        _pausedIcon = CreatePausedIcon(_activeIcon);

        _toggleItem = new Forms.ToolStripMenuItem("Pause keyboard sounds", null, (_, _) => ToggleRequested?.Invoke());
        _profileMenu = new Forms.ToolStripMenuItem("Sound profile");
        var openItem = new Forms.ToolStripMenuItem("Open Clickable settings", null, (_, _) => OpenRequested?.Invoke())
        {
            Font = new Font(Forms.Control.DefaultFont, System.Drawing.FontStyle.Bold), // default action
        };
        var exitItem = new Forms.ToolStripMenuItem("Exit Clickable", null, (_, _) => ExitRequested?.Invoke());

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.AddRange(new Forms.ToolStripItem[] { openItem, _toggleItem, _profileMenu, new Forms.ToolStripSeparator(), exitItem });

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _activeIcon,
            Text = "Clickable",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke();
            }
        };
    }

    public event Action? ToggleRequested;

    public event Action? OpenRequested;

    public event Action? ExitRequested;

    public event Action<string>? ProfileSelected;

    /// <summary>Updates the icon, tooltip and menu to show whether sounds are on.</summary>
    public void ShowEnabledState(bool enabled)
    {
        _notifyIcon.Icon = enabled ? _activeIcon : _pausedIcon;
        _notifyIcon.Text = enabled ? "Clickable: keyboard sounds on" : "Clickable: keyboard sounds paused";
        _toggleItem.Text = enabled ? "Pause keyboard sounds" : "Resume keyboard sounds";
    }

    public void ShowProfiles(IReadOnlyList<SoundProfileInfo> profiles, string activeId)
    {
        _profileMenu.DropDownItems.Clear();
        foreach (SoundProfileInfo profile in profiles)
        {
            string id = profile.Id;
            var item = new Forms.ToolStripMenuItem(profile.Name, null, (_, _) => ProfileSelected?.Invoke(id))
            {
                Checked = id == activeId,
            };
            _profileMenu.DropDownItems.Add(item);
        }
    }

    /// <summary>Shows a Windows notification (e.g. the first time the window is closed to the tray).</summary>
    public void ShowNotification(string title, string text) =>
        _notifyIcon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);

    public void Dispose()
    {
        // Hiding first removes the icon from the notification area immediately instead of on mouse-over.
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _activeIcon.Dispose();
        _pausedIcon.Dispose();
    }

    private static Icon LoadAppIcon()
    {
        var uri = new Uri("pack://application:,,,/Assets/Clickable.ico");
        using Stream stream = Application.GetResourceStream(uri).Stream;
        // Ask for the small-icon size Windows uses in the notification area at the current DPI.
        return new Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    /// <summary>A faded, desaturated copy of the icon, so "paused" is visible at a glance.</summary>
    private static Icon CreatePausedIcon(Icon source)
    {
        using Bitmap original = source.ToBitmap();
        using var faded = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(faded))
        {
            var matrix = new ColorMatrix(new[]
            {
                new[] { 0.3f, 0.3f, 0.3f, 0, 0 },
                new[] { 0.59f, 0.59f, 0.59f, 0, 0 },
                new[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                new[] { 0f, 0, 0, 0.55f, 0 },
                new[] { 0f, 0, 0, 0, 1 },
            });
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(matrix);
            graphics.DrawImage(original, new Rectangle(0, 0, original.Width, original.Height), 0, 0, original.Width, original.Height, GraphicsUnit.Pixel, attributes);
        }

        nint handle = faded.GetHicon();
        try
        {
            // Clone so the icon owns its own handle and the temporary GDI handle can be released.
            using Icon temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint handle);
}
