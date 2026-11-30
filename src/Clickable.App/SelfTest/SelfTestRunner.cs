using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using Clickable.App.Audio;
using Clickable.App.Input;
using Clickable.App.Interop;
using Clickable.App.Platform;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;
using Clickable.Core.Settings;

namespace Clickable.App.SelfTest;

/// <summary>
/// Headless checks run by CI on a real Windows machine (<c>Clickable.exe --self-test report.json</c>).
/// They exercise the parts unit tests cannot: the installed sound files, the real keyboard hook, WASAPI
/// output (when the machine has an audio device), and measure latency, CPU and memory.
/// </summary>
/// <remarks>
/// To measure the hook, the test injects F24 key presses with SendInput. F24 exists on almost no physical
/// keyboard and does nothing in applications, so it is harmless. The test never touches the user's settings.
/// </remarks>
internal static unsafe class SelfTestRunner
{
    /// <summary>Soft, Mechanical, Minimal, Typewriter, Bubble, Wood and Retro. Keep in sync with the asset generator.</summary>
    private const int ExpectedBuiltInProfiles = 7;

    private const int InjectedPresses = 100;
    private static readonly JsonSerializerOptions ReportJsonOptions = new() { WriteIndented = true };

    public static int Run(string reportPath)
    {
        var report = new Dictionary<string, object?>
        {
            ["version"] = typeof(SelfTestRunner).Assembly.GetName().Version?.ToString(),
            ["os"] = Environment.OSVersion.VersionString,
            ["processorCount"] = Environment.ProcessorCount,
            ["startedUtc"] = DateTime.UtcNow.ToString("O"),
        };
        var failures = new List<string>();

        IReadOnlyList<LoadedProfile> profiles = CheckProfiles(report, failures);
        CheckSettingsStore(report, failures);
        CheckMixerPerformance(report, profiles);

        using var audio = new AudioEngine();
        CheckAudioOutput(report, audio, profiles);
        CheckKeyboardHook(report, failures, audio);
        MeasureIdleCost(report);

        report["failures"] = failures;
        report["passed"] = failures.Count == 0;
        string json = JsonSerializer.Serialize(report, ReportJsonOptions);
        File.WriteAllText(reportPath, json);
        Console.WriteLine(json);
        return failures.Count == 0 ? 0 : 1;
    }

    private static List<LoadedProfile> CheckProfiles(Dictionary<string, object?> report, List<string> failures)
    {
        var stopwatch = Stopwatch.StartNew();
        IReadOnlyList<SoundProfileInfo> infos = SoundProfileLoader.Discover(AppPaths.BuiltInProfilesDirectory, null);
        var loaded = infos.Select(info => SoundProfileLoader.Load(info)).ToList();
        stopwatch.Stop();

        report["profiles"] = loaded.Select(p => new Dictionary<string, object?>
        {
            ["id"] = p.Info.Id,
            ["warnings"] = p.Warnings,
            ["allSlotsPresent"] = Enum.GetValues<SoundSlot>().All(slot => p.Bank.TrySelect(slot, out _)),
        }).ToList();
        report["profileLoadMs"] = stopwatch.ElapsedMilliseconds;

        if (loaded.Count != ExpectedBuiltInProfiles)
        {
            failures.Add($"Expected {ExpectedBuiltInProfiles} built-in profiles, found {loaded.Count} in {AppPaths.BuiltInProfilesDirectory}.");
        }

        foreach (LoadedProfile profile in loaded.Where(p => p.Warnings.Count > 0))
        {
            failures.Add($"Profile {profile.Info.Id} has warnings: {string.Join("; ", profile.Warnings)}");
        }

        return loaded;
    }

    private static void CheckSettingsStore(Dictionary<string, object?> report, List<string> failures)
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickable-selftest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(directory);
            AppSettings settings = SettingsValidator.Normalize(new AppSettings { MasterVolume = 0.5 });
            store.Save(settings);
            store.Save(settings);
            File.WriteAllText(store.FilePath, "{ corrupted");
            SettingsLoadResult result = store.Load();
            bool recovered = result.Status == SettingsLoadStatus.RecoveredFromBackup && Math.Abs(result.Settings.MasterVolume - 0.5) < 1e-9;
            report["settingsCorruptionRecovery"] = recovered;
            if (!recovered)
            {
                failures.Add("Settings did not recover from a corrupted file on this machine.");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void CheckMixerPerformance(Dictionary<string, object?> report, IReadOnlyList<LoadedProfile> profiles)
    {
        if (profiles.Count == 0)
        {
            return;
        }

        // Render 10 ms buffers with the mixer full of overlapping voices: the worst case during fast typing.
        var mixer = new VoiceMixer(48000, 2);
        float[] buffer = new float[480 * 2];
        const int iterations = 3000;
        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            if (i % 3 == 0 && profiles[0].Bank.TrySelect(SoundSlot.Typing, out SelectedSound sound))
            {
                mixer.TryStart(sound.Clip, sound.Gain, sound.Pitch, sound.Pan, MonotonicClock.NowMs);
            }

            mixer.Read(buffer);
        }

        stopwatch.Stop();
        double microsecondsPerBuffer = stopwatch.Elapsed.TotalMilliseconds * 1000 / iterations;
        report["mixerMicrosecondsPer10msBuffer"] = Math.Round(microsecondsPerBuffer, 2);
        report["mixerCpuPercentOfOneCoreWhileTyping"] = Math.Round(microsecondsPerBuffer / 10_000 * 100, 3);
        report["mixerPeakVoicesBounded"] = mixer.ActiveVoiceCount <= VoiceMixer.MaxVoices + 4;
    }

