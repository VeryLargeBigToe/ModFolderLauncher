using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModFolderLauncher.Core;

public sealed class LauncherSettings
{
	public List<string> ScanRoots { get; set; } = new List<string>();


	public string JavaArgs { get; set; } = "";


	public int? DefaultRamGb { get; set; }

	public Dictionary<string, int> FolderRamGb { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);


	public Dictionary<string, List<string>> OptionalMods { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);


	public string? LastUsedFolder { get; set; }

	public string? JavaPath { get; set; }

	public int MaxScanDepth { get; set; } = 8;


	public void Normalize()
	{
		ScanRoots = (from root in ScanRoots ?? new List<string>()
			select root.Trim().Trim('"') into root
			where root.Length > 0
			select root).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
		if (!DefaultRamGb.HasValue)
		{
			DefaultRamGb = JavaMemoryArgs.ReadXmxGigabytes(JavaArgs).GetValueOrDefault(8);
		}
		DefaultRamGb = Math.Clamp(DefaultRamGb.Value, 2, 512);
		JavaArgs = JavaMemoryArgs.WithoutMemory(JavaArgs);
		FolderRamGb = new Dictionary<string, int>(FolderRamGb ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
		foreach (string item in FolderRamGb.Keys.ToList())
		{
			if (string.IsNullOrWhiteSpace(item))
			{
				FolderRamGb.Remove(item);
			}
			else
			{
				FolderRamGb[item] = Math.Clamp(FolderRamGb[item], 2, 512);
			}
		}
		OptionalMods = new Dictionary<string, List<string>>(OptionalMods ?? new Dictionary<string, List<string>>(), StringComparer.OrdinalIgnoreCase);
		foreach (string item2 in OptionalMods.Keys.ToList())
		{
			if (string.IsNullOrWhiteSpace(item2))
			{
				OptionalMods.Remove(item2);
				continue;
			}
			List<string> list = (from path in (OptionalMods[item2] ?? new List<string>()).Select(TryFullPath)
				where path != null
				select (path)).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
			if (list.Count == 0)
			{
				OptionalMods.Remove(item2);
			}
			else
			{
				OptionalMods[item2] = list;
			}
		}
		if (!string.IsNullOrWhiteSpace(JavaPath))
		{
			JavaPath = JavaPath.Trim();
		}
		MaxScanDepth = Math.Clamp(MaxScanDepth, 1, 20);
	}

	public int RamFor(string? folderPath)
	{
		if (!string.IsNullOrWhiteSpace(folderPath) && FolderRamGb.TryGetValue(folderPath, out var value))
		{
			return value;
		}
		return DefaultRamGb.GetValueOrDefault(8);
	}

	public bool HasFolderRam(string folderPath)
	{
		if (!string.IsNullOrWhiteSpace(folderPath))
		{
			return FolderRamGb.ContainsKey(folderPath);
		}
		return false;
	}

	public void SetFolderRam(string folderPath, int ramGb)
	{
		FolderRamGb[folderPath] = Math.Clamp(ramGb, 2, 512);
	}

	public void ClearFolderRam(string folderPath)
	{
		if (!string.IsNullOrWhiteSpace(folderPath))
		{
			FolderRamGb.Remove(folderPath);
		}
	}

	public IReadOnlyList<string> OptionalModsFor(string? folderPath)
	{
		if (!string.IsNullOrWhiteSpace(folderPath) && OptionalMods.TryGetValue(folderPath, out List<string> value))
		{
			return value;
		}
		return Array.Empty<string>();
	}

	public void SetEnabledOptionalMods(string folderPath, IEnumerable<string> enabledPaths)
	{
		if (!string.IsNullOrWhiteSpace(folderPath))
		{
			List<string> list = (from path in enabledPaths.Select(TryFullPath)
				where path != null
				select (path)).Distinct<string>(StringComparer.OrdinalIgnoreCase).ToList();
			if (list.Count == 0)
			{
				OptionalMods.Remove(folderPath);
			}
			else
			{
				OptionalMods[folderPath] = list;
			}
		}
	}

	private static string? TryFullPath(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		try
		{
			return PathSafety.Full(path);
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) ? 1 : 0) != 0)
		{
			return null;
		}
	}
}
