using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;

namespace ModFolderLauncher.Core;

public static class ModMetadataReader
{
	private static readonly string[] EntryPriority = new string[4] { "META-INF/neoforge.mods.toml", "META-INF/mods.toml", "fabric.mod.json", "mcmod.info" };

	public static ModMetadata? Read(string jarPath)
	{
		try
		{
			using FileStream jarStream = File.OpenRead(jarPath);
			return Read(jarStream);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static ModMetadata? Read(Stream jarStream)
	{
		return Read(jarStream, 0);
	}

	private static ModMetadata? Read(Stream jarStream, int nestedDepth)
	{
		ModMetadata modMetadata2;
		try
		{
			using ZipArchive zipArchive = new ZipArchive(jarStream, ZipArchiveMode.Read, leaveOpen: true);
			ModMetadata modMetadata = null;
			string[] entryPriority = EntryPriority;
			foreach (string text in entryPriority)
			{
				ZipArchiveEntry zipArchiveEntry = FindEntry(zipArchive, text);
				if (zipArchiveEntry == null)
				{
					continue;
				}
				using StreamReader streamReader = new StreamReader(zipArchiveEntry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
				string text2 = streamReader.ReadToEnd();
				modMetadata2 = text switch
				{
					"META-INF/neoforge.mods.toml" => ReadToml(text2, neoforgeFile: true), 
					"META-INF/mods.toml" => ReadToml(text2, neoforgeFile: false), 
					"fabric.mod.json" => ReadFabric(text2), 
					"mcmod.info" => ReadMcModInfo(text2), 
					_ => null, 
				};
				modMetadata = modMetadata2;
				if (modMetadata != null)
				{
					break;
				}
			}
			if (modMetadata == null || nestedDepth >= 2)
			{
				modMetadata2 = modMetadata;
			}
			else
			{
				HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				AddIds(hashSet, modMetadata.ProvidedModIds);
				AddIds(hashSet2, modMetadata.IncompatibleModIds);
				if (!string.IsNullOrWhiteSpace(modMetadata.ModId))
				{
					hashSet.Add(modMetadata.ModId.Trim());
				}
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					if (!IsEmbeddedModJar(entry.FullName))
					{
						continue;
					}
					try
					{
						using Stream stream = entry.Open();
						using MemoryStream memoryStream = new MemoryStream();
						stream.CopyTo(memoryStream);
						memoryStream.Position = 0L;
						ModMetadata modMetadata3 = Read(memoryStream, nestedDepth + 1);
						AddIds(hashSet, modMetadata3?.ProvidedModIds);
						AddIds(hashSet2, modMetadata3?.IncompatibleModIds);
						if (!string.IsNullOrWhiteSpace(modMetadata3?.ModId))
						{
							hashSet.Add(modMetadata3.ModId.Trim());
						}
					}
					catch (Exception ex) when (((ex is InvalidDataException || ex is IOException || ex is NotSupportedException) ? 1 : 0) != 0)
					{
					}
				}
				modMetadata2 = modMetadata with
				{
					ProvidedModIds = hashSet.OrderBy<string, string>((string id) => id, StringComparer.OrdinalIgnoreCase).ToList(),
					IncompatibleModIds = hashSet2.OrderBy<string, string>((string id) => id, StringComparer.OrdinalIgnoreCase).ToList()
				};
			}
		}
		catch (InvalidDataException)
		{
			modMetadata2 = null;
		}
		return modMetadata2;
	}

	public static ModMetadata? ReadToml(string text, bool neoforgeFile)
	{
		try
		{
			TomlTable tomlTable = Toml.ToModel(text);
			string text2 = FindTomlMinecraftRange(tomlTable);
			object value;
			string modLoader = (tomlTable.TryGetValue("modLoader", out value) ? (value as string) : null);
			string modId = FirstModId(tomlTable);
			return new ModMetadata(ClassifyToml(neoforgeFile, modLoader, tomlTable), MinecraftVersions.Parse(text2), text2, modId, FirstDisplayName(tomlTable), RequiredTomlDependencies(tomlTable), AllModIds(tomlTable), IncompatibleTomlDependencies(tomlTable));
		}
		catch (TomlException)
		{
			return FallbackToml(text, neoforgeFile);
		}
	}

	public static ModMetadata? ReadFabric(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			JsonElement value;
			string modId = (rootElement.TryGetProperty("id", out value) ? value.GetString() : null);
			string text = FindFabricMinecraftRange(rootElement);
			JsonElement value2;
			string text2 = (rootElement.TryGetProperty("name", out value2) ? value2.GetString() : null);
			return new ModMetadata(ModLoaderKind.Fabric, MinecraftVersions.Parse(text), text, modId, Clean(text2), RequiredFabricDependencies(rootElement), FabricProvidedIds(rootElement, modId), IncompatibleFabricIds(rootElement));
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static ModMetadata? ReadMcModInfo(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			JsonElement.ArrayEnumerator arrayEnumerator;
			if (rootElement.ValueKind == JsonValueKind.Array)
			{
				arrayEnumerator = rootElement.EnumerateArray();
			}
			else
			{
				if (rootElement.ValueKind != JsonValueKind.Object || !rootElement.TryGetProperty("modList", out var value) || value.ValueKind != JsonValueKind.Array)
				{
					if (rootElement.ValueKind == JsonValueKind.Object)
					{
						return FromMcModElement(rootElement);
					}
					return null;
				}
				arrayEnumerator = value.EnumerateArray();
			}
			ModMetadata modMetadata = null;
			foreach (JsonElement item in arrayEnumerator)
			{
				ModMetadata modMetadata2 = FromMcModElement(item);
				if (!(modMetadata2 == null))
				{
					if (modMetadata2.MinecraftVersion != null)
					{
						return modMetadata2;
					}
					if ((object)modMetadata == null)
					{
						modMetadata = modMetadata2;
					}
				}
			}
			return modMetadata;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static (ModLoaderKind Loader, string? MinecraftVersion) Aggregate(IEnumerable<ModMetadata> metadata)
	{
		List<ModMetadata> list = metadata.Where((ModMetadata item) => item.Loader != ModLoaderKind.Unknown).ToList();
		if (list.Count == 0)
		{
			return (Loader: ModLoaderKind.Unknown, MinecraftVersion: null);
		}
		ModLoaderKind loader = (from item in list
			group item by item.Loader into @group
			orderby @group.Count() descending, LoaderTieBreak(@group.Key)
			select @group).First().Key;
		string item2 = (from @group in list.Where((ModMetadata item) => item.Loader == loader && !string.IsNullOrWhiteSpace(item.MinecraftVersion)).GroupBy<ModMetadata, string>((ModMetadata item) => item.MinecraftVersion, StringComparer.OrdinalIgnoreCase)
			orderby @group.Count() descending, @group.Key.Count((char ch) => ch == '.') descending
			select @group.Key).FirstOrDefault();
		return (Loader: loader, MinecraftVersion: item2);
	}

	private static ModMetadata? FromMcModElement(JsonElement item)
	{
		if (item.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		JsonElement value;
		string modId = (item.TryGetProperty("modid", out value) ? value.GetString() : null);
		JsonElement value2;
		string text = (item.TryGetProperty("mcversion", out value2) ? value2.GetString() : null);
		string text2 = MinecraftVersions.Parse(text) ?? (string.IsNullOrWhiteSpace(text) ? null : text.Trim());
		ModLoaderKind loader = ((text2 == null) ? ModLoaderKind.LegacyForge : LoaderForMcModInfo(text2));
		JsonElement value3;
		string text3 = (item.TryGetProperty("name", out value3) ? value3.GetString() : null);
		return new ModMetadata(loader, text2, text, modId, Clean(text3));
	}

	public static ModLoaderKind LoaderForMcModInfo(string minecraftVersion)
	{
		if (MinecraftVersions.TryCompare(minecraftVersion, "1.12", out var comparison) && comparison < 0)
		{
			return ModLoaderKind.LegacyForge;
		}
		return ModLoaderKind.Forge;
	}

	private static ModLoaderKind ClassifyToml(bool neoforgeFile, string? modLoader, TomlTable model)
	{
		if (neoforgeFile)
		{
			return ModLoaderKind.NeoForge;
		}
		if (modLoader != null && modLoader.Contains("neoforge", StringComparison.OrdinalIgnoreCase))
		{
			return ModLoaderKind.NeoForge;
		}
		if (HasDependency(model, "neoforge"))
		{
			return ModLoaderKind.NeoForge;
		}
		return ModLoaderKind.Forge;
	}

	private static bool HasDependency(TomlTable model, string modId)
	{
		if (!model.TryGetValue("dependencies", out object value) || !(value is TomlTable tomlTable))
		{
			return false;
		}
		foreach (object value3 in tomlTable.Values)
		{
			if (!(value3 is TomlTableArray tomlTableArray))
			{
				continue;
			}
			foreach (TomlTable item in tomlTableArray)
			{
				if (item.TryGetValue("modId", out object value2) && value2 is string a && string.Equals(a, modId, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static string? FindTomlMinecraftRange(TomlTable model)
	{
		if (!model.TryGetValue("dependencies", out object value) || !(value is TomlTable tomlTable))
		{
			return null;
		}
		foreach (object value6 in tomlTable.Values)
		{
			object value5;
			if (value6 is TomlTableArray tomlTableArray)
			{
				foreach (TomlTable item in tomlTableArray)
				{
					if (item.TryGetValue("modId", out object value2) && value2 is string a && string.Equals(a, "minecraft", StringComparison.OrdinalIgnoreCase))
					{
						if (item.TryGetValue("versionRange", out object value3) && value3 is string result)
						{
							return result;
						}
						if (item.TryGetValue("version", out object value4) && value4 is string result2)
						{
							return result2;
						}
					}
				}
			}
			else if (value6 is TomlTable tomlTable2 && tomlTable2.TryGetValue("minecraft", out value5) && value5 is string result3)
			{
				return result3;
			}
		}
		return null;
	}

	private static string? FirstModId(TomlTable model)
	{
		if (model.TryGetValue("mods", out object value) && value is TomlTableArray { Count: >0 } tomlTableArray && tomlTableArray[0].TryGetValue("modId", out object value2) && value2 is string result)
		{
			return result;
		}
		return null;
	}

	private static List<string> AllModIds(TomlTable model)
	{
		List<string> list = new List<string>();
		if (model.TryGetValue("mods", out object value) && value is TomlTableArray tomlTableArray)
		{
			foreach (TomlTable item in tomlTableArray)
			{
				if (item.TryGetValue("modId", out object value2) && value2 is string id)
				{
					AddId(list, id);
				}
			}
		}
		return list;
	}

	private static List<string> RequiredTomlDependencies(TomlTable model)
	{
		List<string> list = new List<string>();
		if (!model.TryGetValue("dependencies", out object value) || !(value is TomlTable tomlTable))
		{
			return list;
		}
		foreach (object value2 in tomlTable.Values)
		{
			if (value2 is TomlTableArray tomlTableArray)
			{
				foreach (TomlTable item in tomlTableArray)
				{
					AddRequiredTomlEntry(list, item);
				}
			}
			else if (value2 is TomlTable tomlTable2 && tomlTable2.ContainsKey("modId"))
			{
				AddRequiredTomlEntry(list, tomlTable2);
			}
		}
		return list;
	}

	private static void AddRequiredTomlEntry(List<string> ids, TomlTable entry)
	{
		if (entry.TryGetValue("modId", out object value) && value is string id && IsRequiredTomlDependency(entry))
		{
			AddId(ids, id);
		}
	}

	private static bool IsRequiredTomlDependency(TomlTable entry)
	{
		if (entry.TryGetValue("type", out object value) && value is string text && !string.IsNullOrWhiteSpace(text))
		{
			return text.Equals("required", StringComparison.OrdinalIgnoreCase);
		}
		if (!entry.TryGetValue("mandatory", out object value2))
		{
			return false;
		}
		object obj = value2;
		if (!(obj is bool result))
		{
			if (obj is string value3 && bool.TryParse(value3, out var result2))
			{
				return result2;
			}
			return false;
		}
		return result;
	}

	private static List<string> IncompatibleTomlDependencies(TomlTable model)
	{
		List<string> list = new List<string>();
		if (!model.TryGetValue("dependencies", out object value) || !(value is TomlTable tomlTable))
		{
			return list;
		}
		foreach (object value2 in tomlTable.Values)
		{
			if (value2 is TomlTableArray tomlTableArray)
			{
				foreach (TomlTable item in tomlTableArray)
				{
					AddIncompatibleTomlEntry(list, item);
				}
			}
			else if (value2 is TomlTable tomlTable2 && tomlTable2.ContainsKey("modId"))
			{
				AddIncompatibleTomlEntry(list, tomlTable2);
			}
		}
		return list;
	}

	private static void AddIncompatibleTomlEntry(List<string> ids, TomlTable entry)
	{
		if (entry.TryGetValue("modId", out object value) && value is string id && entry.TryGetValue("type", out object value2) && value2 is string text && text.Equals("incompatible", StringComparison.OrdinalIgnoreCase))
		{
			AddId(ids, id);
		}
	}

	private static List<string> RequiredFabricDependencies(JsonElement root)
	{
		List<string> list = new List<string>();
		if (root.TryGetProperty("depends", out var value))
		{
			AddFabricIds(list, value);
		}
		return list;
	}

	private static List<string> IncompatibleFabricIds(JsonElement root)
	{
		List<string> list = new List<string>();
		if (root.TryGetProperty("breaks", out var value))
		{
			AddFabricIds(list, value);
		}
		if (root.TryGetProperty("conflicts", out var value2))
		{
			AddFabricIds(list, value2);
		}
		return list;
	}

	private static void AddFabricIds(List<string> ids, JsonElement element)
	{
		if (element.ValueKind == JsonValueKind.Object)
		{
			foreach (JsonProperty item in element.EnumerateObject())
			{
				AddId(ids, item.Name);
			}
			return;
		}
		if (element.ValueKind != JsonValueKind.Array)
		{
			return;
		}
		foreach (JsonElement item2 in element.EnumerateArray())
		{
			if (item2.ValueKind == JsonValueKind.String)
			{
				AddId(ids, item2.GetString());
			}
			else if (item2.ValueKind == JsonValueKind.Object)
			{
				JsonElement value2;
				if (item2.TryGetProperty("modId", out var value))
				{
					AddId(ids, value.GetString());
				}
				else if (item2.TryGetProperty("id", out value2))
				{
					AddId(ids, value2.GetString());
				}
			}
		}
	}

	private static List<string> FabricProvidedIds(JsonElement root, string? modId)
	{
		List<string> list = new List<string>();
		AddId(list, modId);
		if (root.TryGetProperty("provides", out var value) && value.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item in value.EnumerateArray())
			{
				if (item.ValueKind == JsonValueKind.String)
				{
					AddId(list, item.GetString());
				}
			}
		}
		return list;
	}

	private static void AddIds(ISet<string> target, IEnumerable<string>? ids)
	{
		if (ids == null)
		{
			return;
		}
		foreach (string id in ids)
		{
			if (!string.IsNullOrWhiteSpace(id))
			{
				target.Add(id.Trim());
			}
		}
	}

	private static void AddId(List<string> ids, string? id)
	{
		if (!string.IsNullOrWhiteSpace(id))
		{
			string trimmed = id.Trim();
			if (!ids.Any((string existing) => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)))
			{
				ids.Add(trimmed);
			}
		}
	}

	private static bool IsEmbeddedModJar(string fullName)
	{
		string text = fullName.Replace('\\', '/');
		if (!text.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (!text.StartsWith("META-INF/jarjar/", StringComparison.OrdinalIgnoreCase))
		{
			return text.StartsWith("META-INF/jars/", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static string? FirstDisplayName(TomlTable model)
	{
		if (model.TryGetValue("mods", out object value) && value is TomlTableArray { Count: >0 } tomlTableArray && tomlTableArray[0].TryGetValue("displayName", out object value2) && value2 is string text)
		{
			return Clean(text);
		}
		return null;
	}

	private static string? Clean(string? text)
	{
		if (!string.IsNullOrWhiteSpace(text))
		{
			return text.Trim();
		}
		return null;
	}

	private static string? FindFabricMinecraftRange(JsonElement root)
	{
		if (!root.TryGetProperty("depends", out var value))
		{
			return null;
		}
		if (value.ValueKind == JsonValueKind.Object)
		{
			if (!value.TryGetProperty("minecraft", out var value2))
			{
				return null;
			}
			return JsonVersion(value2);
		}
		if (value.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item in value.EnumerateArray())
			{
				if (item.ValueKind == JsonValueKind.Object && string.Equals(item.TryGetProperty("modId", out var value3) ? value3.GetString() : null, "minecraft", StringComparison.OrdinalIgnoreCase))
				{
					if (item.TryGetProperty("versionRange", out var value4))
					{
						return JsonVersion(value4);
					}
					if (item.TryGetProperty("version", out var value5))
					{
						return JsonVersion(value5);
					}
				}
			}
		}
		return null;
	}

	private static string? JsonVersion(JsonElement element)
	{
		switch (element.ValueKind)
		{
		case JsonValueKind.String:
			return element.GetString();
		case JsonValueKind.Array:
		{
			string text = null;
			{
				foreach (JsonElement item in element.EnumerateArray())
				{
					string text2 = ((item.ValueKind == JsonValueKind.String) ? item.GetString() : null);
					string text3 = MinecraftVersions.Parse(text2);
					if (text3 != null && (text == null || text3.Count((char ch) => ch == '.') > text.Count((char ch) => ch == '.')))
					{
						text = text2;
					}
				}
				return text;
			}
		}
		default:
			return null;
		}
	}

	private static ModMetadata? FallbackToml(string text, bool neoforgeFile)
	{
		string text2 = FindMinecraftRangeByRegex(text);
		string value = Regex.Match(text, "modLoader\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase).Groups[1].Value;
		bool num = neoforgeFile || value.Contains("neoforge", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(text, "modId\\s*=\\s*[\"']neoforge[\"']", RegexOptions.IgnoreCase);
		Match match = Regex.Match(text, "\\[\\[mods\\]\\][\\s\\S]{0,400}?modId\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
		Match match2 = Regex.Match(text, "\\[\\[mods\\]\\][\\s\\S]{0,600}?displayName\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
		return new ModMetadata(num ? ModLoaderKind.NeoForge : ModLoaderKind.Forge, MinecraftVersions.Parse(text2), text2, match.Success ? match.Groups[1].Value : null, match2.Success ? match2.Groups[1].Value.Trim() : null);
	}

	private static string? FindMinecraftRangeByRegex(string text)
	{
		foreach (Match item in Regex.Matches(text, "modId\\s*=\\s*[\"']minecraft[\"']", RegexOptions.IgnoreCase))
		{
			int length = Math.Min(400, text.Length - item.Index);
			Match match2 = Regex.Match(text.Substring(item.Index, length), "versionRange\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
			if (match2.Success)
			{
				return match2.Groups[1].Value;
			}
		}
		return null;
	}

	private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
	{
		foreach (ZipArchiveEntry entry in archive.Entries)
		{
			if (string.Equals(entry.FullName.Replace('\\', '/'), path, StringComparison.OrdinalIgnoreCase))
			{
				return entry;
			}
		}
		return null;
	}

	private static int LoaderTieBreak(ModLoaderKind kind)
	{
		return kind switch
		{
			ModLoaderKind.NeoForge => 0, 
			ModLoaderKind.Forge => 1, 
			ModLoaderKind.Fabric => 2, 
			ModLoaderKind.LegacyForge => 3, 
			_ => 9, 
		};
	}
}
