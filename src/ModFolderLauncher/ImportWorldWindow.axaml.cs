using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

public partial class ImportWorldWindow : Window
{
	private string _directory;

	public string? ChosenWorldPath { get; private set; }

	public ImportWorldWindow() : this(AppPaths.VanillaSavesDirectory)
	{
	}

	public ImportWorldWindow(string vanillaSavesDirectory)
	{
		InitializeComponent();
		_directory = vanillaSavesDirectory;
		HintText.Text = "Copies a world into the instance saves folder. The original world is left where it is.";
		Reload();
	}

	private void Reload()
	{
		IReadOnlyList<WorldFolder> worlds = WorldImporter.ListWorlds(_directory);
		WorldList.ItemsSource = worlds;
		EmptyText.IsVisible = worlds.Count == 0;
		EmptyText.Text = Directory.Exists(_directory)
			? "No worlds here. A world is a folder that contains level.dat. Browse to one."
			: "No worlds in " + AppPaths.MinecraftChildLabel("saves") + " yet. Browse to a world folder.";
		StatusText.Text = Directory.Exists(_directory) ? _directory : AppPaths.MinecraftChildLabel("saves") + " was not found.";
	}

	private async void Browse_Click(object? sender, RoutedEventArgs e)
	{
		IReadOnlyList<string> folders = await FolderLocationPicker.Choose(this, "Choose a world folder, or a folder of worlds", allowMultiple: false);
		if (folders.Count == 0 || string.IsNullOrWhiteSpace(folders[0]))
		{
			return;
		}
		string folder = folders[0];
		if (File.Exists(Path.Combine(folder, "level.dat")))
		{
			WorldList.ItemsSource = new[] { new WorldFolder(Path.GetFileName(folder), folder) };
			WorldList.SelectedIndex = 0;
			EmptyText.IsVisible = false;
			StatusText.Text = folder;
		}
		else
		{
			_directory = folder;
			Reload();
		}
	}

	private void Copy_Click(object? sender, RoutedEventArgs e)
	{
		Accept();
	}

	private void Cancel_Click(object? sender, RoutedEventArgs e)
	{
		Close(false);
	}

	private void WorldList_DoubleTapped(object? sender, TappedEventArgs e)
	{
		Accept();
	}

	private void Accept()
	{
		if (WorldList.SelectedItem is not WorldFolder world)
		{
			StatusText.Text = "Select a world to copy.";
			return;
		}
		ChosenWorldPath = world.Path;
		Close(true);
	}
}
