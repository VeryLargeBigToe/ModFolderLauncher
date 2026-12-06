using System;
using System.IO;

namespace ModFolderLauncher.Core;

public static class PathSafety
{
	public static string Full(string path)
	{
		return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
	}

	public static bool Same(string left, string right)
	{
		return string.Equals(Full(left), Full(right), StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsSameOrChild(string path, string parent)
	{
		string fullPath = Full(path);
		string fullParent = Full(parent);
		if (string.Equals(fullPath, fullParent, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		string prefix = fullParent + Path.DirectorySeparatorChar;
		return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsStrictChild(string path, string parent)
	{
		return IsSameOrChild(path, parent) && !Same(path, parent);
	}

	public static bool IsProtectedMinecraftPath(string path, string minecraftRoot)
	{
		string mods = Path.Combine(minecraftRoot, "mods");
		string saves = Path.Combine(minecraftRoot, "saves");
		return IsSameOrChild(path, mods) || IsSameOrChild(path, saves);
	}

	public static void RefuseProtected(string path, string minecraftRoot)
	{
		if (IsProtectedMinecraftPath(path, minecraftRoot))
		{
			throw new InvalidOperationException("Refusing to modify " + AppPaths.MinecraftChildLabel("mods") + " or " + AppPaths.MinecraftChildLabel("saves") + ".");
		}
	}
}
