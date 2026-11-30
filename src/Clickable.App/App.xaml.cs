using System;
using System.Windows;
using System.Windows.Threading;
using Clickable.App.Platform;

namespace Clickable.App;

/// <summary>The WPF application object. Creates the <see cref="AppController"/> that owns everything else.</summary>
internal sealed partial class App : Application
{
    private readonly CommandLineOptions _options;
    private bool _reportedUnexpectedError;

    public App(CommandLineOptions options)
    {
        _options = options;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    public AppController? Controller { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Controller = new AppController(this, _options);
        Controller.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Controller?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Sign-out, shutdown, or the installer's Restart Manager: exit cleanly instead of hiding to the tray.</summary>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        Controller?.Exit();
        base.OnSessionEnding(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        DiagnosticLog.Error("Unexpected error on the UI thread", e.Exception);
        e.Handled = true; // Keep sounds working; the window may need reopening.
        if (!_reportedUnexpectedError)
        {
            _reportedUnexpectedError = true;
            MessageBox.Show(
                "Clickable ran into an unexpected problem but is still running.\n\n" +
                $"Problem: {e.Exception.GetType().Name}: {e.Exception.Message}\n\n" +
                "Details were written to the log in " + AppPaths.LogDirectory + ". If it happens again, please share that log.",
                "Clickable",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
