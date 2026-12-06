using System;
using System.Collections.Generic;
using System.Linq;

namespace ModFolderLauncher.Core;

public static class LoaderVersionMatcher
{
	public static InstalledLoader? PickBest(IEnumerable<InstalledLoader> installed, ModLoaderKind loader, string? minecraftVersion)
	{
		string minecraftVersion2 = minecraftVersion;
		if (loader == ModLoaderKind.Unknown || string.IsNullOrWhiteSpace(minecraftVersion2))
		{
			return null;
		}
		List<InstalledLoader> list = installed.Where((InstalledLoader item) => item.MinecraftVersion != null && string.Equals(item.MinecraftVersion, minecraftVersion2, StringComparison.OrdinalIgnoreCase) && Compatible(loader, item.Loader)).ToList();
		if (list.Count == 0)
		{
			return null;
		}
		return list.OrderByDescending((InstalledLoader item) => item.Loader == loader).ThenByDescending<InstalledLoader, string>((InstalledLoader item) => item.LoaderVersion, Comparer<string>.Create(MinecraftVersions.CompareNumeric)).First();
	}

	private static bool Compatible(ModLoaderKind wanted, ModLoaderKind installed)
	{
		return wanted switch
		{
			ModLoaderKind.NeoForge => installed == ModLoaderKind.NeoForge, 
			ModLoaderKind.Fabric => installed == ModLoaderKind.Fabric, 
			ModLoaderKind.Forge => (installed == ModLoaderKind.Forge || installed == ModLoaderKind.LegacyForge) ? true : false, 
			ModLoaderKind.LegacyForge => (installed == ModLoaderKind.Forge || installed == ModLoaderKind.LegacyForge) ? true : false, 
			_ => false, 
		};
	}
}
