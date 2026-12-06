using System;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace ModFolderLauncher.Core;

public static class ForgeVersions
{
	public const string PromotionsUrl = "https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json";

	public const string MetadataUrl = "https://maven.minecraftforge.net/net/minecraftforge/forge/maven-metadata.xml";

	public static string InstallerUrl(string artifactVersion)
	{
		return $"https://maven.minecraftforge.net/net/minecraftforge/forge/{artifactVersion}/forge-{artifactVersion}-installer.jar";
	}

	public static string? PromoBuild(string promotionsJson, string minecraftVersion)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(promotionsJson);
		if (!jsonDocument.RootElement.TryGetProperty("promos", out var value))
		{
			return null;
		}
		if (value.TryGetProperty(minecraftVersion + "-latest", out var value2))
		{
			return value2.GetString();
		}
		if (value.TryGetProperty(minecraftVersion + "-recommended", out var value3))
		{
			return value3.GetString();
		}
		return null;
	}

	public static string? FindArtifactVersion(string mavenMetadataXml, string minecraftVersion, string forgeBuild)
	{
		string text = minecraftVersion + "-" + forgeBuild;
		string text2 = null;
		foreach (string item in from node in XDocument.Parse(mavenMetadataXml).Descendants("version")
			select node.Value.Trim())
		{
			if (string.Equals(item, text, StringComparison.Ordinal))
			{
				return item;
			}
			if (item.StartsWith(text + "-", StringComparison.Ordinal) && text2 == null)
			{
				text2 = item;
			}
		}
		return text2;
	}
}
