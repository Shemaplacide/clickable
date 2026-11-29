using System;

namespace Clickable.App;

/// <summary>Command-line switches understood by Clickable.exe.</summary>
/// <remarks>
/// <list type="table">
/// <item><term>--autostart</term><description>Launched by "Start with Windows" (honours "Start minimized").</description></item>
/// <item><term>--minimized</term><description>Start in the notification area without opening the window.</description></item>
/// <item><term>--exit</term><description>Ask a running Clickable to exit (used by the installer), then quit.</description></item>
/// <item><term>--self-test &lt;report.json&gt;</term><description>Run automated checks without UI and write a report (used by CI).</description></item>
/// </list>
/// </remarks>
internal sealed record CommandLineOptions(bool IsAutostart, bool StartMinimized, bool ExitRunningInstance, string? SelfTestReportPath)
{
    public static CommandLineOptions Parse(string[] args)
    {
        bool autostart = false;
        bool minimized = false;
        bool exit = false;
        string? selfTest = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--autostart":
                    autostart = true;
                    break;
                case "--minimized":
                    minimized = true;
                    break;
                case "--exit":
                    exit = true;
                    break;
                case "--self-test":
                    selfTest = i + 1 < args.Length ? args[++i] : "clickable-self-test.json";
                    break;
            }
        }

        return new CommandLineOptions(autostart, minimized, exit, selfTest);
    }
}
