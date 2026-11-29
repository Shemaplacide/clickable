using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Clickable.Core.Settings;

/// <summary>How <see cref="SettingsStore.Load"/> obtained the settings.</summary>
public enum SettingsLoadStatus
{
    /// <summary>settings.json was read normally.</summary>
    Loaded,
    /// <summary>No settings existed (first run); defaults were used.</summary>
    FirstRun,
    /// <summary>settings.json was damaged; the previous good copy was used.</summary>
    RecoveredFromBackup,
    /// <summary>settings.json and its backup were damaged; defaults were used.</summary>
    ResetToDefaults,
}

public sealed record SettingsLoadResult(AppSettings Settings, SettingsLoadStatus Status, string? PreservedCorruptFile);

/// <summary>
/// Reads and writes <see cref="AppSettings"/> safely.
/// </summary>
/// <remarks>
/// <para><b>Atomic writes.</b> New settings go to a temporary file which is flushed to disk and then swapped in
/// with <see cref="File.Replace(string, string, string?)"/>. A crash or power cut mid-save leaves either the old
/// or the new file, never a half-written one. The replaced file is kept as <c>settings.json.bak</c>.</para>
/// <para><b>Corruption.</b> An unreadable file is renamed (never deleted) so it can be inspected, and the backup
/// or defaults are used instead.</para>
/// <para><b>Upgrades.</b> Unknown properties are ignored and missing ones take defaults, so older and newer
/// versions of Clickable can read each other's files. A file from a newer version is backed up before it is
/// overwritten.</para>
/// </remarks>
public sealed class SettingsStore
{
    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = null,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new TolerantEnumConverterFactory() },
    };

    private readonly object _writeGate = new();

    public SettingsStore(string directory)
    {
        Directory = directory;
    }

    /// <summary>The folder that holds settings.json (normally %APPDATA%\Clickable).</summary>
    public string Directory { get; }

    public string FilePath => Path.Combine(Directory, FileName);

    private string BackupPath => FilePath + ".bak";

    private string TempPath => FilePath + ".tmp";

    public SettingsLoadResult Load()
    {
        if (!File.Exists(FilePath) && !File.Exists(BackupPath))
        {
            return new SettingsLoadResult(SettingsValidator.Normalize(new AppSettings()), SettingsLoadStatus.FirstRun, null);
        }

        if (TryRead(FilePath, out AppSettings? settings))
        {
            return new SettingsLoadResult(settings, SettingsLoadStatus.Loaded, null);
        }

        string? preserved = PreserveCorruptFile();
        if (TryRead(BackupPath, out AppSettings? backup))
        {
            return new SettingsLoadResult(backup, SettingsLoadStatus.RecoveredFromBackup, preserved);
        }

        return new SettingsLoadResult(SettingsValidator.Normalize(new AppSettings()), SettingsLoadStatus.ResetToDefaults, preserved);
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_writeGate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            PreserveFileFromNewerVersion();

            settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(settings, JsonOptions);
            using (var stream = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(json);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(FilePath))
            {
                File.Replace(TempPath, FilePath, BackupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(TempPath, FilePath);
            }
        }
    }

    /// <summary>Deletes settings and backups (used by the uninstaller's "remove settings" choice and tests).</summary>
    public void DeleteAll()
    {
        foreach (string path in new[] { FilePath, BackupPath, TempPath })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    internal static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, JsonOptions);

    private static bool TryRead(string path, out AppSettings settings)
    {
        settings = null!;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
            {
                return false;
            }

            AppSettings? parsed = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path, Encoding.UTF8), JsonOptions);
            if (parsed is null)
            {
                return false;
            }

            settings = SettingsValidator.Normalize(Migrate(parsed));
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Upgrades older schema versions. Version 1 is the first release, so there is nothing to do yet.</summary>
    private static AppSettings Migrate(AppSettings settings) => settings;

    private string? PreserveCorruptFile()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string target = Path.Combine(Directory, $"settings.corrupt-{stamp}.json");
        try
        {
            File.Move(FilePath, target, overwrite: true);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void PreserveFileFromNewerVersion()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return;
            }

            int? version = JsonNode.Parse(File.ReadAllText(FilePath))?["schemaVersion"]?.GetValue<int>();
            if (version > AppSettings.CurrentSchemaVersion)
            {
                File.Copy(FilePath, Path.Combine(Directory, $"settings.v{version}.json"), overwrite: true);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            // Unreadable files are handled by Load; nothing to preserve here.
        }
    }
}
