namespace ModFolderLauncher.Core;

public static class ModLoaderKindExtensions
{
	public static string DisplayName(this ModLoaderKind kind)
	{
		return kind switch
		{
			ModLoaderKind.NeoForge => "NeoForge", 
			ModLoaderKind.Forge => "Forge", 
			ModLoaderKind.Fabric => "Fabric", 
			ModLoaderKind.LegacyForge => "Legacy Forge", 
			_ => "Unknown", 
		};
	}

	public static bool CanInstall(this ModLoaderKind kind)
	{
		if ((uint)(kind - 1) <= 3u)
		{
			return true;
		}
		return false;
	}
}
