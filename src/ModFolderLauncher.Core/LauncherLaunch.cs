namespace ModFolderLauncher.Core;

public sealed record LauncherLaunch(string? ExecutablePath, string? ProtocolUri)
{
	public bool UsesProtocol => string.IsNullOrEmpty(ExecutablePath);
}
