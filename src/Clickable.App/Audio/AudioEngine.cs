using System;
using System.Collections.Concurrent;
using System.Threading;
using Clickable.App.Platform;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Clickable.App.Audio;

/// <summary>Whether sound can currently be played.</summary>
internal enum AudioOutputState
{
    Starting,
    Ready,
    NoDevice,
}

/// <summary>
/// Owns the Windows audio output (WASAPI shared mode via NAudio) and the <see cref="VoiceMixer"/>.
/// </summary>
/// <remarks>
/// <para><b>Threads.</b> All WASAPI objects are created, started, paused and disposed on one dedicated
/// multithreaded-apartment thread (the "audio control" thread), because Core Audio COM objects should not be
/// shared casually between apartments. <see cref="Play"/> is called from the key-dispatch thread and only
/// queues a voice in the mixer; the device's own real-time thread then pulls audio from the mixer.</para>
/// <para><b>Default device.</b> The stream uses Windows' automatic stream routing, so when headphones are
/// plugged in or the default output changes, Windows moves our stream to the new device itself. If the stream
/// fails anyway (device removed with no replacement, driver reset, sleep), we rebuild it with back-off and when
/// Windows reports a new device.</para>
/// <para><b>Idle.</b> An open audio stream can stop Windows from sleeping, so the stream is paused after
/// <see cref="IdlePauseAfterMs"/> without sounds and resumed on the next key press (a few milliseconds).</para>
/// <para><b>Volume.</b> Only our own samples are scaled. Windows' system or device volume is never touched,
/// and a muted device simply stays muted.</para>
/// </remarks>
internal sealed class AudioEngine : IDisposable
{
    public const long IdlePauseAfterMs = 30_000;
    private const int RequestedLatencyMs = 30;

    private readonly BlockingCollection<Action> _work = new();
    private readonly Thread _controlThread;
    private readonly Timer _idleTimer;
    private volatile VoiceMixer? _mixer;
    private volatile SoundBank? _bank;
    private volatile AudioOutputState _state = AudioOutputState.Starting;
    private volatile bool _streamRunning;
    private float _masterVolume = 0.35f;
    private long _lastSoundMs;
    private int _resumeQueued;
    private int _consecutiveFailures;
    private bool _disposed;

    // Owned by the control thread.
    private WasapiPlayer? _player;
    private MMDeviceEnumerator? _deviceEnumerator;
    private MMDeviceNotificationClient? _deviceNotifications;
    private Timer? _retryTimer;

    public AudioEngine()
    {
        _controlThread = new Thread(ProcessWork) { IsBackground = true, Name = "Clickable audio control" };
        _controlThread.SetApartmentState(ApartmentState.MTA);
        _controlThread.Start();
        _idleTimer = new Timer(_ => Post(PauseIfIdle), null, 2000, 2000);
    }

    /// <summary>Raised on the audio control thread when output becomes available or unavailable.</summary>
    public event Action<AudioOutputState>? StateChanged;

    public AudioOutputState State => _state;

    /// <summary>The mixer currently in use (null while no device is open). For diagnostics and self-test.</summary>
    public VoiceMixer? CurrentMixer => _mixer;

    /// <summary>Opens the output device and starts listening for device changes.</summary>
    public void Start() => Post(() =>
    {
        TrySubscribeToDeviceChanges();
        OpenOutput();
    });

    /// <summary>Replaces the active sound profile. The old clips may still finish playing.</summary>
    public void SetSoundBank(SoundBank bank) => _bank = bank;

    /// <summary>Master volume 0–1 (applied by the mixer, never to Windows' own volume).</summary>
    public void SetMasterVolume(double volume)
    {
        _masterVolume = (float)Math.Clamp(volume, 0, 1);
        if (_mixer is VoiceMixer mixer)
        {
            mixer.MasterGain = _masterVolume;
        }
    }

