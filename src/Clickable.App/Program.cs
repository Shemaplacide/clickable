using System;
using Clickable.App.Platform;
using Clickable.App.SelfTest;

namespace Clickable.App;

/// <summary>Entry point: handles single-instance activation and special command-line modes before WPF starts.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CommandLineOptions options = CommandLineOptions.Parse(args);
        DiagnosticLog.Initialize(AppPaths.LogDirectory);

        if (options.SelfTestReportPath is not null)
        {
            return SelfTestRunner.Run(options.SelfTestReportPath);
        }

        if (options.ExitRunningInstance)
        {
            return SingleInstance.SignalExitAndWait(TimeSpan.FromSeconds(10)) ? 0 : 1;
        }

        App? app = null;
        using SingleInstance? instance = SingleInstance.TryAcquire(
            onActivate: () => app?.Dispatcher.BeginInvoke(() => app.Controller?.ShowMainWindow()),
            onExit: () => app?.Dispatcher.BeginInvoke(() => app.Controller?.Exit()));

        if (instance is null)
        {
            // Already running. A manual launch brings the existing window forward; a startup launch does nothing.
            if (!options.IsAutostart)
            {
                SingleInstance.SignalActivate();
            }

            return 0;
        }

        DiagnosticLog.Info($"Clickable {typeof(Program).Assembly.GetName().Version} starting.");
        app = new App(options);
        app.InitializeComponent();
        int exitCode = app.Run();
        DiagnosticLog.Info("Clickable exited.");
        return exitCode;
    }
}
