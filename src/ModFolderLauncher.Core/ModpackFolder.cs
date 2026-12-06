using System;
using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record ModpackFolder(string Name, string Path, int ModJarCount, ModLoaderKind Loader, string? MinecraftVersion, IReadOnlyList<string> JarsToMirror, IReadOnlyList<OptionalMod> OptionalMods, IReadOnlyList<string> MainProvidedModIds, IReadOnlyList<string> MainIncompatibleModIds)
{
	public IReadOnlyList<string> JarsForPlay(IEnumerable<string>? enabledOptionalPaths)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (enabledOptionalPaths != null)
		{
			foreach (string enabledOptionalPath in enabledOptionalPaths)
			{
				if (!string.IsNullOrWhiteSpace(enabledOptionalPath))
				{
					hashSet.Add(PathSafety.Full(enabledOptionalPath));
				}
			}
		}
		List<string> list = new List<string>(JarsToMirror.Count + OptionalMods.Count);
		list.AddRange(JarsToMirror);
		foreach (OptionalMod optionalMod in OptionalMods)
		{
			if (hashSet.Contains(PathSafety.Full(optionalMod.Path)))
			{
				list.Add(optionalMod.Path);
			}
		}
		return list;
	}
}
