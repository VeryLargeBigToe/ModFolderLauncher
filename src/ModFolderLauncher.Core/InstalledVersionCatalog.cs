using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModFolderLauncher.Core;

public static class InstalledVersionCatalog
{
	public static IReadOnlyList<InstalledLoader> Scan(string versionsDirectory)
	{
		if (string.IsNullOrWhiteSpace(versionsDirectory) || !Directory.Exists(versionsDirectory))
		{
			return Array.Empty<InstalledLoader>();
		}
		List<InstalledLoader> list = new List<InstalledLoader>();
		IEnumerable<string> enumerable;
		try
		{
			enumerable = Directory.EnumerateDirectories(versionsDirectory);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return Array.Empty<InstalledLoader>();
		}
		foreach (string item in enumerable)
		{
			string fileName = Path.GetFileName(item);
			InstalledLoader installedLoader = VersionIdParser.Parse(fileName);
			if (!(installedLoader == null))
			{
				string text = ReadInheritsFrom(item, fileName);
				string minecraftVersion = (MinecraftVersions.LooksLikeRelease(text) ? text : installedLoader.MinecraftVersion);
				if (text != null && Regex.IsMatch(text, "^\\d{2}w\\d{2}[a-z]", RegexOptions.IgnoreCase))
				{
					minecraftVersion = text;
				}
				list.Add(installedLoader with
				{
					MinecraftVersion = minecraftVersion
				});
			}
		}
		return list;
	}

	private static string? ReadInheritsFrom(string directory, string id)
	{
		string text = Path.Combine(directory, id + ".json");
		if (!File.Exists(text))
		{
			try
			{
				text = Directory.EnumerateFiles(directory, "*.json").FirstOrDefault() ?? "";
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				return null;
			}
		}
		if (string.IsNullOrEmpty(text) || !File.Exists(text))
		{
			return null;
		}
		try
		{
			if (new FileInfo(text).Length > 8000000)
			{
				return null;
			}
			using FileStream utf8Json = File.OpenRead(text);
			using JsonDocument jsonDocument = JsonDocument.Parse((Stream)utf8Json, default(JsonDocumentOptions));
			if (jsonDocument.RootElement.TryGetProperty("inheritsFrom", out var value))
			{
				return value.GetString();
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException || ex2 is JsonException) ? 1 : 0) != 0)
		{
			return null;
		}
		return null;
	}
}