    private static void CheckAudioOutput(Dictionary<string, object?> report, AudioEngine audio, IReadOnlyList<LoadedProfile> profiles)
    {
        if (profiles.Count > 0)
        {
            audio.SetSoundBank(profiles[0].Bank);
        }

        audio.SetMasterVolume(0.05); // Quiet: this may run on a developer's machine.
        audio.Start();
        var stopwatch = Stopwatch.StartNew();
        while (audio.State == AudioOutputState.Starting && stopwatch.ElapsedMilliseconds < 5000)
        {
            Thread.Sleep(50);
        }

        // Not a failure: CI machines usually have no sound card. The report records what happened.
        report["audioOutput"] = audio.State.ToString();
        report["audioOpenMs"] = stopwatch.ElapsedMilliseconds;
    }

    private static void CheckKeyboardHook(Dictionary<string, object?> report, List<string> failures, AudioEngine audio)
    {
        Channel<KeyboardEvent> channel = Channel.CreateBounded<KeyboardEvent>(new BoundedChannelOptions(64)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
        AppSettings settings = SettingsValidator.Normalize(new AppSettings { PlayInjectedKeys = true });
        using var hook = new KeyboardHook(channel.Writer);
        using var dispatcher = new KeySoundDispatcher(channel.Reader, settings.ToRoutingOptions(), audio);

        var hookLatencies = new List<long>();
        var dispatchLatencies = new List<long>();
        long[] sentAt = new long[InjectedPresses];
        int received = 0;
        object gate = new();
        dispatcher.EventProcessed += (keyEvent, processedMs) =>
        {
            if (keyEvent.VirtualKey != VirtualKeys.F24 || !keyEvent.IsKeyDown)
            {
                return;
            }

            lock (gate)
            {
                if (received < InjectedPresses)
                {
                    hookLatencies.Add(keyEvent.TimestampMs - sentAt[received]);
                    dispatchLatencies.Add(processedMs - keyEvent.TimestampMs);
                }

                received++;
            }
        };

        try
        {
            hook.Start();
            dispatcher.Start();
            report["keyboardHookInstalled"] = true;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            report["keyboardHookInstalled"] = false;
            failures.Add("Keyboard hook could not be installed: " + ex.Message);
            return;
        }

        for (int i = 0; i < InjectedPresses; i++)
        {
            sentAt[i] = MonotonicClock.NowMs;
            Inject(VirtualKeys.F24, keyUp: false);
            Inject(VirtualKeys.F24, keyUp: true);
            Thread.Sleep(15); // ~60 keys per second, faster than any human typist.
        }

        Thread.Sleep(500);
        MixerStatistics? mixerStats = audio.CurrentMixer?.Statistics;
        lock (gate)
        {
            report["injectedKeyPresses"] = InjectedPresses;
            report["keyPressesSeenByHook"] = received;
            report["hookLatencyMs"] = Summarize(hookLatencies);
            report["dispatchLatencyMs"] = Summarize(dispatchLatencies);
        }

        report["soundsStarted"] = mixerStats?.Started;
        report["soundsDroppedAsStale"] = mixerStats?.DroppedStale;
        if (received == 0)
        {
            // Some CI desktops do not deliver synthetic input to hooks; this is reported, not failed.
            report["hookNote"] = "No injected key presses reached the hook on this machine (non-interactive desktop?).";
        }
    }

    private static void MeasureIdleCost(Dictionary<string, object?> report)
    {
        using Process process = Process.GetCurrentProcess();
        TimeSpan cpuBefore = process.TotalProcessorTime;
        var wall = Stopwatch.StartNew();
        Thread.Sleep(5000);
        process.Refresh();
        double cpuPercent = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds / wall.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
        report["idleCpuPercentAllCores"] = Math.Round(cpuPercent, 3);
        report["workingSetMB"] = Math.Round(process.WorkingSet64 / 1024.0 / 1024.0, 1);
        report["privateMemoryMB"] = Math.Round(process.PrivateMemorySize64 / 1024.0 / 1024.0, 1);
        report["managedHeapMB"] = Math.Round(GC.GetTotalMemory(forceFullCollection: true) / 1024.0 / 1024.0, 1);
    }

    private static void Inject(int virtualKey, bool keyUp)
    {
        var input = new NativeMethods.KeyboardInput
        {
            Type = NativeMethods.INPUT_KEYBOARD,
            VirtualKey = (ushort)virtualKey,
            Flags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0,
        };
        NativeMethods.SendInput(1, &input, sizeof(NativeMethods.KeyboardInput));
    }

    private static Dictionary<string, object?> Summarize(List<long> values)
    {
        if (values.Count == 0)
        {
            return new Dictionary<string, object?> { ["count"] = 0 };
        }

        List<long> sorted = values.Order().ToList();
        return new Dictionary<string, object?>
        {
            ["count"] = sorted.Count,
            ["median"] = sorted[sorted.Count / 2],
            ["p95"] = sorted[(int)Math.Min(sorted.Count - 1, Math.Ceiling(sorted.Count * 0.95) - 1)],
            ["max"] = sorted[^1],
        };
    }
}
