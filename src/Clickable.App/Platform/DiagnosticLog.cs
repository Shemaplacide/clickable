using System;
using System.Globalization;
using System.IO;

namespace Clickable.App.Platform;

/// <summary>
/// A small local log for troubleshooting (audio device changes, hook start/stop, settings recovery).
/// </summary>
/// <remarks>
/// Privacy rule: never pass key codes, characters, window titles or anything a user typed to this class.
/// The log lives in %LOCALAPPDATA%\Clickable\logs, is capped at about 512 KB, and is never uploaded.
/// </remarks>
internal static class DiagnosticLog
{
    private const long MaxBytes = 256 * 1024;
    private static readonly object Gate = new();
    private static string? s_path;

    public static string? FilePath => s_path;

    public static void Initialize(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            s_path = Path.Combine(directory, "clickable.log");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            s_path = null; // Logging is best-effort; the app works without it.
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}: {exception.GetType().Name}: {exception.Message}");

    private static void Write(string level, string message)
    {
        string? path = s_path;
        if (path is null)
        {
            return;
        }

        string line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
        lock (Gate)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    File.Move(path, path + ".1", overwrite: true);
                }

                File.AppendAllText(path, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ignore: another instance may hold the file briefly, or the disk is full.
            }
        }
    }
}
