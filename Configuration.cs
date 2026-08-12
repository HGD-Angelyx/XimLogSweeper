using System;
using Dalamud.Configuration;

namespace XimLogSweeper;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    public bool Enabled { get; set; } = true;

    public float RetentionDays { get; set; } = 30f;

    public float CheckIntervalHours { get; set; } = 6f;

    public bool CleanOnStartup { get; set; } = true;

    public bool DeleteEmptyLogs { get; set; } = true;

    public DateTime? LastScanUtc { get; set; }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