    /// <summary>Queues a key sound. Called on the key-dispatch thread; returns immediately.</summary>
    public void Play(in SoundRequest request)
    {
        VoiceMixer? mixer = _mixer;
        SoundBank? bank = _bank;
        if (mixer is null || bank is null || !bank.TrySelect(request.Slot, out SelectedSound sound))
        {
            return;
        }

        mixer.TryStart(sound.Clip, request.Gain * sound.Gain, sound.Pitch, sound.Pan, request.EventTimestampMs);
        Volatile.Write(ref _lastSoundMs, MonotonicClock.NowMs);
        EnsurePlaying();
    }

    /// <summary>Plays the sound for <paramref name="category"/> at <paramref name="volume"/> (settings preview).</summary>
    public void Preview(KeyCategory category, double volume)
    {
        SoundSlot slot = SoundSlots.PreviewSlotOf(category);
        Play(new SoundRequest(slot, category, (float)volume, MonotonicClock.NowMs));
    }

    /// <summary>Silences everything immediately (pause, exit).</summary>
    public void StopAllSounds() => _mixer?.StopAll();

    /// <summary>Closes and reopens the output, e.g. after the PC wakes from sleep.</summary>
    public void Reopen() => Post(() =>
    {
        CloseOutput();
        OpenOutput();
    });

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _idleTimer.Dispose();
        StopAllSounds();
        Post(() =>
        {
            _retryTimer?.Dispose();
            CloseOutput();
            _deviceNotifications?.Dispose();
            _deviceEnumerator?.Dispose();
        });
        _work.CompleteAdding();
        if (!_controlThread.Join(TimeSpan.FromSeconds(3)))
        {
            DiagnosticLog.Warn("Audio control thread did not stop in time.");
        }

