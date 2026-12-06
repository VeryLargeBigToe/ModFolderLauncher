using System;
using System.IO;
using System.Text.Json;

namespace ModFolderLauncher.Core;

public static class SettingsStore
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true
	};

	public static LauncherSettings Load(string path)
	{
		if (!File.Exists(path))
		{
			LauncherSettings launcherSettings = new LauncherSettings();
			launcherSettings.Normalize();
			return launcherSettings;
		}
		try
		{
			LauncherSettings? obj = JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path), Options) ?? new LauncherSettings();
			obj.Normalize();
			return obj;
		}
		catch (JsonException)
		{
			LauncherSettings launcherSettings2 = new LauncherSettings();
			launcherSettings2.Normalize();
			return launcherSettings2;
		}
	}

	public static void Save(string path, LauncherSettings settings)
	{
		settings.Normalize();
		string directoryName = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		string text = path + ".tmp";
		File.WriteAllText(text, JsonSerializer.Serialize(settings, Options) + Environment.NewLine);
		File.Move(text, path, overwrite: true);
	}
}
