using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModFolderLauncher.Core;

public static class OptionalDependencies
{
	private static readonly HashSet<string> IgnoredModIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "minecraft", "neoforge", "forge", "fabricloader", "java" };

	public static IReadOnlyList<string> Meaningful(IEnumerable<string>? modIds)
	{
		List<string> list = new List<string>();
		if (modIds == null)
		{
			return list;
		}
		foreach (string modId in modIds)
		{
			if (!string.IsNullOrWhiteSpace(modId))
			{
				string trimmed = modId.Trim();
				if (!IgnoredModIds.Contains(trimmed) && !list.Any((string existing) => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)))
				{
					list.Add(trimmed);
				}
			}
		}
		return list;
	}

	public static bool Provides(OptionalMod mod, string modId)
	{
		string modId2 = modId;
		if (string.IsNullOrWhiteSpace(modId2))
		{
			return false;
		}
		if (string.Equals(mod.ModId, modId2.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return mod.ProvidedModIds.Any((string id) => string.Equals(id, modId2.Trim(), StringComparison.OrdinalIgnoreCase));
	}

	public static bool Conflicts(OptionalMod left, OptionalMod right)
	{
		if (PathSafety.Same(left.Path, right.Path))
		{
			return false;
		}
		if (!DeclaresConflict(left, right))
		{
			return DeclaresConflict(right, left);
		}
		return true;
	}

	public static bool ConflictsWithMain(OptionalMod mod, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		foreach (string item in Meaningful(mod.IncompatibleModIds))
		{
			if (IdListContains(mainProvidedIds, item))
			{
				return true;
			}
		}
		return ProvidedHitsMainIncompatible(mod, mainIncompatibleIds);
	}

	public static IReadOnlyCollection<string> Expand(IReadOnlyList<OptionalMod> mods, IEnumerable<string>? enabledPaths, IEnumerable<string>? mainProvidedIds = null, IEnumerable<string>? mainIncompatibleIds = null)
	{
		Dictionary<string, OptionalMod> dictionary = Index(mods);
		HashSet<string> hashSet = EnabledSet(dictionary, enabledPaths);
		bool flag = true;
		while (flag)
		{
			flag = false;
			foreach (OptionalMod value in dictionary.Values)
			{
				if (!hashSet.Contains(PathSafety.Full(value.Path)))
				{
					continue;
				}
				foreach (string item2 in Meaningful(value.RequiredModIds))
				{
					foreach (OptionalMod value2 in dictionary.Values)
					{
						string item = PathSafety.Full(value2.Path);
						if (!hashSet.Contains(item) && Provides(value2, item2) && !ConflictsWithEnabled(value2, hashSet, dictionary, mainProvidedIds, mainIncompatibleIds))
						{
							hashSet.Add(item);
							flag = true;
						}
					}
				}
			}
		}
		return hashSet;
	}

	public static OptionalCheckResult Check(IReadOnlyList<OptionalMod> mods, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds, IEnumerable<string>? currentlyEnabled, string turnedOnPath)
	{
		Dictionary<string, OptionalMod> dictionary = Index(mods);
		string text = TryFull(turnedOnPath);
		if (text == null || !dictionary.TryGetValue(text, out var value))
		{
			return new OptionalCheckResult(EnabledSet(dictionary, currentlyEnabled), null, null);
		}
		HashSet<string> hashSet = EnabledSet(dictionary, currentlyEnabled);
		hashSet.Add(text);
		List<OptionalMod> list = new List<OptionalMod>();
		foreach (OptionalMod value2 in dictionary.Values)
		{
			string text2 = PathSafety.Full(value2.Path);
			if (hashSet.Contains(text2) && !PathSafety.Same(text2, text) && Conflicts(value2, value))
			{
				hashSet.Remove(text2);
				list.Add(value2);
			}
		}
		IReadOnlyCollection<string> readOnlyCollection = Expand(mods, hashSet, mainProvidedIds, mainIncompatibleIds);
		string text3 = BlockedMessage(mods, mainProvidedIds, mainIncompatibleIds, readOnlyCollection);
		string text4 = MainConflictSentence(value, mainProvidedIds, mainIncompatibleIds);
		string error = null;
		if (text3.Length > 0 && text4.Length > 0)
		{
			error = text3 + "\n" + text4;
		}
		else if (text3.Length > 0)
		{
			error = text3;
		}
		else if (text4.Length > 0)
		{
			error = text4;
		}
		string notice = ((list.Count == 0) ? null : TurnedOffNotice(list, value));
		return new OptionalCheckResult(readOnlyCollection, notice, error);
	}

	public static string BlockedMessage(IReadOnlyList<OptionalMod> mods, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds, IEnumerable<string>? enabledPaths)
	{
		Dictionary<string, OptionalMod> dictionary = Index(mods);
		HashSet<string> enabled = EnabledSet(dictionary, enabledPaths);
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<(string, string)> list = new List<(string, string)>();
		foreach (OptionalMod value in dictionary.Values)
		{
			if (!enabled.Contains(PathSafety.Full(value.Path)))
			{
				continue;
			}
			foreach (string need in Meaningful(value.RequiredModIds))
			{
				if (IdListContains(mainProvidedIds, need) || dictionary.Values.Any((OptionalMod provider) => enabled.Contains(PathSafety.Full(provider.Path)) && Provides(provider, need)))
				{
					continue;
				}
				foreach (OptionalMod value2 in dictionary.Values)
				{
					string item = PathSafety.Full(value2.Path);
					if (!enabled.Contains(item) && Provides(value2, need) && hashSet.Add(item))
					{
						List<string> list2 = ActiveConflictPartners(value2, mods, enabled, mainProvidedIds, mainIncompatibleIds);
						if (list2.Count != 0)
						{
							list.Add((value2.DisplayName, "Didn't turn on " + value2.DisplayName + " because it conflicts with " + JoinNames(list2) + "."));
						}
					}
				}
			}
		}
		if (list.Count == 0)
		{
			return "";
		}
		list.Sort(((string Name, string Line) left, (string Name, string Line) right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
		return string.Join("\n", list.Select<(string, string), string>(((string Name, string Line) line) => line.Line));
	}

	public static IReadOnlyList<string> FindConflicts(IReadOnlyList<OptionalMod> mods, IEnumerable<string>? enabledPaths, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		Dictionary<string, OptionalMod> dictionary = Index(mods);
		HashSet<string> enabled = EnabledSet(dictionary, enabledPaths);
		List<string> list = new List<string>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<OptionalMod> list2 = dictionary.Values.Where((OptionalMod mod) => enabled.Contains(PathSafety.Full(mod.Path))).ToList();
		for (int i = 0; i < list2.Count; i++)
		{
			for (int j = i + 1; j < list2.Count; j++)
			{
				OptionalMod optionalMod = list2[i];
				OptionalMod optionalMod2 = list2[j];
				if (Conflicts(optionalMod, optionalMod2))
				{
					OptionalMod optionalMod3 = ((string.Compare(optionalMod.DisplayName, optionalMod2.DisplayName, StringComparison.OrdinalIgnoreCase) <= 0) ? optionalMod : optionalMod2);
					OptionalMod optionalMod4 = (((object)optionalMod3 == optionalMod) ? optionalMod2 : optionalMod);
					string item = PathSafety.Full(optionalMod3.Path) + "\n" + PathSafety.Full(optionalMod4.Path);
					if (hashSet.Add(item))
					{
						list.Add(optionalMod3.DisplayName + " conflicts with " + optionalMod4.DisplayName + ".");
					}
				}
			}
			string text = MainConflictSentence(list2[i], mainProvidedIds, mainIncompatibleIds);
			if (text.Length > 0)
			{
				list.Add(text);
			}
		}
		list.Sort(StringComparer.OrdinalIgnoreCase);
		return list;
	}

	public static string FormatConflicts(IReadOnlyList<string> conflicts)
	{
		if (conflicts.Count == 0)
		{
			return "";
		}
		IEnumerable<string> values = conflicts.Select((string line) => "- " + line);
		return "Can't play yet. These mods conflict:\n" + string.Join("\n", values);
	}

	public static IReadOnlyList<string> ConflictNames(OptionalMod mod, IReadOnlyList<OptionalMod> mods, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		List<string> list = new List<string>();
		foreach (OptionalMod mod2 in mods)
		{
			if (Conflicts(mod, mod2))
			{
				list.Add(mod2.DisplayName);
			}
		}
		foreach (string item in Meaningful(mod.IncompatibleModIds))
		{
			if (IdListContains(mainProvidedIds, item))
			{
				list.Add(item);
			}
		}
		list = list.Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string name) => name, StringComparer.OrdinalIgnoreCase).ToList();
		if (ProvidedHitsMainIncompatible(mod, mainIncompatibleIds))
		{
			list.Add("a main jar");
		}
		return list;
	}

	public static string? FormatTooltip(IReadOnlyList<string> requiredBy, IReadOnlyList<string> conflicts)
	{
		string text = RequirementTip(requiredBy);
		string text2 = ((conflicts.Count == 0) ? "" : ("Conflicts with " + JoinNames(conflicts) + "."));
		if (text.Length == 0 && text2.Length == 0)
		{
			return null;
		}
		if (text.Length == 0)
		{
			return text2;
		}
		if (text2.Length == 0)
		{
			return text;
		}
		return text + ". " + text2;
	}

	public static IReadOnlyList<string> RequiredByNames(OptionalMod dependency, IReadOnlyList<OptionalMod> mods, IEnumerable<string>? enabledPaths, IEnumerable<string>? mainProvidedIds = null, IEnumerable<string>? mainIncompatibleIds = null)
	{
		OptionalMod dependency2 = dependency;
		IReadOnlyCollection<string> source = Expand(mods, enabledPaths, mainProvidedIds, mainIncompatibleIds);
		string right = PathSafety.Full(dependency2.Path);
		List<string> list = new List<string>();
		foreach (OptionalMod mod in mods)
		{
			if (!PathSafety.Same(mod.Path, right) && source.Contains(PathSafety.Full(mod.Path)) && Meaningful(mod.RequiredModIds).Any((string need) => Provides(dependency2, need)))
			{
				list.Add(mod.DisplayName);
			}
		}
		return list.Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string name) => name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public static IReadOnlyList<MissingOptionalDependency> Missing(IReadOnlyList<OptionalMod> optional, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? enabledPaths)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (enabledPaths != null)
		{
			foreach (string enabledPath in enabledPaths)
			{
				string text = TryFull(enabledPath);
				if (text != null)
				{
					hashSet.Add(text);
				}
			}
		}
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (mainProvidedIds != null)
		{
			foreach (string mainProvidedId in mainProvidedIds)
			{
				if (!string.IsNullOrWhiteSpace(mainProvidedId))
				{
					hashSet2.Add(mainProvidedId.Trim());
				}
			}
		}
		foreach (OptionalMod item in optional)
		{
			if (!hashSet.Contains(PathSafety.Full(item.Path)))
			{
				continue;
			}
			if (!string.IsNullOrWhiteSpace(item.ModId))
			{
				hashSet2.Add(item.ModId.Trim());
			}
			foreach (string providedModId in item.ProvidedModIds)
			{
				if (!string.IsNullOrWhiteSpace(providedModId))
				{
					hashSet2.Add(providedModId.Trim());
				}
			}
		}
		Dictionary<string, List<string>> dictionary = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
		foreach (OptionalMod item2 in optional)
		{
			if (!hashSet.Contains(PathSafety.Full(item2.Path)))
			{
				continue;
			}
			foreach (string item3 in Meaningful(item2.RequiredModIds))
			{
				if (!hashSet2.Contains(item3))
				{
					if (!dictionary.TryGetValue(item3, out var value))
					{
						value = (dictionary[item3] = new List<string>());
					}
					value.Add(item2.DisplayName);
				}
			}
		}
		return (from pair in dictionary.OrderBy<KeyValuePair<string, List<string>>, string>((KeyValuePair<string, List<string>> pair) => pair.Key, StringComparer.OrdinalIgnoreCase)
			select new MissingOptionalDependency(pair.Key, pair.Value.Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string name) => name, StringComparer.OrdinalIgnoreCase).ToList())).ToList();
	}

	public static string FormatMissing(IReadOnlyList<MissingOptionalDependency> missing)
	{
		if (missing.Count == 0)
		{
			return "";
		}
		IEnumerable<string> values = missing.Select((MissingOptionalDependency item) => "- " + item.ModId + ", needed by " + JoinNames(item.NeededBy));
		return "Can't play yet. A checked optional mod is missing a required dependency:\n" + string.Join("\n", values);
	}

	public static string RequirementTip(IReadOnlyList<string> requiredBy)
	{
		if (requiredBy.Count == 0)
		{
			return "";
		}
		return "Required by " + string.Join(", ", requiredBy);
	}

	private static string TurnedOffNotice(IReadOnlyList<OptionalMod> turnedOff, OptionalMod turnedOn)
	{
		IOrderedEnumerable<string> values = turnedOff.Select((OptionalMod mod) => mod.DisplayName).Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string name) => name, StringComparer.OrdinalIgnoreCase);
		return "Turned off " + string.Join(", ", values) + " (conflict with " + turnedOn.DisplayName + ")";
	}

	private static string MainConflictSentence(OptionalMod mod, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		List<string> list = MainConflictParts(mod, mainProvidedIds, mainIncompatibleIds);
		if (list.Count == 0)
		{
			return "";
		}
		return mod.DisplayName + " conflicts with " + JoinNames(list) + ".";
	}

	private static List<string> MainConflictParts(OptionalMod mod, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		IEnumerable<string> mainProvidedIds2 = mainProvidedIds;
		List<string> list = new List<string>();
		List<string> list2 = (from id in Meaningful(mod.IncompatibleModIds)
			where IdListContains(mainProvidedIds2, id)
			select id).Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string id) => id, StringComparer.OrdinalIgnoreCase).ToList();
		if (list2.Count == 1)
		{
			list.Add("the main mod " + list2[0]);
		}
		else if (list2.Count > 1)
		{
			list.Add("the main mods " + JoinNames(list2));
		}
		if (ProvidedHitsMainIncompatible(mod, mainIncompatibleIds))
		{
			list.Add("a main jar");
		}
		return list;
	}

	private static List<string> ActiveConflictPartners(OptionalMod mod, IReadOnlyList<OptionalMod> mods, IReadOnlySet<string> enabled, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		List<string> list = new List<string>();
		foreach (OptionalMod mod2 in mods)
		{
			if (enabled.Contains(PathSafety.Full(mod2.Path)) && Conflicts(mod, mod2))
			{
				list.Add(mod2.DisplayName);
			}
		}
		list = list.Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string name) => name, StringComparer.OrdinalIgnoreCase).ToList();
		list.AddRange(MainConflictParts(mod, mainProvidedIds, mainIncompatibleIds));
		return list;
	}

	private static bool ConflictsWithEnabled(OptionalMod provider, IReadOnlySet<string> enabled, IReadOnlyDictionary<string, OptionalMod> known, IEnumerable<string>? mainProvidedIds, IEnumerable<string>? mainIncompatibleIds)
	{
		if (ConflictsWithMain(provider, mainProvidedIds, mainIncompatibleIds))
		{
			return true;
		}
		foreach (string item in enabled)
		{
			if (known.TryGetValue(item, out OptionalMod value) && Conflicts(provider, value))
			{
				return true;
			}
		}
		return false;
	}

	private static bool DeclaresConflict(OptionalMod source, OptionalMod target)
	{
		foreach (string item in Meaningful(source.IncompatibleModIds))
		{
			if (Provides(target, item))
			{
				return true;
			}
		}
		return false;
	}

	private static bool ProvidedHitsMainIncompatible(OptionalMod mod, IEnumerable<string>? mainIncompatibleIds)
	{
		HashSet<string> hashSet = new HashSet<string>(Meaningful(mainIncompatibleIds), StringComparer.OrdinalIgnoreCase);
		if (hashSet.Count == 0)
		{
			return false;
		}
		if (!string.IsNullOrWhiteSpace(mod.ModId) && hashSet.Contains(mod.ModId.Trim()))
		{
			return true;
		}
		foreach (string providedModId in mod.ProvidedModIds)
		{
			if (!string.IsNullOrWhiteSpace(providedModId) && hashSet.Contains(providedModId.Trim()))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IdListContains(IEnumerable<string>? ids, string modId)
	{
		if (ids == null || string.IsNullOrWhiteSpace(modId))
		{
			return false;
		}
		foreach (string id in ids)
		{
			if (string.Equals(id?.Trim(), modId.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static string JoinNames(IReadOnlyList<string> names)
	{
		switch (names.Count)
		{
		case 0:
			return "a checked optional mod";
		case 1:
			return names[0];
		default:
			return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
		}
	}

	private static Dictionary<string, OptionalMod> Index(IReadOnlyList<OptionalMod> mods)
	{
		Dictionary<string, OptionalMod> dictionary = new Dictionary<string, OptionalMod>(StringComparer.OrdinalIgnoreCase);
		foreach (OptionalMod mod in mods)
		{
			string text = TryFull(mod.Path);
			if (text != null)
			{
				dictionary[text] = mod;
			}
		}
		return dictionary;
	}

	private static HashSet<string> EnabledSet(IReadOnlyDictionary<string, OptionalMod> known, IEnumerable<string>? enabledPaths)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (enabledPaths == null)
		{
			return hashSet;
		}
		foreach (string enabledPath in enabledPaths)
		{
			string text = TryFull(enabledPath);
			if (text != null && known.ContainsKey(text))
			{
				hashSet.Add(text);
			}
		}
		return hashSet;
	}

	private static string? TryFull(string? path)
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
