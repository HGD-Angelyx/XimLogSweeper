using System;
using System.Threading;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using XimLogSweeper.Windows;

namespace XimLogSweeper;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string CommandName = "/ximsweep";

    public Configuration Configuration { get; init; }
    public XimLogManager LogManager { get; init; }

    public readonly WindowSystem WindowSystem = new("XimLogSweeper");
    private ConfigWindow ConfigWindow { get; init; }

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Configuration.Conversations ??= new();
        LogManager = new XimLogManager(Configuration);

        ConfigWindow = new ConfigWindow(this);
        WindowSystem.AddWindow(ConfigWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open XIM Log Sweeper settings. Use \"/ximsweep now\" to run a cleanup immediately.",
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;

        Framework.Update += OnFrameworkUpdate;

        if (Configuration.CleanOnStartup)
            Framework.RunOnTick(() => RunCleanup("startup"), TimeSpan.FromSeconds(5), delayTicks: 1, CancellationToken.None);
    }

    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;

        WindowSystem.RemoveAllWindows();
        ConfigWindow.Dispose();

        CommandManager.RemoveHandler(CommandName);
    }

    public void RunCleanup(string reason, bool chatFeedback = false)
    {
        Configuration.LastScanUtc = DateTime.UtcNow;
        Configuration.Save();

        try
        {
            var result = LogManager.Scan();
            Log.Information($"Cleanup ({reason}): deleted {result.Deleted} of {result.Total} XIM log files ({result.Pinned} pinned, retention {Configuration.RetentionDays:0.#} days).");

            if (chatFeedback)
                ChatGui.Print($"XIM Log Sweeper: deleted {result.Deleted} of {result.Total} old XIM log files ({(result.Pinned > 0 ? $"{result.Pinned} pinned, " : "")}retention {Configuration.RetentionDays:0.#} days).");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "XIM log cleanup failed.");
            if (chatFeedback)
                ChatGui.PrintError("XIM Log Sweeper: cleanup failed. See the plugin log for details.");
        }
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (!Configuration.Enabled)
            return;

        var lastScan = Configuration.LastScanUtc ?? DateTime.MinValue;
        if (DateTime.UtcNow - lastScan >= TimeSpan.FromHours(Configuration.CheckIntervalHours))
            RunCleanup("scheduled");
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim().Equals("now", StringComparison.OrdinalIgnoreCase))
        {
            RunCleanup("manual", chatFeedback: true);
            return;
        }

        ToggleConfigUi();
    }

    private void ToggleConfigUi() => ConfigWindow.Toggle();
}
