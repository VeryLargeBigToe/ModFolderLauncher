using System;
using System.IO;

namespace ModFolderLauncher.Core;

public static class AppPaths
{
	public static string UserHome => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

	public static string AppRoot => OperatingSystem.IsMacOS()
		? Path.Combine(UserHome, "Library", "Application Support", "ModFolderLauncher")
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModFolderLauncher");

	public static string SettingsPath => Path.Combine(AppRoot, "settings.json");

	public static string InstancesRoot => Path.Combine(AppRoot, "instances");

	public static string InstallersRoot => Path.Combine(AppRoot, "installers");

	public static string BackupsRoot => Path.Combine(AppRoot, "backups");

	public static string MinecraftRoot
	{
		get
		{
			if (OperatingSystem.IsMacOS())
			{
				return Path.Combine(UserHome, "Library", "Application Support", "minecraft");
			}
			if (OperatingSystem.IsLinux())
			{
				return Path.Combine(UserHome, ".minecraft");
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
		}
	}

	public static string VersionsDirectory => Path.Combine(MinecraftRoot, "versions");

	public static string LauncherProfilesPath => Path.Combine(MinecraftRoot, "launcher_profiles.json");

	public static string VanillaSavesDirectory => Path.Combine(MinecraftRoot, "saves");

	public static string MinecraftFolderName => OperatingSystem.IsMacOS() ? "minecraft" : ".minecraft";

	public static string MinecraftChildLabel(string child)
	{
		return MinecraftFolderName + "/" + child;
	}
}
