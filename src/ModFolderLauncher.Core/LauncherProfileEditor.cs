using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModFolderLauncher.Core;

public static class LauncherProfileEditor
{
	private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static ProfileUpdateResult Upsert(string profilesPath, ProfileUpdate update, DateTimeOffset now)
	{
		if (string.IsNullOrWhiteSpace(update.LastVersionId))
		{
			throw new ArgumentException("A loader version id is required.", "update");
		}
		if (string.IsNullOrWhiteSpace(update.GameDir))
		{
			throw new ArgumentException("A game directory is required.", "update");
		}
		bool flag = File.Exists(profilesPath);
		JsonNode jsonNode;
		if (flag)
		{
			try
			{
				jsonNode = JsonNode.Parse(File.ReadAllText(profilesPath)) ?? CreateEmpty();
			}
			catch (JsonException innerException)
			{
				throw new InvalidDataException("launcher_profiles.json could not be read, so it was left unchanged.", innerException);
			}
			if (!(jsonNode is JsonObject))
			{
				throw new InvalidDataException("launcher_profiles.json could not be read, so it was left unchanged.");
			}
		}
		else
		{
			jsonNode = CreateEmpty();
		}
		JsonObject jsonObject = (JsonObject)jsonNode;
		JsonObject jsonObject2 = jsonObject["profiles"] as JsonObject;
		if (jsonObject2 == null)
		{
			jsonObject2 = (JsonObject)(jsonObject["profiles"] = new JsonObject());
		}
		string fullPath = Path.GetFullPath(update.GameDir);
		string text = ChooseProfileName(jsonObject2, update.FolderName, fullPath);
		string text2 = now.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
		string text3 = (string.IsNullOrWhiteSpace(update.JavaArgs) ? "-Xmx8G" : update.JavaArgs.Trim());
		JsonObject jsonObject3 = null;
		string text4 = null;
		foreach (KeyValuePair<string, JsonNode> item in jsonObject2)
		{
			if (item.Value is JsonObject jsonObject4 && string.Equals(StringOf(jsonObject4["name"]), text, StringComparison.Ordinal))
			{
				jsonObject3 = jsonObject4;
				text4 = item.Key;
				break;
			}
		}
		if (jsonObject3 == null || text4 == null)
		{
			jsonObject3 = new JsonObject
			{
				["created"] = text2,
				["icon"] = "Grass",
				["type"] = "custom"
			};
			jsonObject2[Guid.NewGuid().ToString()] = jsonObject3;
		}
		jsonObject3["name"] = text;
		if (StringOf(jsonObject3["type"]) == null)
		{
			jsonObject3["type"] = "custom";
		}
		if (jsonObject3["icon"] == null)
		{
			jsonObject3["icon"] = "Grass";
		}
		if (jsonObject3["created"] == null)
		{
			jsonObject3["created"] = text2;
		}
		jsonObject3["lastUsed"] = text2;
		jsonObject3["lastVersionId"] = update.LastVersionId;
		jsonObject3["gameDir"] = fullPath;
		jsonObject3["javaArgs"] = text3;
		string directoryName = Path.GetDirectoryName(profilesPath);
		if (!string.IsNullOrEmpty(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		string text5 = profilesPath + ".tmp";
		File.WriteAllText(text5, jsonObject.ToJsonString(WriteOptions) + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		string text6 = null;
		if (flag)
		{
			text6 = NextBackupPath(profilesPath, now);
			File.Copy(profilesPath, text6, overwrite: false);
		}
		File.Move(text5, profilesPath, overwrite: true);
		return new ProfileUpdateResult(text, profilesPath, text6);
	}

	public static string ChooseProfileName(JsonObject profiles, string folderName, string gameDir)
	{
		string text = folderName.Trim();
		if (text.Length == 0)
		{
			text = "modpack";
		}
		string text2 = "MFL - " + text;
		if (text2.Length > 80)
		{
			text2 = text2.Substring(0, 80).Trim();
		}
		for (int i = 0; i < 50; i++)
		{
			string text3 = ((i == 0) ? text2 : $"{text2} ({i + 1})");
			JsonObject jsonObject = FindByName(profiles, text3);
			if (jsonObject == null)
			{
				return text3;
			}
			string text4 = StringOf(jsonObject["gameDir"]);
			if (text4 != null && PathSafety.Same(text4, gameDir))
			{
				return text3;
			}
		}
		return text2;
	}

	private static JsonObject? FindByName(JsonObject profiles, string name)
	{
		foreach (KeyValuePair<string, JsonNode> profile in profiles)
		{
			if (profile.Value is JsonObject jsonObject && string.Equals(StringOf(jsonObject["name"]), name, StringComparison.Ordinal))
			{
				return jsonObject;
			}
		}
		return null;
	}

	private static JsonObject CreateEmpty()
	{
		return new JsonObject
		{
			["profiles"] = new JsonObject(),
			["settings"] = new JsonObject
			{
				["enableAdvanced"] = true,
				["keepLauncherOpen"] = false,
				["profileSorting"] = "ByLastPlayed",
				["showMenu"] = true,
				["soundOn"] = false
			},
			["version"] = 3
		};
	}

	private static string NextBackupPath(string profilesPath, DateTimeOffset now)
	{
		string text = now.ToString("yyyyMMdd-HHmmss");
		string text2 = profilesPath + "." + text + ".bak";
		if (!File.Exists(text2))
		{
			return text2;
		}
		return profilesPath + "." + now.ToString("yyyyMMdd-HHmmss-fff") + ".bak";
	}

	private static string? StringOf(JsonNode? node)
	{
		if (node is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string value))
		{
			return value;
		}
		return null;
	}
}
