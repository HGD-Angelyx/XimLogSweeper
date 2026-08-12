using System;
using System.IO;

namespace XimLogSweeper;

public sealed class XimScanResult
{
    public int Total { get; set; }
    public int Deleted { get; set; }
}

public sealed class XimLogManager
{
    private const string MessengerConfigFolderName = "Messenger";

    private readonly Configuration config;

    public XimLogManager(Configuration config) => this.config = config;

    public DirectoryInfo? GetMessengerLogDirectory()
    {
        var configDir = Plugin.PluginInterface.GetPluginConfigDirectory();
        var parent = Directory.GetParent(configDir);
        if (parent == null)
            return null;

        var messengerDir = new DirectoryInfo(Path.Combine(parent.FullName, MessengerConfigFolderName));
        return messengerDir.Exists ? messengerDir : null;
    }

    public XimScanResult Scan()
    {
        var result = new XimScanResult();
        var messengerDir = GetMessengerLogDirectory();
        if (messengerDir == null)
            return result;

        var retention = TimeSpan.FromDays(config.RetentionDays);
        var cutoff = DateTime.UtcNow - retention;

        foreach (var file in messengerDir.EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly))
        {
            result.Total++;

            var isOld = file.LastWriteTimeUtc < cutoff;
            var isEmpty = file.Length == 0;

            if (isOld || (isEmpty && config.DeleteEmptyLogs))
            {
                if (TryDelete(file))
                    result.Deleted++;
            }
        }

        return result;
    }

    private static bool TryDelete(FileInfo file)
    {
        try
        {
            file.Delete();
            Plugin.Log.Information($"Deleted XIM log: {file.Name}");
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, $"Failed to delete XIM log: {file.Name}");
            return false;
        }
    }
}
