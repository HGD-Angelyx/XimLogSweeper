using System;
using System.Collections.Generic;
using System.IO;

namespace XimLogSweeper;

public sealed class XimScanResult
{
    public int Total { get; set; }
    public int Deleted { get; set; }
    public int Pinned { get; set; }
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

        foreach (var file in messengerDir.EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly))
        {
            result.Total++;

            TryGetConversationSettings(file, out var settings);

            if (settings?.Pinned == true)
            {
                result.Pinned++;
                continue;
            }

            var retentionDays = settings?.RetentionDays ?? config.RetentionDays;
            var deleteEmpty = settings?.DeleteEmptyLogs ?? config.DeleteEmptyLogs;

            var cutoff = DateTime.UtcNow - TimeSpan.FromDays(retentionDays);

            var isOld = file.LastWriteTimeUtc < cutoff;
            var isEmpty = file.Length == 0;

            if (isOld || (isEmpty && deleteEmpty))
            {
                if (TryDelete(file))
                    result.Deleted++;
            }
        }

        return result;
    }

    public List<string> EnumerateConversations()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var messengerDir = GetMessengerLogDirectory();
        if (messengerDir != null)
        {
            foreach (var file in messengerDir.EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly))
                names.Add(Path.GetFileNameWithoutExtension(file.Name));
        }

        if (config.Conversations != null)
        {
            foreach (var key in config.Conversations.Keys)
                if (key.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                    names.Add(key);
        }

        var list = new List<string>(names);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public bool DeleteConversationLog(string conversationName)
    {
        var messengerDir = GetMessengerLogDirectory();
        if (messengerDir == null)
            return false;

        var file = new FileInfo(Path.Combine(messengerDir.FullName, conversationName + ".txt"));
        return file.Exists && TryDelete(file);
    }

    private bool TryGetConversationSettings(FileInfo file, out ConversationSettings? settings)
    {
        settings = null;
        return config.Conversations != null
            && config.Conversations.TryGetValue(Path.GetFileNameWithoutExtension(file.Name), out settings);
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
