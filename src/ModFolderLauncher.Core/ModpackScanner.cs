using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ModFolderLauncher.Core;

public static class ModpackScanner
{
	private enum ModIdList
	{
		Provided,
		Required,
		Incompatible
	}

	private sealed record JarHit(string Path, ModMetadata? Metadata);

	private static readonly HashSet<string> SkippedDirectoryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"Minecraft Server", "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin", "System Volume Information", "Recovery", "PerfLogs", "Windows.old",
		"AppData", "Application Data", "WindowsApps", "node_modules", ".git", ".svn", ".hg", ".minecraft", "ModFolderLauncher", ".m2",
		".gradle", ".nuget", ".cache", "WinSxS"
	};

	public static ModpackScanResult Scan(IEnumerable<string> roots, ScanSettings? settings = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default(CancellationToken))
	{
		if ((object)settings == null)
		{
			settings = new ScanSettings();
		}
		int maxDepth = Math.Clamp(settings.MaxDepth, 1, 20);
		List<string> list = new List<string>();
		Dictionary<string, List<JarHit>> dictionary = new Dictionary<string, List<JarHit>>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string root in roots)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (string.IsNullOrWhiteSpace(root))
			{
				continue;
			}
			string fullPath;
			try
			{
				fullPath = Path.GetFullPath(root);
			}
			catch (Exception ex) when (((ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) ? 1 : 0) != 0)
			{
				list.Add("Skipped root '" + root + "': " + ex.Message);
				continue;
			}
			if (hashSet.Add(fullPath))
			{
				if (!Directory.Exists(fullPath))
				{
					list.Add("Root not found: " + fullPath);
					continue;
				}
				int visited = 0;
				Walk(fullPath, fullPath, 0, maxDepth, dictionary, list, ref visited, progress, cancellationToken);
			}
		}
		List<ModpackFolder> list2 = new List<ModpackFolder>();
		foreach (KeyValuePair<string, List<JarHit>> item in dictionary)
		{
			item.Deconstruct(out var key, out var value);
			string path = key;
			List<JarHit> hits = (from @group in value.GroupBy<JarHit, string>((JarHit hit) => hit.Path, StringComparer.OrdinalIgnoreCase)
				select @group.First()).ToList();
			ModpackFolder modpackFolder = BuildFolder(path, hits);
			if (modpackFolder != null)
			{
				list2.Add(modpackFolder);
			}
		}
		list2.Sort((ModpackFolder a, ModpackFolder b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		return new ModpackScanResult(list2, list);
	}

	public static ModpackFolder? AnalyzeFolder(string packPath, CancellationToken cancellationToken = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(packPath) || !Directory.Exists(packPath))
		{
			return null;
		}
		if (IsSkippedDirectory(Path.GetFileName(packPath)))
		{
			return null;
		}
		List<JarHit> hits = new List<JarHit>();
		CollectUnder(Path.GetFullPath(packPath), hits, 0, 12, cancellationToken);
		return BuildFolder(packPath, hits);
	}

	private static void Walk(string directory, string scanRoot, int depth, int maxDepth, Dictionary<string, List<JarHit>> groups, List<string> warnings, ref int visited, IProgress<string>? progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (depth > maxDepth)
		{
			return;
		}
		visited++;
		if (visited % 40 == 0)
		{
			progress?.Report(directory);
		}
		foreach (string item in EnumerateFiles(directory, "*.jar", warnings))
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (ServerJars.IsServerJar(item))
			{
				continue;
			}
			ModMetadata metadata = null;
			try
			{
				metadata = ModMetadataReader.Read(item);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) ? 1 : 0) != 0)
			{
				warnings.Add("Could not read " + item + ": " + ex.Message);
			}
			string text = PackRoot(item, scanRoot);
			if (text != null && !IsExcludedPath(text))
			{
				if (!groups.TryGetValue(text, out List<JarHit> value))
				{
					value = (groups[text] = new List<JarHit>());
				}
				value.Add(new JarHit(item, metadata));
			}
		}
		if (depth == maxDepth)
		{
			return;
		}
		foreach (string item2 in EnumerateDirectories(directory, warnings))
		{
			if (!IsSkippedDirectory(Path.GetFileName(item2)))
			{
				Walk(item2, scanRoot, depth + 1, maxDepth, groups, warnings, ref visited, progress, cancellationToken);
			}
		}
	}

	private static void CollectUnder(string directory, List<JarHit> hits, int depth, int maxDepth, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (depth > maxDepth)
		{
			return;
		}
		List<string> warnings = new List<string>();
		foreach (string item in EnumerateFiles(directory, "*.jar", warnings))
		{
			if (!ServerJars.IsServerJar(item))
			{
				hits.Add(new JarHit(item, ModMetadataReader.Read(item)));
			}
		}
		if (depth == maxDepth)
		{
			return;
		}
		foreach (string item2 in EnumerateDirectories(directory, warnings))
		{
			if (!IsSkippedDirectory(Path.GetFileName(item2)))
			{
				CollectUnder(item2, hits, depth + 1, maxDepth, cancellationToken);
			}
		}
	}

	private static ModpackFolder? BuildFolder(string path, List<JarHit> hits)
	{
		string text = PathSafety.Full(path);
		List<JarHit> list = (from @group in hits.GroupBy<JarHit, string>((JarHit hit) => hit.Path, StringComparer.OrdinalIgnoreCase)
			select @group.First()).ToList();
		List<JarHit> list2 = new List<JarHit>();
		List<OptionalMod> list3 = new List<OptionalMod>();
		foreach (JarHit item3 in list)
		{
			if (IsInOptionalFolder(item3.Path, text))
			{
				list3.Add(new OptionalMod(PathSafety.Full(item3.Path), OptionalDisplayName(item3.Metadata, item3.Path), CleanId(item3.Metadata?.ModId), IdsOf(item3.Metadata, ModIdList.Provided), IdsOf(item3.Metadata, ModIdList.Required), IdsOf(item3.Metadata, ModIdList.Incompatible)));
			}
			else
			{
				list2.Add(item3);
			}
		}
		List<JarHit> list4 = list2.Where((JarHit hit) => hit.Metadata != null).ToList();
		if (list4.Count == 0)
		{
			return null;
		}
		(ModLoaderKind Loader, string? MinecraftVersion) tuple = ModMetadataReader.Aggregate(list4.Select((JarHit hit) => hit.Metadata));
		ModLoaderKind item = tuple.Loader;
		string item2 = tuple.MinecraftVersion;
		List<string> jarsToMirror = list2.Select((JarHit hit) => hit.Path).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
		list3.Sort(delegate(OptionalMod left, OptionalMod right)
		{
			int num = string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
			return (num == 0) ? string.Compare(left.Path, right.Path, StringComparison.OrdinalIgnoreCase) : num;
		});
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (JarHit item4 in list2)
		{
			foreach (string item5 in IdsOf(item4.Metadata, ModIdList.Provided))
			{
				hashSet.Add(item5);
			}
			foreach (string item6 in IdsOf(item4.Metadata, ModIdList.Incompatible))
			{
				hashSet2.Add(item6);
			}
		}
		return new ModpackFolder(Path.GetFileName(text), text, list4.Count, item, item2, jarsToMirror, list3, hashSet.OrderBy<string, string>((string id) => id, StringComparer.OrdinalIgnoreCase).ToList(), hashSet2.OrderBy<string, string>((string id) => id, StringComparer.OrdinalIgnoreCase).ToList());
	}

	private static string? CleanId(string? id)
	{
		if (!string.IsNullOrWhiteSpace(id))
		{
			return id.Trim();
		}
		return null;
	}

	private static IReadOnlyList<string> IdsOf(ModMetadata? metadata, ModIdList kind)
	{
		List<string> list = new List<string>();
		if (metadata == null)
		{
			return list;
		}
		if (kind == ModIdList.Provided)
		{
			AddId(list, metadata.ModId);
		}
		IReadOnlyList<string> readOnlyList = kind switch
		{
			ModIdList.Provided => metadata.ProvidedModIds, 
			ModIdList.Required => metadata.RequiredModIds, 
			_ => metadata.IncompatibleModIds, 
		};
		if (readOnlyList != null)
		{
			foreach (string item in readOnlyList)
			{
				AddId(list, item);
			}
		}
		return list;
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

	internal static bool IsInOptionalFolder(string jarPath, string packPath)
	{
		string[] array = Path.GetRelativePath(packPath, jarPath).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		for (int i = 0; i < array.Length; i++)
		{
			if (string.Equals(array[i], "optional", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static string OptionalDisplayName(ModMetadata? metadata, string jarPath)
	{
		if (!string.IsNullOrWhiteSpace(metadata?.DisplayName))
		{
			return metadata.DisplayName.Trim();
		}
		if (!string.IsNullOrWhiteSpace(metadata?.ModId))
		{
			return metadata.ModId.Trim();
		}
		return Path.GetFileNameWithoutExtension(jarPath);
	}

	internal static string? PackRoot(string jarPath, string scanRoot)
	{
		string text = FindPackRoot(jarPath, scanRoot);
		if (text == null)
		{
			return null;
		}
		return LiftOutOfOptional(text, scanRoot);
	}

	private static string? LiftOutOfOptional(string pack, string scanRoot)
	{
		string text = pack;
		while (!string.IsNullOrEmpty(text) && PathSafety.IsStrictChild(text, scanRoot))
		{
			if (string.Equals(Path.GetFileName(text), "optional", StringComparison.OrdinalIgnoreCase))
			{
				string directoryName = Path.GetDirectoryName(text);
				if (!string.IsNullOrEmpty(directoryName) && PathSafety.IsStrictChild(directoryName, scanRoot))
				{
					return PathSafety.Full(directoryName);
				}
				if (PathSafety.Same(pack, text))
				{
					return null;
				}
				return pack;
			}
			text = Path.GetDirectoryName(text);
		}
		return pack;
	}

	private static string? FindPackRoot(string jarPath, string scanRoot)
	{
		string directoryName = Path.GetDirectoryName(jarPath);
		if (string.IsNullOrEmpty(directoryName))
		{
			return null;
		}
		string text = directoryName;
		while (!string.IsNullOrEmpty(text) && (PathSafety.IsStrictChild(text, scanRoot) || PathSafety.Same(text, scanRoot)))
		{
			if (string.Equals(Path.GetFileName(text), "mods", StringComparison.OrdinalIgnoreCase))
			{
				if (PathSafety.Same(text, scanRoot))
				{
					return PathSafety.Full(scanRoot);
				}
				string directoryName2 = Path.GetDirectoryName(text);
				if (string.IsNullOrEmpty(directoryName2))
				{
					return null;
				}
				if (PathSafety.IsStrictChild(directoryName2, scanRoot) || PathSafety.Same(directoryName2, scanRoot))
				{
					return PathSafety.Full(directoryName2);
				}
				return null;
			}
			if (PathSafety.Same(text, scanRoot))
			{
				break;
			}
			text = Path.GetDirectoryName(text);
		}
		text = directoryName;
		for (int i = 0; i < 6; i++)
		{
			if (string.IsNullOrEmpty(text))
			{
				break;
			}
			if (!PathSafety.IsStrictChild(text, scanRoot))
			{
				break;
			}
			if (Directory.Exists(Path.Combine(text, "mods")))
			{
				return PathSafety.Full(text);
			}
			string directoryName3 = Path.GetDirectoryName(text);
			if (string.IsNullOrEmpty(directoryName3) || !PathSafety.IsStrictChild(directoryName3, scanRoot))
			{
				break;
			}
			text = directoryName3;
		}
		if (PathSafety.Same(directoryName, scanRoot) || PathSafety.IsStrictChild(directoryName, scanRoot))
		{
			return PathSafety.Full(directoryName);
		}
		return null;
	}

	private static bool IsExcludedPath(string path)
	{
		string[] array = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		for (int i = 0; i < array.Length; i++)
		{
			if (IsSkippedDirectory(array[i]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsSkippedDirectory(string name)
	{
		if (!name.StartsWith('$'))
		{
			return SkippedDirectoryNames.Contains(name);
		}
		return true;
	}

	private static List<string> EnumerateFiles(string directory, string pattern, List<string> warnings)
	{
		try
		{
			return Directory.EnumerateFiles(directory, pattern, FileOptions()).ToList();
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			warnings.Add("Skipped files in " + directory + ": " + ex.Message);
			return new List<string>();
		}
	}

	private static List<string> EnumerateDirectories(string directory, List<string> warnings)
	{
		try
		{
			return Directory.EnumerateDirectories(directory, "*", FileOptions()).ToList();
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			warnings.Add("Skipped " + directory + ": " + ex.Message);
			return new List<string>();
		}
	}

	private static EnumerationOptions FileOptions()
	{
		return new EnumerationOptions
		{
			IgnoreInaccessible = true,
			RecurseSubdirectories = false,
			AttributesToSkip = FileAttributes.ReparsePoint,
			ReturnSpecialDirectories = false
		};
	}
}
