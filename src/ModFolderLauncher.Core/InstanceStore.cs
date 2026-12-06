using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ModFolderLauncher.Core;

public static class InstanceStore
{
	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static string SanitizeFileName(string name)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		StringBuilder stringBuilder = new StringBuilder(name.Trim().Length);
		string text = name.Trim();
		foreach (char c in text)
		{
			stringBuilder.Append(invalidFileNameChars.Contains(c) ? '_' : c);
		}
		string text2 = stringBuilder.ToString().Trim().TrimEnd('.', ' ');
		if (text2.Length == 0)
		{
			text2 = "modpack";
		}
		if (text2.Length > 80)
		{
			text2 = text2.Substring(0, 80).Trim().TrimEnd('.', ' ');
		}
		if (text2.Length != 0)
		{
			return text2;
		}
		return "modpack";
	}

	public static string Allocate(string instancesRoot, string folderName, string sourcePath)
	{
		Directory.CreateDirectory(instancesRoot);
		string text = SanitizeFileName(folderName);
		string fullPath = Path.GetFullPath(sourcePath);
		for (int i = 0; i < 100; i++)
		{
			string path = ((i == 0) ? text : $"{text}-{i + 1}");
			string text2 = Path.Combine(instancesRoot, path);
			string markerPath = Path.Combine(text2, "instance.json");
			if (!Directory.Exists(text2))
			{
				return text2;
			}
			string text3 = ReadSource(markerPath);
			if (text3 == null || PathSafety.Same(text3, fullPath))
			{
				return text2;
			}
		}
		throw new InvalidOperationException("Could not allocate an instance directory for '" + folderName + "'.");
	}

	public static void WriteMarker(string instanceDirectory, string folderName, string sourcePath)
	{
		Directory.CreateDirectory(instanceDirectory);
		var value = new
		{
			name = folderName,
			sourcePath = Path.GetFullPath(sourcePath)
		};
		File.WriteAllText(Path.Combine(instanceDirectory, "instance.json"), JsonSerializer.Serialize(value, JsonOptions) + Environment.NewLine);
	}

	public static InstanceSyncResult MirrorJars(string instanceDirectory, IEnumerable<string> sourceJars, string minecraftRoot)
	{
		string text = Path.Combine(instanceDirectory, "mods");
		PathSafety.RefuseProtected(instanceDirectory, minecraftRoot);
		PathSafety.RefuseProtected(text, minecraftRoot);
		Directory.CreateDirectory(text);
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string sourceJar in sourceJars)
		{
			if (!string.IsNullOrWhiteSpace(sourceJar) && File.Exists(sourceJar) && !ServerJars.IsServerJar(sourceJar))
			{
				string key = Path.GetFileName(sourceJar);
				if (dictionary.TryGetValue(key, out var value) && !PathSafety.Same(value, sourceJar))
				{
					key = Path.GetFileNameWithoutExtension(sourceJar) + "-" + ShortHash(sourceJar) + ".jar";
				}
				dictionary[key] = sourceJar;
			}
		}
		int num = 0;
		foreach (string item in Directory.EnumerateFiles(text, "*.jar"))
		{
			if (!dictionary.ContainsKey(Path.GetFileName(item)))
			{
				File.Delete(item);
				num++;
			}
		}
		int num2 = 0;
		foreach (KeyValuePair<string, string> item2 in dictionary)
		{
			item2.Deconstruct(out var key2, out var value2);
			string path = key2;
			string text2 = value2;
			string text3 = Path.Combine(text, path);
			if (NeedsCopy(text2, text3))
			{
				File.Copy(text2, text3, overwrite: true);
				File.SetLastWriteTimeUtc(text3, File.GetLastWriteTimeUtc(text2));
				num2++;
			}
		}
		return new InstanceSyncResult(instanceDirectory, text, num2, num);
	}

	private static bool NeedsCopy(string source, string destination)
	{
		if (!File.Exists(destination))
		{
			return true;
		}
		FileInfo fileInfo = new FileInfo(source);
		FileInfo fileInfo2 = new FileInfo(destination);
		if (fileInfo.Length == fileInfo2.Length)
		{
			return fileInfo.LastWriteTimeUtc != fileInfo2.LastWriteTimeUtc;
		}
		return true;
	}

	private static string? ReadSource(string markerPath)
	{
		if (!File.Exists(markerPath))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(markerPath));
			JsonElement value;
			return jsonDocument.RootElement.TryGetProperty("sourcePath", out value) ? value.GetString() : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string ShortHash(string text)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(text)))).Substring(0, 8).ToLowerInvariant();
	}
}
