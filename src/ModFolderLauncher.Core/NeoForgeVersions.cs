using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModFolderLauncher.Core;

public static class NeoForgeVersions
{
	public const string MetadataUrl = "https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml";

	public static string InstallerUrl(string version)
	{
		return $"https://maven.neoforged.net/releases/net/neoforged/neoforge/{version}/neoforge-{version}-installer.jar";
	}

	public static string? InferMinecraftVersion(string neoForgeVersion)
	{
		if (string.IsNullOrWhiteSpace(neoForgeVersion))
		{
			return null;
		}
		Match match = Regex.Match(neoForgeVersion, "^0\\.(\\d+w\\d+[a-z0-9]+)\\.", RegexOptions.IgnoreCase);
		if (match.Success)
		{
			return match.Groups[1].Value;
		}
		string[] array = neoForgeVersion.Split('-', '+')[0].Split('.');
		if (array.Any((string piece) => !int.TryParse(piece, NumberStyles.None, CultureInfo.InvariantCulture, out var _)))
		{
			return null;
		}
		if (array.Length == 3)
		{
			if (!(array[1] == "0"))
			{
				return "1." + array[0] + "." + array[1];
			}
			return "1." + array[0];
		}
		if (array.Length == 4)
		{
			if (!(array[2] == "0"))
			{
				return $"{array[0]}.{array[1]}.{array[2]}";
			}
			return array[0] + "." + array[1];
		}
		return null;
	}

	public static IReadOnlyList<string> ReadVersions(string mavenMetadataXml)
	{
		return (from node in XDocument.Parse(mavenMetadataXml).Descendants("version")
			select node.Value.Trim() into version
			where version.Length > 0
			select version).ToList();
	}

	public static string? LatestForMinecraft(string mavenMetadataXml, string minecraftVersion)
	{
		string minecraftVersion2 = minecraftVersion;
		var list = (from version in ReadVersions(mavenMetadataXml)
			select new
			{
				Version = version,
				Minecraft = InferMinecraftVersion(version),
				Stable = IsStable(version)
			} into item
			where item.Minecraft != null && string.Equals(item.Minecraft, minecraftVersion2, StringComparison.OrdinalIgnoreCase)
			select item).ToList();
		var source = list.Any(item => item.Stable) ? list.Where(item => item.Stable) : list.AsEnumerable();
		return (from item in source.OrderByDescending(item => item.Version, Comparer<string>.Create(MinecraftVersions.CompareNumeric))
			select item.Version).FirstOrDefault();
	}

	public static bool IsStable(string version)
	{
		if (!version.Contains("-beta", StringComparison.OrdinalIgnoreCase) && !version.Contains("-alpha", StringComparison.OrdinalIgnoreCase) && !version.Contains("snapshot", StringComparison.OrdinalIgnoreCase))
		{
			return !version.Contains('+', StringComparison.Ordinal);
		}
		return false;
	}
}
