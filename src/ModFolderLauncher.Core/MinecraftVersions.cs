using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ModFolderLauncher.Core;

public static class MinecraftVersions
{
	private static readonly Regex RangeLowerBound = new Regex("^[\\[\\(]\\s*([0-9]+(?:\\.[0-9]+){0,3})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex PrefixedVersion = new Regex("^(?:~|\\^|>=|<=|>|<)?\\s*([0-9]+(?:\\.[0-9]+){1,3})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex SnapshotVersion = new Regex("(\\d{2}w\\d{2}[a-z][a-z0-9]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static string? Parse(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return null;
		}
		string text = raw.Trim().Trim('"', '\'').Trim();
		if (text.Length == 0 || text == "*" || text == "any")
		{
			return null;
		}
		Match match = RangeLowerBound.Match(text);
		if (match.Success && match.Groups[1].Value.Contains('.'))
		{
			return match.Groups[1].Value;
		}
		Match match2 = PrefixedVersion.Match(text);
		if (match2.Success)
		{
			return match2.Groups[1].Value;
		}
		Match match3 = SnapshotVersion.Match(text);
		if (match3.Success)
		{
			return match3.Groups[1].Value;
		}
		return null;
	}

	public static bool TryCompare(string left, string right, out int comparison)
	{
		comparison = 0;
		if (!TryParts(left, out List<int> parts) || !TryParts(right, out List<int> parts2))
		{
			return false;
		}
		int num = Math.Max(parts.Count, parts2.Count);
		for (int i = 0; i < num; i++)
		{
			int num2 = ((i < parts.Count) ? parts[i] : 0);
			int value = ((i < parts2.Count) ? parts2[i] : 0);
			comparison = num2.CompareTo(value);
			if (comparison != 0)
			{
				return true;
			}
		}
		comparison = 0;
		return true;
	}

	public static int CompareNumeric(string? left, string? right)
	{
		List<int> list = PartsOrEmpty(left);
		List<int> list2 = PartsOrEmpty(right);
		int num = Math.Max(list.Count, list2.Count);
		for (int i = 0; i < num; i++)
		{
			int num2 = ((i < list.Count) ? list[i] : 0);
			int value = ((i < list2.Count) ? list2[i] : 0);
			int num3 = num2.CompareTo(value);
			if (num3 != 0)
			{
				return num3;
			}
		}
		return 0;
	}

	public static bool LooksLikeRelease(string? version)
	{
		if (string.IsNullOrWhiteSpace(version))
		{
			return false;
		}
		return Regex.IsMatch(version, "^\\d+(?:\\.\\d+){1,3}$", RegexOptions.CultureInvariant);
	}

	private static List<int> PartsOrEmpty(string? version)
	{
		if (string.IsNullOrWhiteSpace(version))
		{
			return new List<int>();
		}
		string obj = version.Split('-', '+')[0];
		List<int> list = new List<int>();
		string[] array = obj.Split('.');
		int result;
		for (int i = 0; i < array.Length && int.TryParse(array[i], NumberStyles.None, CultureInfo.InvariantCulture, out result); i++)
		{
			list.Add(result);
		}
		return list;
	}

	private static bool TryParts(string version, out List<int> parts)
	{
		parts = PartsOrEmpty(version);
		return parts.Count > 0;
	}
}
