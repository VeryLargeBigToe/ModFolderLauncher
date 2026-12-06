using System;
using System.Collections.Generic;
using System.IO;

namespace ModFolderLauncher.Core;

public static class WorldImporter
{
	public static IReadOnlyList<WorldFolder> ListWorlds(string savesDirectory)
	{
		if (string.IsNullOrWhiteSpace(savesDirectory) || !Directory.Exists(savesDirectory))
		{
			return Array.Empty<WorldFolder>();
		}
		List<WorldFolder> list = new List<WorldFolder>();
		foreach (string item in Directory.EnumerateDirectories(savesDirectory))
		{
			if (File.Exists(Path.Combine(item, "level.dat")))
			{
				list.Add(new WorldFolder(Path.GetFileName(item), item));
			}
		}
		list.Sort((WorldFolder a, WorldFolder b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		return list;
	}

	public static string CopyWorld(string sourceWorldDirectory, string instanceDirectory, string minecraftRoot)
	{
		if (string.IsNullOrWhiteSpace(sourceWorldDirectory) || !Directory.Exists(sourceWorldDirectory))
		{
			throw new DirectoryNotFoundException("The world folder does not exist.");
		}
		string path = Path.Combine(sourceWorldDirectory, "level.dat");
		if (!File.Exists(path))
		{
			throw new InvalidOperationException("That folder is not a Minecraft world (no level.dat).");
		}
		string text = Path.Combine(instanceDirectory, "saves");
		PathSafety.RefuseProtected(text, minecraftRoot);
		if (PathSafety.IsSameOrChild(sourceWorldDirectory, text))
		{
			throw new InvalidOperationException("The world is already inside this instance.");
		}
		Directory.CreateDirectory(text);
		string fileName = Path.GetFileName(PathSafety.Full(sourceWorldDirectory));
		if (string.IsNullOrWhiteSpace(fileName))
		{
			throw new InvalidOperationException("The world folder has no name.");
		}
		string text2 = UniqueDirectory(text, fileName);
		CopyDirectory(sourceWorldDirectory, text2);
		if (!File.Exists(path))
		{
			throw new InvalidOperationException("The source world was removed during copy. Nothing was moved on purpose; check the source folder.");
		}
		return text2;
	}

	private static string UniqueDirectory(string parent, string name)
	{
		string text = Path.Combine(parent, name);
		if (!Directory.Exists(text))
		{
			return text;
		}
		for (int i = 2; i < 1000; i++)
		{
			text = Path.Combine(parent, $"{name} ({i})");
			if (!Directory.Exists(text))
			{
				return text;
			}
		}
		throw new InvalidOperationException("An imported copy of '" + name + "' already exists.");
	}

	private static void CopyDirectory(string source, string destination)
	{
		Directory.CreateDirectory(destination);
		foreach (string item in Directory.EnumerateFiles(source))
		{
			string destFileName = Path.Combine(destination, Path.GetFileName(item));
			File.Copy(item, destFileName, overwrite: false);
		}
		foreach (string item2 in Directory.EnumerateDirectories(source))
		{
			string fileName = Path.GetFileName(item2);
			if (!string.Equals(fileName, ".", StringComparison.Ordinal) && !string.Equals(fileName, "..", StringComparison.Ordinal))
			{
				CopyDirectory(item2, Path.Combine(destination, fileName));
			}
		}
	}
}
