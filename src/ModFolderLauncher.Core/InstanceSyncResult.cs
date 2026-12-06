namespace ModFolderLauncher.Core;

public sealed record InstanceSyncResult(string InstanceDirectory, string ModsDirectory, int Copied, int Removed);
