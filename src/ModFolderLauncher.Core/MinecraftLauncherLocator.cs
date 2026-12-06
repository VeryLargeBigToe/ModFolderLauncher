using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ModFolderLauncher.Core;

public static class MinecraftLauncherLocator
{
	public static IReadOnlyList<string> CandidateExecutables()
	{
		if (OperatingSystem.IsMacOS())
		{
			return MacAppCandidates();
		}
		if (OperatingSystem.IsLinux())
		{
			return LinuxCandidates();
		}
		return WindowsCandidates(ReadyDriveRoots());
	}

	public static IReadOnlyList<string> CandidateExecutables(IEnumerable<string> driveRoots)
	{
		if (OperatingSystem.IsWindows())
		{
			return WindowsCandidates(driveRoots);
		}
		return CandidateExecutables();
	}

	private static IReadOnlyList<string> WindowsCandidates(IEnumerable<string> driveRoots)
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		List<string> list = new List<string>();
		foreach (string driveRoot in driveRoots)
		{
			if (!string.IsNullOrWhiteSpace(driveRoot))
			{
				list.Add(Path.Combine(driveRoot, "XboxGames", "Minecraft Launcher", "Content", "Minecraft.exe"));
			}
		}
		list.Add(Path.Combine(folderPath, "Minecraft Launcher", "MinecraftLauncher.exe"));
		list.Add(Path.Combine(folderPath2, "Minecraft Launcher", "MinecraftLauncher.exe"));
		list.Add(Path.Combine(folderPath2, "Minecraft", "MinecraftLauncher.exe"));
		list.Add(Path.Combine(folderPath3, "Programs", "Minecraft Launcher", "MinecraftLauncher.exe"));
		list.Add(Path.Combine(folderPath3, "Minecraft Launcher", "MinecraftLauncher.exe"));
		return list;
	}

	private static IReadOnlyList<string> MacAppCandidates()
	{
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] names = { "Minecraft.app", "Minecraft Launcher.app" };
		string[] roots =
		{
			"/Applications",
			Path.Combine(home, "Applications"),
			"/System/Applications"
		};
		List<string> list = new List<string>();
		foreach (string root in roots)
		{
			foreach (string name in names)
			{
				list.Add(Path.Combine(root, name));
			}
		}
		return list;
	}

	private static IReadOnlyList<string> LinuxCandidates()
	{
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		return new[]
		{
			Path.Combine(home, ".local", "share", "minecraft-launcher", "minecraft-launcher"),
			"/usr/bin/minecraft-launcher",
			"/snap/bin/minecraft-launcher",
			"/usr/bin/minecraft-launcher-cmd"
		};
	}

	private static IReadOnlyList<string> ReadyDriveRoots()
	{
		DriveInfo[] drives;
		try
		{
			drives = DriveInfo.GetDrives();
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if (driveInfo.IsReady)
				{
					DriveType driveType = driveInfo.DriveType;
					if (driveType != DriveType.NoRootDirectory && (uint)(driveType - 4) > 1u)
					{
						list.Add(driveInfo.RootDirectory.FullName);
					}
				}
			}
			catch (Exception ex2) when (ex2 is IOException || ex2 is UnauthorizedAccessException)
			{
			}
		}
		return list;
	}

	public static LauncherLaunch Find(Func<string, bool>? exists = null)
	{
		exists ??= PathExists;
		foreach (string item in CandidateExecutables())
		{
			if (!string.IsNullOrWhiteSpace(item) && exists(item))
			{
				return new LauncherLaunch(item, null);
			}
		}
		if (OperatingSystem.IsMacOS())
		{
			return new LauncherLaunch(null, "open-minecraft");
		}
		return new LauncherLaunch(null, "minecraft:");
	}

	private static bool PathExists(string path)
	{
		return File.Exists(path) || Directory.Exists(path);
	}

	public static string Start()
	{
		LauncherLaunch launch = Find();
		if (OperatingSystem.IsMacOS())
		{
			return StartMac(launch);
		}
		if (!launch.UsesProtocol && !string.IsNullOrWhiteSpace(launch.ExecutablePath))
		{
			Process.Start(new ProcessStartInfo(launch.ExecutablePath)
			{
				UseShellExecute = true
			});
			return "Opened " + launch.ExecutablePath + ".";
		}
		Process.Start(new ProcessStartInfo(launch.ProtocolUri ?? "minecraft:")
		{
			UseShellExecute = true
		});
		return "Opened the Minecraft Launcher (minecraft:).";
	}

	private static string StartMac(LauncherLaunch launch)
	{
		if (!string.IsNullOrWhiteSpace(launch.ExecutablePath))
		{
			ProcessStartInfo info = new ProcessStartInfo("open")
			{
				UseShellExecute = false
			};
			info.ArgumentList.Add(launch.ExecutablePath);
			Process.Start(info);
			return "Opened " + launch.ExecutablePath + ".";
		}
		foreach (string appName in new[] { "Minecraft", "Minecraft Launcher" })
		{
			if (TryOpenMacApp(appName))
			{
				return "Opened " + appName + ".";
			}
		}
		throw new InvalidOperationException("The Minecraft Launcher app was not found. Install it, then try Play again.");
	}

	private static bool TryOpenMacApp(string appName)
	{
		try
		{
			ProcessStartInfo info = new ProcessStartInfo("open")
			{
				UseShellExecute = false,
				RedirectStandardError = true,
				RedirectStandardOutput = true
			};
			info.ArgumentList.Add("-a");
			info.ArgumentList.Add(appName);
			using Process? process = Process.Start(info);
			if (process == null)
			{
				return false;
			}
			if (!process.WaitForExit(4000))
			{
				return true;
			}
			return process.ExitCode == 0;
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
		{
			return false;
		}
	}
}
