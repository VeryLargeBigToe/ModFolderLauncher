using System.Text.Json;

namespace ModFolderLauncher.Core;

public static class FabricVersions
{
	public const string InstallerMetadataUrl = "https://meta.fabricmc.net/v2/versions/installer";

	public static string LoaderMetadataUrl(string minecraftVersion)
	{
		return "https://meta.fabricmc.net/v2/versions/loader/" + minecraftVersion;
	}

	public static string? LatestInstallerUrl(string installerJson, out string? installerVersion)
	{
		installerVersion = null;
		using JsonDocument jsonDocument = JsonDocument.Parse(installerJson);
		string text = null;
		string text2 = null;
		foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
		{
			JsonElement value;
			string text3 = (item.TryGetProperty("url", out value) ? value.GetString() : null);
			JsonElement value2;
			string text4 = (item.TryGetProperty("version", out value2) ? value2.GetString() : null);
			JsonElement value3;
			bool num = item.TryGetProperty("stable", out value3) && value3.ValueKind == JsonValueKind.True;
			if (text == null)
			{
				text = text3;
			}
			if (text2 == null)
			{
				text2 = text4;
			}
			if (num && !string.IsNullOrWhiteSpace(text3))
			{
				installerVersion = text4;
				return text3;
			}
		}
		installerVersion = text2;
		return text;
	}

	public static string? LatestLoader(string loaderJson)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(loaderJson);
		string text = null;
		foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
		{
			if (item.TryGetProperty("loader", out var value))
			{
				JsonElement value2;
				string text2 = (value.TryGetProperty("version", out value2) ? value2.GetString() : null);
				JsonElement value3;
				bool num = value.TryGetProperty("stable", out value3) && value3.ValueKind == JsonValueKind.True;
				if (text == null)
				{
					text = text2;
				}
				if (num && !string.IsNullOrWhiteSpace(text2))
				{
					return text2;
				}
			}
		}
		return text;
	}
}
