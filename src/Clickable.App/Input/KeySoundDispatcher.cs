using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Clickable.App.Audio;
using Clickable.App.Platform;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;

namespace Clickable.App.Input;

/// <summary>
/// Moves keyboard events from the hook to the audio engine:
/// hook thread → bounded channel → this dispatcher (router, exclusions, staleness) → <see cref="AudioEngine"/>.
/// </summary>
/// <remarks>
/// Events are processed one at a time on a single background task, so <see cref="KeySoundRouter"/> needs no
/// locks. Settings changes arrive as immutable snapshots. Nothing here stores events: each is examined and
/// discarded immediately.
/// </remarks>
internal sealed class KeySoundDispatcher : IDisposable
{
    /// <summary>Events that waited longer than this (e.g. the PC was busy) are skipped rather than played late.</summary>
    public const long MaxEventAgeMs = 150;

    private readonly ChannelReader<KeyboardEvent> _reader;
    private readonly KeySoundRouter _router;
    private readonly AudioEngine _audio;
    private readonly ForegroundAppDetector _foregroundApps = new();
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;
    private volatile HashSet<string> _excludedApps = new(StringComparer.Ordinal);
    private int _resetRequested;

    public KeySoundDispatcher(ChannelReader<KeyboardEvent> reader, RoutingOptions options, AudioEngine audio)
    {
        _reader = reader;
        _router = new KeySoundRouter(options);
        _audio = audio;
    }

    /// <summary>Raised (on the dispatch thread) after each event is routed; used only by the self-test.</summary>
    public event Action<KeyboardEvent, long>? EventProcessed;

    public void Start() => _loop = Task.Run(RunAsync);

    public void UpdateOptions(RoutingOptions options) => _router.Options = options;

    public void UpdateExcludedApps(IEnumerable<string> appNames) =>
        _excludedApps = new HashSet<string>(appNames, StringComparer.Ordinal);

    /// <summary>Forgets held keys. Safe to call from any thread (applied before the next event).</summary>
    public void RequestKeyStateReset() => Interlocked.Exchange(ref _resetRequested, 1);

    /// <summary>Stops processing. Synchronous so it can run during application exit on the UI thread.</summary>
    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // The loop ended through cancellation; nothing else to clean up.
        }

        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (KeyboardEvent keyEvent in _reader.ReadAllAsync(_stop.Token))
            {
                Process(keyEvent);
            }
        }
        catch (OperationCanceledException)
        {
        }
#pragma warning disable CA1031 // A failure here must not take down the app; it is logged and sounds stop.
        catch (Exception ex)
        {
            DiagnosticLog.Error("Key dispatcher stopped unexpectedly", ex);
        }
#pragma warning restore CA1031
    }

    private void Process(in KeyboardEvent keyEvent)
    {
        if (Interlocked.Exchange(ref _resetRequested, 0) == 1)
        {
            _router.ResetKeyState();
        }

        bool shouldPlay = _router.TryRoute(keyEvent, out SoundRequest request);
        long now = MonotonicClock.NowMs;
        EventProcessed?.Invoke(keyEvent, now);

        if (!shouldPlay || now - keyEvent.TimestampMs > MaxEventAgeMs || IsForegroundAppExcluded())
        {
            return;
        }

        _audio.Play(request);
    }

    private bool IsForegroundAppExcluded()
    {
        HashSet<string> excluded = _excludedApps;
        return excluded.Count > 0 && _foregroundApps.GetForegroundExecutableName() is string name && excluded.Contains(name);
    }
}
