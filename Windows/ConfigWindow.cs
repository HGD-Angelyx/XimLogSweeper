using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace XimLogSweeper.Windows;

public sealed class ConfigWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private string? selectedConversation;

    public ConfigWindow(Plugin plugin)
        : base("XIM Log Sweeper Settings##ximsweeper-config", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 320),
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

        DrawConversations(config);

        ImGui.Spacing();
        ImGui.Separator();

        var messengerDir = plugin.LogManager.GetMessengerLogDirectory();
        if (messengerDir != null)
            ImGui.TextDisabled($"Log folder: {messengerDir.FullName}");
        else
            ImGui.TextDisabled("Messenger plugin folder not found. Install and run XIV Instant Messenger at least once.");

        ImGui.TextDisabled("Only per-chat *.txt log files in the Messenger folder are removed. Config and emote cache files are never touched.");
    }

    private void DrawConversations(Configuration config)
    {
        ImGui.Text("Per-conversation settings");
        ImGui.TextDisabled("Settings for individual DMs override the global defaults above. Pinned conversations are never deleted.");

        var conversations = plugin.LogManager.EnumerateConversations();
        if (conversations.Count == 0)
        {
            ImGui.TextDisabled("No conversations found yet. Open any DM in XIM first.");
            return;
        }

        if (selectedConversation != null && !conversations.Contains(selectedConversation))
            selectedConversation = null;

        ImGui.BeginChild("##convoList", new Vector2(240, 220), true);
        foreach (var name in conversations)
        {
            var pinned = config.Conversations != null && config.Conversations.TryGetValue(name, out var s) && s.Pinned;
            var label = pinned ? $"{name} (pinned)" : name;
            if (ImGui.Selectable(label, name == selectedConversation))
                selectedConversation = name;
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("##convoDetail", new Vector2(0, 220), true);
        if (selectedConversation == null)
            ImGui.TextDisabled("Select a conversation on the left to edit its settings.");
        else
            DrawConversationDetail(config, selectedConversation);
        ImGui.EndChild();
    }

    private void DrawConversationDetail(Configuration config, string name)
    {
        if (!config.Conversations.TryGetValue(name, out var settings))
            settings = new ConversationSettings();

        var dirty = false;

        var pinned = settings.Pinned;
        if (ImGui.Checkbox("Pin (never delete this conversation)", ref pinned))
        {
            settings.Pinned = pinned;
            dirty = true;
        }

        ImGui.Spacing();

        var overrideRetention = settings.RetentionDays.HasValue;
        if (ImGui.Checkbox("Use custom retention for this conversation", ref overrideRetention))
        {
            settings.RetentionDays = overrideRetention ? config.RetentionDays : null;
            dirty = true;
        }

        if (settings.RetentionDays.HasValue)
        {
            var days = settings.RetentionDays.Value;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("Retention (days)", ref days, 1f, 365f, "%.0f days"))
            {
                settings.RetentionDays = days;
                dirty = true;
            }
        }
        else
        {
            ImGui.TextDisabled($"Using global default: {config.RetentionDays:0.#} days");
        }

        ImGui.Spacing();

        var emptyMode = settings.DeleteEmptyLogs switch { true => 1, false => 2, null => 0 };
        if (ImGui.BeginCombo("Empty log files", emptyMode switch { 0 => "Use global default", 1 => "Delete", _ => "Keep" }))
        {
            if (ImGui.Selectable("Use global default", emptyMode == 0))
            {
                settings.DeleteEmptyLogs = null;
                dirty = true;
            }
            if (ImGui.Selectable("Delete empty logs", emptyMode == 1))
            {
                settings.DeleteEmptyLogs = true;
                dirty = true;
            }
            if (ImGui.Selectable("Keep empty logs", emptyMode == 2))
            {
                settings.DeleteEmptyLogs = false;
                dirty = true;
            }
            ImGui.EndCombo();
        }

        ImGui.Spacing();
        ImGui.Separator();

        if (ImGui.Button("Delete this conversation's log now"))
        {
            if (plugin.LogManager.DeleteConversationLog(name))
                Plugin.ChatGui.Print($"XIM Log Sweeper: deleted log for {name}.");
            else
                Plugin.ChatGui.PrintError($"XIM Log Sweeper: no log file found for {name}.");
        }

        ImGui.SameLine();

        if (ImGui.Button("Reset to global defaults"))
        {
            config.Conversations.Remove(name);
            config.Save();
        }

        if (dirty)
        {
            config.Conversations[name] = settings;
            config.Save();
        }
    }
}
