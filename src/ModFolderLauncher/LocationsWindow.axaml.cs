using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

public partial class LocationsWindow : Window
{
	private readonly List<string> _locations = new();
	private bool _offeredPicker;

	public IReadOnlyList<string> Locations => _locations;

	public LocationsWindow()
	{
		InitializeComponent();
		Opened += OnOpened;
	}

	private async void OnOpened(object? sender, EventArgs e)
	{
		if (_offeredPicker)
		{
			return;
		}
		_offeredPicker = true;
		await AddFolders();
	}

	private async void Add_Click(object? sender, RoutedEventArgs e)
	{
		await AddFolders();
	}

	private void Remove_Click(object? sender, RoutedEventArgs e)
	{
		List<string> selected = LocationList.SelectedItems?.OfType<string>().ToList() ?? new List<string>();
		if (selected.Count == 0)
		{
			StatusText.Text = "Select a location to remove.";
			return;
		}
		_locations.RemoveAll(location => selected.Any(item => string.Equals(item, location, StringComparison.OrdinalIgnoreCase)));
		ShowLocations();
		StatusText.Text = _locations.Count == 0
			? "No locations yet. Add folders, then scan."
			: $"{_locations.Count} location{(_locations.Count == 1 ? "" : "s")} ready.";
	}

	private void Scan_Click(object? sender, RoutedEventArgs e)
	{
		if (_locations.Count == 0)
		{
			StatusText.Text = "Add at least one folder. You can add more than one.";
			return;
		}
		Close(true);
	}

	private void Cancel_Click(object? sender, RoutedEventArgs e)
	{
		Close(false);
	}

	private async System.Threading.Tasks.Task AddFolders()
	{
		IReadOnlyList<string> folders = await FolderLocationPicker.Choose(this);
		int added = 0;
		foreach (string item in folders)
		{
			if (TryAdd(item))
			{
				added++;
			}
		}
		ShowLocations();
		if (folders.Count == 0)
		{
			StatusText.Text = _locations.Count == 0
				? "No locations yet. Add folders, then scan."
				: $"{_locations.Count} location{(_locations.Count == 1 ? "" : "s")} ready. Add more, or scan.";
		}
		else if (added == 0)
		{
			StatusText.Text = "Those folders are already in the list. Add another, or scan.";
		}
		else
		{
			StatusText.Text = added == 1
				? "Added 1 location. Add more, or scan these folders."
				: $"Added {added} locations. Add more, or scan these folders.";
		}
	}

	private bool TryAdd(string path)
	{
		string full;
		try
		{
			full = PathSafety.Full(path);
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return false;
		}
		if (!Directory.Exists(full))
		{
			return false;
		}
		if (_locations.Any(existing => PathSafety.Same(existing, full)))
		{
			return false;
		}
		_locations.Add(full);
		return true;
	}

	private void ShowLocations()
	{
		LocationList.ItemsSource = null;
		LocationList.ItemsSource = _locations.ToList();
	}
}
