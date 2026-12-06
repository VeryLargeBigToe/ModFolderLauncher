using System.Text.RegularExpressions;

namespace ModFolderLauncher.Core;

public static class VersionIdParser
{
	private static readonly Regex NeoForgeId = new Regex("^neoforge-(?<ver>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex FabricId = new Regex("^fabric-loader-(?<loader>\\d+(?:\\.\\d+)+)-(?<mc>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex ModernForgeId = new Regex("^(?<mc>\\d+(?:\\.\\d+)+)-forge-(?<forge>\\d+(?:\\.\\d+)+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex LegacyCapitalForgeId = new Regex("^(?<mc>\\d+(?:\\.\\d+)+)-Forge(?<forge>\\d+(?:\\.\\d+)+)-\\k<mc>$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex LegacyEmbeddedForgeId = new Regex("^(?<mc>\\d+(?:\\.\\d+)+)-forge\\k<mc>-(?<forge>\\d+(?:\\.\\d+)+)-\\k<mc>$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static InstalledLoader? Parse(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		Match match = NeoForgeId.Match(id);
		if (match.Success)
		{
			string value = match.Groups["ver"].Value;
			return new InstalledLoader(id, ModLoaderKind.NeoForge, NeoForgeVersions.InferMinecraftVersion(value), value);
		}
		Match match2 = FabricId.Match(id);
		if (match2.Success)
		{
			return new InstalledLoader(id, ModLoaderKind.Fabric, match2.Groups["mc"].Value, match2.Groups["loader"].Value);
		}
		Match match3 = ModernForgeId.Match(id);
		if (match3.Success)
		{
			return new InstalledLoader(id, ModLoaderKind.Forge, match3.Groups["mc"].Value, match3.Groups["forge"].Value);
		}
		Match match4 = LegacyCapitalForgeId.Match(id);
		if (match4.Success)
		{
			return new InstalledLoader(id, ModLoaderKind.LegacyForge, match4.Groups["mc"].Value, match4.Groups["forge"].Value);
		}
		Match match5 = LegacyEmbeddedForgeId.Match(id);
		if (match5.Success)
		{
			return new InstalledLoader(id, ModLoaderKind.LegacyForge, match5.Groups["mc"].Value, match5.Groups["forge"].Value);
		}
		return null;
	}
}
