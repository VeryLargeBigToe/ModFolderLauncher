using System.ComponentModel;
using System.Runtime.CompilerServices;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

public sealed class ModpackRow : INotifyPropertyChanged
{
	private string _ram = "—";
	private string _installed = "—";

	public required ModpackFolder Pack { get; init; }

	public string Name => Pack.Name;

	public string FolderPath => Pack.Path;

	public int Mods => Pack.ModJarCount;

	public string Loader => Pack.Loader.DisplayName();

	public string Minecraft => string.IsNullOrWhiteSpace(Pack.MinecraftVersion) ? "Unknown" : Pack.MinecraftVersion;

	public string Installed
	{
		get => _installed;
		set
		{
			if (_installed != value)
			{
				_installed = value;
				OnPropertyChanged();
			}
		}
	}

	public string Ram
	{
		get => _ram;
		set
		{
			if (_ram != value)
			{
				_ram = value;
				OnPropertyChanged();
			}
		}
	}

	public InstalledLoader? Match { get; set; }

	public event PropertyChangedEventHandler? PropertyChanged;

	private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}
