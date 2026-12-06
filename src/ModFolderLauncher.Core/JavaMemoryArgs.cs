using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModFolderLauncher.Core;

public static class JavaMemoryArgs
{
	private static readonly Regex AttachedFlag = new Regex("^-(?<kind>Xmx|Xms)(?<size>\\d+[gGmMkK]?)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex SizeToken = new Regex("^\\d+[gGmMkK]?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static string Apply(string? existingArgs, int ramGigabytes)
	{
		if (ramGigabytes < 1)
		{
			throw new ArgumentOutOfRangeException("ramGigabytes", "RAM must be at least 1 GB.");
		}
		List<string> list = Strip(existingArgs);
		int num = Math.Min(ramGigabytes, 2);
		list.Add("-Xmx" + ramGigabytes.ToString(CultureInfo.InvariantCulture) + "G");
		list.Add("-Xms" + num.ToString(CultureInfo.InvariantCulture) + "G");
		return string.Join(' ', list);
	}

	public static string WithoutMemory(string? existingArgs)
	{
		return string.Join(' ', Strip(existingArgs));
	}

	public static int? ReadXmxGigabytes(string? existingArgs)
	{
		List<string> list = Tokenize(existingArgs);
		for (int i = 0; i < list.Count; i++)
		{
			Match match = AttachedFlag.Match(list[i]);
			if (match.Success && match.Groups["kind"].Value.Equals("Xmx", StringComparison.OrdinalIgnoreCase))
			{
				string text = match.Groups["size"].Value;
				if (text.Length == 0 && i + 1 < list.Count && SizeToken.IsMatch(list[i + 1]))
				{
					text = list[i + 1];
				}
				return ParseGigabytes(text);
			}
		}
		return null;
	}

	private static List<string> Strip(string? existingArgs)
	{
		List<string> list = Tokenize(existingArgs);
		List<string> list2 = new List<string>(list.Count);
		for (int i = 0; i < list.Count; i++)
		{
			Match match = AttachedFlag.Match(list[i]);
			if (!match.Success)
			{
				list2.Add(list[i]);
			}
			else if (match.Groups["size"].Length == 0 && i + 1 < list.Count && SizeToken.IsMatch(list[i + 1]))
			{
				i++;
			}
		}
		return list2;
	}

	private static List<string> Tokenize(string? args)
	{
		if (string.IsNullOrWhiteSpace(args))
		{
			return new List<string>();
		}
		return args.Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
	}

	private static int? ParseGigabytes(string size)
	{
		Match match = Regex.Match(size, "^(?<number>\\d+)(?<unit>[gGmMkK]?)$");
		if (!match.Success || !long.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		if (result <= 0)
		{
			return null;
		}
		long num = match.Groups["unit"].Value.ToUpperInvariant() switch
		{
			"G" => result, 
			"M" => (result + 512) / 1024, 
			"K" => (result + 524288) / 1048576, 
			_ => (result < 1048576) ? result : ((result + 536870912) / 1073741824), 
		};
		if (num < 1 || num > 512)
		{
			return null;
		}
		return (int)num;
	}
}