        _work.Dispose();
    }

    private void Post(Action action)
    {
        try
        {
            _work.Add(action);
        }
        catch (InvalidOperationException)
        {
            // Already shutting down.
        }
    }

    private void ProcessWork()
    {
        foreach (Action action in _work.GetConsumingEnumerable())
        {
            try
            {
                action();
            }
#pragma warning disable CA1031 // Audio faults are logged and recovered from; they must not crash the app.
            catch (Exception ex)
            {
                DiagnosticLog.Error("Audio control task failed", ex);
            }
#pragma warning restore CA1031
        }
    }

    private void EnsurePlaying()
    {
        if (_streamRunning || Interlocked.Exchange(ref _resumeQueued, 1) == 1)
        {
            return;
        }

        Post(() =>
        {
            Interlocked.Exchange(ref _resumeQueued, 0);
            if (_player is WasapiPlayer player && !_streamRunning)
            {
                player.Play();
                _streamRunning = true;
            }
        });
    }

    private void PauseIfIdle()
    {
        if (_player is WasapiPlayer player && _streamRunning
            && MonotonicClock.NowMs - Volatile.Read(ref _lastSoundMs) > IdlePauseAfterMs)
        {
            player.Pause();
            _streamRunning = false;
        }
    }

    private void OpenOutput()
    {
        if (_player is not null || _disposed)
        {
            return;
        }

        try
        {
            WasapiPlayer player = new WasapiPlayerBuilder()
                .WithDefaultDeviceStreamRouting()
                .WithSharedMode()
                .WithEventSync()
                .WithLatency(RequestedLatencyMs)
                .WithCategory(AudioStreamCategory.SoundEffects)
                .BuildAsync()
                .GetAwaiter()
                .GetResult();

            (int sampleRate, int channels) = ChooseFormat(player);
            var mixer = new VoiceMixer(sampleRate, channels) { MasterGain = _masterVolume };
            player.Init(new MixerWaveProvider(mixer));
            player.PlaybackStopped += OnPlaybackStopped;

            _player = player;
            _mixer = mixer;
            Volatile.Write(ref _consecutiveFailures, 0);
            SetState(AudioOutputState.Ready);
            DiagnosticLog.Info($"Audio output opened: {sampleRate} Hz, {channels} channel(s), latency {player.LatencyMilliseconds} ms.");
        }
#pragma warning disable CA1031 // Any failure means "no usable device right now"; we retry later.
        catch (Exception ex)
        {
            DiagnosticLog.Warn($"No audio output available: {ex.GetType().Name}: {ex.Message}");
            CloseOutput();
            SetState(AudioOutputState.NoDevice);
            ScheduleRetry();
        }
#pragma warning restore CA1031
    }

    private static (int SampleRate, int Channels) ChooseFormat(WasapiPlayer player)
    {
        try
        {
            WaveFormat mix = player.DeviceMixFormat;
            // Key sounds are at most stereo; the Windows audio engine up-mixes to surround layouts itself.
            return (mix.SampleRate, Math.Clamp(mix.Channels, 1, 2));
        }
#pragma warning disable CA1031 // Falling back to the most common format is always acceptable.
        catch (Exception)
        {
            return (48000, 2);
        }
#pragma warning restore CA1031
    }

    private void CloseOutput()
    {
        VoiceMixer? mixer = _mixer;
        _mixer = null;
        _streamRunning = false;
        mixer?.StopAll();
        if (_player is WasapiPlayer player)
        {
            _player = null;
            player.PlaybackStopped -= OnPlaybackStopped;
            try
            {
                player.Dispose();
            }
#pragma warning disable CA1031 // A removed device can fail during disposal; nothing else to do.
            catch (Exception ex)
            {
                DiagnosticLog.Warn($"Audio output disposal failed: {ex.Message}");
            }
#pragma warning restore CA1031
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is null)
        {
            return; // Normal stop (we never stop on purpose except when closing).
        }

        DiagnosticLog.Warn($"Audio stream stopped: {e.Exception.Message}");
        Post(() =>
        {
            CloseOutput();
            SetState(AudioOutputState.NoDevice);
            ScheduleRetry();
        });
    }

    /// <summary>Retries with back-off: 1 s, 2 s, 4 s … up to 30 s.</summary>
    private void ScheduleRetry()
    {
        int failures = Interlocked.Increment(ref _consecutiveFailures);
        int delayMs = (int)Math.Min(30_000, 1000 * Math.Pow(2, Math.Min(failures - 1, 5)));
        _retryTimer?.Dispose();
        _retryTimer = new Timer(_ => Post(() =>
        {
            _retryTimer?.Dispose();
            _retryTimer = null;
            OpenOutput();
        }), null, delayMs, Timeout.Infinite);
    }

    private void TrySubscribeToDeviceChanges()
    {
        try
        {
            _deviceEnumerator = new MMDeviceEnumerator();
            // Events arrive on a Windows audio thread; we only post work and return immediately.
            _deviceNotifications = _deviceEnumerator.CreateNotificationClient(useSynchronizationContext: false);
            _deviceNotifications.DeviceAdded += (_, _) => OnDeviceTopologyChanged();
            _deviceNotifications.DeviceStateChanged += (_, _) => OnDeviceTopologyChanged();
            _deviceNotifications.DefaultDeviceChanged += (_, args) =>
            {
                if (args.Flow == DataFlow.Render)
                {
                    OnDeviceTopologyChanged();
                }
            };
        }
#pragma warning disable CA1031 // Notifications are an optimisation; retries still recover without them.
        catch (Exception ex)
        {
            DiagnosticLog.Warn($"Device notifications unavailable: {ex.Message}");
        }
#pragma warning restore CA1031
    }

    private void OnDeviceTopologyChanged()
    {
        // Stream routing already follows the default device; we only need to act when we have no output.
        if (_state == AudioOutputState.NoDevice)
        {
            Post(() =>
            {
                Interlocked.Exchange(ref _consecutiveFailures, 0);
                OpenOutput();
            });
        }
    }

    private void SetState(AudioOutputState state)
    {
        if (_state != state)
        {
            _state = state;
            StateChanged?.Invoke(state);
        }
    }
}
