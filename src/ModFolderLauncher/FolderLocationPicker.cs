using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace ModFolderLauncher;

internal static class FolderLocationPicker
{
	public static async Task<IReadOnlyList<string>> Choose(Window owner, string title = "Add mod folder locations", bool allowMultiple = true)
	{
		IStorageProvider? provider = TopLevel.GetTopLevel(owner)?.StorageProvider;
		if (provider is null)
		{
			return Array.Empty<string>();
		}
		IReadOnlyList<IStorageFolder> folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions
		{
			Title = title,
			AllowMultiple = allowMultiple
		});
		return folders
			.Select(folder => folder.Path.LocalPath)
			.Where(path => !string.IsNullOrWhiteSpace(path))
			.ToList();
	}
}
