using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace XimLogSweeper.Windows;

public sealed class ConfigWindow : Window, IDisposable
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin)
        : base("XIM Log Sweeper Settings##ximsweeper-config", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 280),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void Dispose() { }

    public override void Draw()
    {
        var config = plugin.Configuration;

        var enabled = config.Enabled;
        if (ImGui.Checkbox("Enable automatic cleanup", ref enabled))
        {
            config.Enabled = enabled;
            config.Save();
        }

        ImGui.Spacing();

        var retentionDays = config.RetentionDays;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Delete logs older than (days)", ref retentionDays, 1f, 365f, "%.0f days"))
        {
            config.RetentionDays = retentionDays;
            config.Save();
        }

        var checkIntervalHours = config.CheckIntervalHours;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Check every (hours)", ref checkIntervalHours, 1f, 168f, "%.0f h"))
        {
            config.CheckIntervalHours = checkIntervalHours;
            config.Save();
        }

        var cleanOnStartup = config.CleanOnStartup;
        if (ImGui.Checkbox("Clean on game start", ref cleanOnStartup))
        {
            config.CleanOnStartup = cleanOnStartup;
            config.Save();
        }

        var deleteEmptyLogs = config.DeleteEmptyLogs;
        if (ImGui.Checkbox("Also delete empty log files", ref deleteEmptyLogs))
        {
            config.DeleteEmptyLogs = deleteEmptyLogs;
            config.Save();
        }

        ImGui.Spacing();

        if (ImGui.Button("Clean now"))
            plugin.RunCleanup("manual", chatFeedback: true);

        ImGui.SameLine();
        var lastScan = config.LastScanUtc;
        if (lastScan == null)
            ImGui.TextDisabled("No cleanup has run yet.");
        else
        {
            var ago = DateTime.UtcNow - lastScan.Value;
            ImGui.TextDisabled($"Last cleanup: {ago.TotalMinutes:0} min ago");
        }

        ImGui.Spacing();
        ImGui.Separator();

        var messengerDir = plugin.LogManager.GetMessengerLogDirectory();
        if (messengerDir != null)
            ImGui.TextDisabled($"Log folder: {messengerDir.FullName}");
        else
            ImGui.TextDisabled("Messenger plugin folder not found. Install and run XIV Instant Messenger at least once.");

        ImGui.TextDisabled("Only per-chat *.txt log files in the Messenger folder are removed. Config and emote cache files are never touched.");
    }
}
