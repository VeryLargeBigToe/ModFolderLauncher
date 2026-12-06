using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

public partial class MainWindow : Window
{
	private readonly ObservableCollection<ModpackRow> _rows = new();
	private readonly ObservableCollection<OptionalModChoice> _optionalChoices = new();
	private LauncherSettings _settings = new();
	private IReadOnlyList<InstalledLoader> _installed = Array.Empty<InstalledLoader>();
	private CancellationTokenSource? _scanCts;
	private bool _busy;
	private bool _ramUi;
	private int _totalRamGb;

	public MainWindow()
	{
		InitializeComponent();
		PackGrid.ItemsSource = _rows;
		OptionalList.ItemsSource = _optionalChoices;
		_totalRamGb = PhysicalMemory.TotalGigabytes();
		FooterHint.Text = "Play copies jars into an instance and writes a launcher profile, including the RAM shown above. It does not change " + AppPaths.MinecraftChildLabel("mods") + " or " + AppPaths.MinecraftChildLabel("saves") + ".";
		ConfigureRamRange();
		Opened += OnOpened;
	}

	private async void OnOpened(object? sender, EventArgs e)
	{
		_settings = SettingsStore.Load(AppPaths.SettingsPath);
		ShowSettings();
		if (_settings.ScanRoots.Count == 0)
		{
			LocationsWindow locationsWindow = new LocationsWindow();
			bool accepted = await locationsWindow.ShowDialog<bool>(this);
			if (accepted)
			{
				_settings.ScanRoots = locationsWindow.Locations.ToList();
				SettingsStore.Save(AppPaths.SettingsPath, _settings);
				ShowSettings();
			}
		}
		if (_settings.ScanRoots.Count == 0)
		{
			EmptyText.IsVisible = true;
			EmptyText.Text = "No mod folder locations yet. Use Add folders to choose a parent of your packs, or a pack folder itself.";
			StatusText.Text = "Add one or more mod folder locations. Packs from every location show up together.";
		}
		else
		{
			await ScanAsync();
		}
	}

	private async void AddLocation_Click(object? sender, RoutedEventArgs e)
	{
		if (_busy)
		{
			return;
		}
		IReadOnlyList<string> folders = await FolderLocationPicker.Choose(this);
		if (folders.Count == 0)
		{
			return;
		}
		int added = 0;
		foreach (string item in folders)
		{
			if (TryAddLocation(item))
			{
				added++;
			}
		}
		ShowLocations();
		if (added == 0)
		{
			StatusText.Text = "Those folders are already in the list.";
			return;
		}
		StatusText.Text = added == 1 ? "Added 1 location. Scanning every location…" : $"Added {added} locations. Scanning every location…";
		await ScanAsync();
	}

	private async void RemoveLocation_Click(object? sender, RoutedEventArgs e)
	{
		if (_busy)
		{
			return;
		}
		List<string> selected = SelectedLocationPaths();
		if (selected.Count == 0)
		{
			StatusText.Text = "Select a location to remove. The other locations stay.";
			return;
		}
		_settings.ScanRoots.RemoveAll(root => selected.Any(item => string.Equals(item, root, StringComparison.OrdinalIgnoreCase)));
		ShowLocations();
		StatusText.Text = _settings.ScanRoots.Count == 0
			? "Removed the last location. Add a folder when you want to scan again."
			: "Removed the selected locations. Scanning what's left…";
		await ScanAsync();
	}

	private List<string> SelectedLocationPaths()
	{
		if (LocationsList.SelectedItems is null)
		{
			return new List<string>();
		}
		return LocationsList.SelectedItems.OfType<string>().ToList();
	}

	private bool TryAddLocation(string path)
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
		if (_settings.ScanRoots.Any(existing => PathsMatch(existing, full)))
		{
			return false;
		}
		_settings.ScanRoots.Add(full);
		return true;
	}

	private static bool PathsMatch(string left, string right)
	{
		try
		{
			return PathSafety.Same(left, right);
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
		}
	}

	private async void Scan_Click(object? sender, RoutedEventArgs e)
	{
		if (_scanCts != null)
		{
			await _scanCts.CancelAsync();
		}
		else if (!_busy)
		{
			await ScanAsync();
		}
	}

	private async void Play_Click(object? sender, RoutedEventArgs e)
	{
		await RunActionAsync(PlayAsync);
	}

	private async void Import_Click(object? sender, RoutedEventArgs e)
	{
		await RunActionAsync(ImportAsync);
	}

	private async void Install_Click(object? sender, RoutedEventArgs e)
	{
		await RunActionAsync(InstallAsync);
	}

	private async void PackGrid_DoubleTapped(object? sender, TappedEventArgs e)
	{
		if (PackGrid.SelectedItem is ModpackRow)
		{
			await RunActionAsync(PlayAsync);
		}
	}

	private void PackGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		ShowDetails();
	}

	private void RamSlider_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
	{
		if (e.Property == Slider.ValueProperty && !_ramUi && IsLoaded)
		{
			CommitRam((int)Math.Round(RamSlider.Value));
		}
	}

	private void RamBox_LostFocus(object? sender, RoutedEventArgs e)
	{
		if (!_ramUi)
		{
			CommitRamBox();
		}
	}

	private void RamBox_KeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter)
		{
			CommitRamBox();
			e.Handled = true;
		}
	}

	private void UseDefault_Click(object? sender, RoutedEventArgs e)
	{
		ModpackRow? row = SelectedRow();
		if (row != null && _settings.HasFolderRam(row.FolderPath))
		{
			_settings.ClearFolderRam(row.FolderPath);
			SettingsStore.Save(AppPaths.SettingsPath, _settings);
			RefreshRamColumn();
			ShowDetails();
		}
	}

	private async Task ScanAsync()
	{
		if (!TryReadSettings(out string error))
		{
			StatusText.Text = error;
			return;
		}
		if (_settings.ScanRoots.Count == 0)
		{
			_rows.Clear();
			EmptyText.IsVisible = true;
			EmptyText.Text = "No mod folder locations yet. Use Add folders to choose a parent of your packs, or a pack folder itself.";
			StatusText.Text = "Add one or more mod folder locations. Packs from every location show up together.";
			return;
		}
		_scanCts = new CancellationTokenSource();
		CancellationToken token = _scanCts.Token;
		SetBusy(busy: true, scanning: true);
		StatusText.Text = "Scanning…";
		Progress<string> progress = new Progress<string>(path => StatusText.Text = "Scanning " + path);
		try
		{
			LauncherSettings settings = _settings;
			ModpackScanResult result = await Task.Run(() => ModpackScanner.Scan(settings.ScanRoots, new ScanSettings(settings.MaxScanDepth), progress, token), token);
			token.ThrowIfCancellationRequested();
			_installed = await Task.Run(() => InstalledVersionCatalog.Scan(AppPaths.VersionsDirectory), token);
			List<ModpackFolder> list = result.Folders.ToList();
			if (!string.IsNullOrWhiteSpace(settings.LastUsedFolder) && list.All(folder => !PathSafety.Same(folder.Path, settings.LastUsedFolder)))
			{
				ModpackFolder? remembered = ModpackScanner.AnalyzeFolder(settings.LastUsedFolder, token);
				if (remembered != null)
				{
					list.Add(remembered);
				}
			}
			_rows.Clear();
			foreach (ModpackFolder item in list.OrderBy(folder => folder.Name, StringComparer.OrdinalIgnoreCase))
			{
				ModpackRow row = new ModpackRow { Pack = item };
				ApplyMatch(row);
				ApplyRam(row);
				_rows.Add(row);
			}
			SelectRememberedFolder();
			EmptyText.IsVisible = _rows.Count == 0;
			string extra = result.Warnings.Count == 0 ? "" : (" " + string.Join(" ", result.Warnings.Take(2)) + (result.Warnings.Count > 2 ? $" (+{result.Warnings.Count - 2} more)" : ""));
			StatusText.Text = $"Found {_rows.Count} mod folder{(_rows.Count == 1 ? "" : "s")}.{extra}";
		}
		catch (OperationCanceledException)
		{
			StatusText.Text = "Scan cancelled.";
		}
		catch (Exception ex)
		{
			StatusText.Text = ex.Message;
		}
		finally
		{
			_scanCts.Dispose();
			_scanCts = null;
			SetBusy(busy: false, scanning: false);
			ShowDetails();
		}
	}

	private async Task PlayAsync()
	{
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			StatusText.Text = "Select a mod folder first.";
			return;
		}
		if (!TryReadSettings(out string error))
		{
			StatusText.Text = error;
			return;
		}
		StatusText.Text = "Checking mods and the installed loader…";
		ModpackFolder? pack = await Task.Run(() => ModpackScanner.AnalyzeFolder(row.FolderPath));
		if (pack == null)
		{
			StatusText.Text = "That folder no longer has any mod jars.";
			return;
		}
		_installed = InstalledVersionCatalog.Scan(AppPaths.VersionsDirectory);
		InstalledLoader? match = LoaderVersionMatcher.PickBest(_installed, pack.Loader, pack.MinecraftVersion);
		if (match == null)
		{
			StatusText.Text = pack.MinecraftVersion == null
				? "The mod jars do not say which Minecraft version they need."
				: $"No {pack.Loader.DisplayName()} {pack.MinecraftVersion} version is installed. Use the install button, then press Play.";
			ApplyMatch(row);
			ShowDetails();
			return;
		}
		IReadOnlyList<string> enabledPaths = _settings.OptionalModsFor(pack.Path);
		string conflicts = OptionalDependencies.FormatConflicts(OptionalDependencies.FindConflicts(pack.OptionalMods, enabledPaths, pack.MainProvidedModIds, pack.MainIncompatibleModIds));
		if (!string.IsNullOrEmpty(conflicts))
		{
			StatusText.Text = conflicts;
			await AppDialogs.Alert(this, conflicts);
			return;
		}
		IReadOnlyCollection<string> expanded = OptionalDependencies.Expand(pack.OptionalMods, enabledPaths, pack.MainProvidedModIds, pack.MainIncompatibleModIds);
		_settings.SetEnabledOptionalMods(pack.Path, expanded);
		string blocked = OptionalDependencies.BlockedMessage(pack.OptionalMods, pack.MainProvidedModIds, pack.MainIncompatibleModIds, expanded);
		if (!string.IsNullOrEmpty(blocked))
		{
			SettingsStore.Save(AppPaths.SettingsPath, _settings);
			ShowDetails();
			StatusText.Text = blocked;
			await AppDialogs.Alert(this, blocked);
			return;
		}
		IReadOnlyList<MissingOptionalDependency> missing = OptionalDependencies.Missing(pack.OptionalMods, pack.MainProvidedModIds, expanded);
		if (missing.Count > 0)
		{
			SettingsStore.Save(AppPaths.SettingsPath, _settings);
			ShowDetails();
			string message = OptionalDependencies.FormatMissing(missing);
			StatusText.Text = message;
			await AppDialogs.Alert(this, message);
			return;
		}
		string instance = InstanceStore.Allocate(AppPaths.InstancesRoot, pack.Name, pack.Path);
		Directory.CreateDirectory(instance);
		InstanceStore.WriteMarker(instance, pack.Name, pack.Path);
		IReadOnlyList<string> jars = pack.JarsForPlay(expanded);
		int enabledOptional = pack.OptionalMods.Count(mod => jars.Any(jar => PathSafety.Same(jar, mod.Path)));
		InstanceSyncResult sync = await Task.Run(() => InstanceStore.MirrorJars(instance, jars, AppPaths.MinecraftRoot));
		int ramGb = RamLimits.Clamp(_settings.RamFor(pack.Path), _totalRamGb);
		string javaArgs = JavaMemoryArgs.Apply(_settings.JavaArgs, ramGb);
		ProfileUpdateResult profile = LauncherProfileEditor.Upsert(AppPaths.LauncherProfilesPath, new ProfileUpdate(pack.Name, instance, match.Id, javaArgs), DateTimeOffset.Now);
		KeepBackup(profile.BackupPath);
		_settings.LastUsedFolder = pack.Path;
		SettingsStore.Save(AppPaths.SettingsPath, _settings);
		row.Match = match;
		row.Installed = match.Id;
		ShowDetails();
		string opened = StartMinecraftLauncher();
		string optionalNote = pack.OptionalMods.Count == 0 ? "" : $", {enabledOptional} of {pack.OptionalMods.Count} optional";
		StatusText.Text = $"Profile \"{profile.ProfileName}\" is ready ({sync.Copied} jars copied, {sync.Removed} removed, {ramGb} GB{optionalNote}). {opened} Select that profile and press Play.";
	}

	private async Task ImportAsync()
	{
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			StatusText.Text = "Select a mod folder first.";
			return;
		}
		ImportWorldWindow importWindow = new ImportWorldWindow(AppPaths.VanillaSavesDirectory);
		bool accepted = await importWindow.ShowDialog<bool>(this);
		if (accepted && !string.IsNullOrWhiteSpace(importWindow.ChosenWorldPath))
		{
			string instance = InstanceStore.Allocate(AppPaths.InstancesRoot, row.Name, row.FolderPath);
			Directory.CreateDirectory(instance);
			InstanceStore.WriteMarker(instance, row.Name, row.FolderPath);
			string source = importWindow.ChosenWorldPath;
			string copied = await Task.Run(() => WorldImporter.CopyWorld(source, instance, AppPaths.MinecraftRoot));
			StatusText.Text = "Copied the world to " + copied + ". The original is still in place.";
		}
	}

	private async Task InstallAsync()
	{
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			return;
		}
		if (string.IsNullOrWhiteSpace(row.Pack.MinecraftVersion) || !row.Pack.Loader.CanInstall())
		{
			StatusText.Text = "This folder does not have a known loader and Minecraft version to install.";
			return;
		}
		string prompt = $"Download and run the official {row.Pack.Loader.DisplayName()} installer for Minecraft {row.Pack.MinecraftVersion}?\n\nThe installer puts the loader into {AppPaths.MinecraftChildLabel("versions")}. ModFolderLauncher does not change {AppPaths.MinecraftChildLabel("mods")}.";
		if (!await AppDialogs.Confirm(this, prompt, "Install loader"))
		{
			return;
		}
		Progress<string> progress = new Progress<string>(text => StatusText.Text = text);
		InstallerRequest request = await InstallerClient.ResolveAsync(row.Pack.Loader, row.Pack.MinecraftVersion, CancellationToken.None);
		string jar = await InstallerClient.DownloadAsync(request, AppPaths.InstallersRoot, progress, CancellationToken.None);
		string? java = JavaLocator.Find(_settings.JavaPath, AppPaths.MinecraftRoot);
		if (java == null)
		{
			StatusText.Text = "Downloaded " + jar + ", but Java was not found. Install a JDK, or set javaPath in settings.json, then run the jar yourself.";
			return;
		}
		ProcessStartInfo start = new ProcessStartInfo
		{
			FileName = java,
			WorkingDirectory = Path.GetDirectoryName(jar) ?? AppPaths.InstallersRoot,
			UseShellExecute = false
		};
		start.ArgumentList.Add("-jar");
		start.ArgumentList.Add(jar);
		foreach (string argument in request.ArgumentsAfterJar)
		{
			start.ArgumentList.Add(argument);
		}
		Process? process = Process.Start(start);
		StatusText.Text = "Running the " + request.DisplayName + " installer. When it finishes, this list will refresh the installed versions.";
		if (process != null)
		{
			_ = WatchInstallerAsync(process);
		}
	}

	private async Task WatchInstallerAsync(Process process)
	{
		try
		{
			await process.WaitForExitAsync();
			await Dispatcher.UIThread.InvokeAsync(RefreshInstalled);
		}
		catch (Exception ex)
		{
			await Dispatcher.UIThread.InvokeAsync(() => StatusText.Text = ex.Message);
		}
	}

	private void RefreshInstalled()
	{
		_installed = InstalledVersionCatalog.Scan(AppPaths.VersionsDirectory);
		foreach (ModpackRow row in _rows)
		{
			ApplyMatch(row);
		}
		ShowDetails();
		StatusText.Text = "Checked " + AppPaths.MinecraftChildLabel("versions") + " for installed loaders.";
	}

	private static string StartMinecraftLauncher()
	{
		return MinecraftLauncherLocator.Start();
	}

	private static void KeepBackup(string? backupPath)
	{
		if (!string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath))
		{
			Directory.CreateDirectory(AppPaths.BackupsRoot);
			File.Copy(backupPath, Path.Combine(AppPaths.BackupsRoot, Path.GetFileName(backupPath)), overwrite: true);
		}
	}

	private void ApplyMatch(ModpackRow row)
	{
		row.Match = LoaderVersionMatcher.PickBest(_installed, row.Pack.Loader, row.Pack.MinecraftVersion);
		row.Installed = row.Match?.Id ?? "Not installed";
	}

	private void ConfigureRamRange()
	{
		_ramUi = true;
		try
		{
			RamSlider.Minimum = 2;
			RamSlider.Maximum = RamLimits.MaximumGb(_totalRamGb);
			RamSlider.TickFrequency = 1;
			RamSlider.IsSnapToTickEnabled = true;
			RamSlider.SmallChange = 1;
			RamSlider.LargeChange = 1;
		}
		finally
		{
			_ramUi = false;
		}
	}

	private void ShowRamControl()
	{
		ModpackRow? row = SelectedRow();
		int ramGb = RamLimits.Clamp(row == null ? _settings.DefaultRamGb.GetValueOrDefault(8) : _settings.RamFor(row.FolderPath), _totalRamGb);
		int maxGb = RamLimits.MaximumGb(_totalRamGb);
		_ramUi = true;
		try
		{
			if (Math.Abs(RamSlider.Maximum - maxGb) > double.Epsilon)
			{
				RamSlider.Maximum = maxGb;
			}
			RamSlider.Value = ramGb;
			RamBox.Text = ramGb.ToString();
		}
		finally
		{
			_ramUi = false;
		}
		RamLabel.Text = row == null ? "Default RAM" : "RAM for " + row.Name;
		if (_totalRamGb > 0)
		{
			string note = row == null
				? "Default for every folder that does not have its own value."
				: (_settings.HasFolderRam(row.FolderPath) ? "Saved for " + row.Name + " only." : "Using the default for " + row.Name + ".");
			RamHint.Text = $"{note} This PC has {_totalRamGb} GB, so the range is 2–{maxGb} GB.";
		}
		else
		{
			RamHint.Text = $"Total RAM could not be detected. The range is 2–{maxGb} GB.";
		}
		if (RamLimits.ExceedsComfort(ramGb, _totalRamGb))
		{
			RamWarning.Text = $"{ramGb} GB is past 75% of this PC's {_totalRamGb} GB. Leave memory for the rest of the system.";
			RamWarning.IsVisible = true;
		}
		else
		{
			RamWarning.IsVisible = false;
		}
		UseDefaultButton.IsEnabled = !_busy && row != null && _settings.HasFolderRam(row.FolderPath);
	}

	private void CommitRamBox()
	{
		if (!int.TryParse(RamBox.Text?.Trim(), out int value))
		{
			ShowRamControl();
		}
		else
		{
			CommitRam(value);
		}
	}

	private void CommitRam(int ramGb)
	{
		ramGb = RamLimits.Clamp(ramGb, _totalRamGb);
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			_settings.DefaultRamGb = ramGb;
		}
		else
		{
			_settings.SetFolderRam(row.FolderPath, ramGb);
		}
		SettingsStore.Save(AppPaths.SettingsPath, _settings);
		RefreshRamColumn();
		ShowDetails();
	}

	private void ApplyDisplayedRam(int ramGb)
	{
		ramGb = RamLimits.Clamp(ramGb, _totalRamGb);
		ModpackRow? row = SelectedRow();
		int current = RamLimits.Clamp(row == null ? _settings.DefaultRamGb.GetValueOrDefault(8) : _settings.RamFor(row.FolderPath), _totalRamGb);
		if (ramGb != current)
		{
			if (row == null)
			{
				_settings.DefaultRamGb = ramGb;
			}
			else
			{
				_settings.SetFolderRam(row.FolderPath, ramGb);
			}
		}
	}

	private void ApplyRam(ModpackRow row)
	{
		row.Ram = $"{RamLimits.Clamp(_settings.RamFor(row.FolderPath), _totalRamGb)} GB";
	}

	private void RefreshRamColumn()
	{
		foreach (ModpackRow row in _rows)
		{
			ApplyRam(row);
		}
	}

	private void ShowDetails()
	{
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			DetailTitle.Text = "No folder selected";
			DetailBody.Text = "Scan finds folders that contain mod jars, including jars in subfolders. The RAM slider edits the default until you select a folder.";
			InstallButton.IsVisible = false;
			ShowRamControl();
			ShowOptionalMods();
			return;
		}
		DetailTitle.Text = row.Name;
		string version = row.Pack.MinecraftVersion ?? "unknown version";
		string matchText = row.Match == null ? "No matching loader is installed." : "Will use " + row.Match.Id + ".";
		int ramGb = RamLimits.Clamp(_settings.RamFor(row.FolderPath), _totalRamGb);
		string memoryArgs = JavaMemoryArgs.Apply(null, ramGb);
		DetailBody.Text = $"{row.FolderPath}\n{row.Loader} · Minecraft {version} · {row.Mods} mod jars. Play writes {memoryArgs}. {matchText}";
		bool canInstall = row.Match == null && row.Pack.Loader.CanInstall() && !string.IsNullOrWhiteSpace(row.Pack.MinecraftVersion);
		InstallButton.IsVisible = canInstall;
		InstallButton.Content = row.Pack.Loader switch
		{
			ModLoaderKind.NeoForge => "Install NeoForge",
			ModLoaderKind.Fabric => "Install Fabric",
			ModLoaderKind.Forge or ModLoaderKind.LegacyForge => "Install Forge",
			_ => "Install loader"
		};
		ShowRamControl();
		ShowOptionalMods();
	}

	private void ShowOptionalMods()
	{
		_optionalChoices.Clear();
		ModpackRow? row = SelectedRow();
		if (row == null || row.Pack.OptionalMods.Count == 0)
		{
			OptionalPanel.IsVisible = false;
			return;
		}
		IReadOnlyCollection<string> enabled = OptionalDependencies.Expand(row.Pack.OptionalMods, _settings.OptionalModsFor(row.FolderPath), row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds);
		foreach (OptionalMod optionalMod in row.Pack.OptionalMods)
		{
			_optionalChoices.Add(new OptionalModChoice
			{
				Path = optionalMod.Path,
				DisplayName = optionalMod.DisplayName,
				IsEnabled = enabled.Contains(PathSafety.Full(optionalMod.Path))
			});
		}
		HashSet<string> saved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string item in _settings.OptionalModsFor(row.FolderPath))
		{
			saved.Add(PathSafety.Full(item));
		}
		ApplyOptionalLocks(row);
		OptionalPanel.IsVisible = true;
		if (enabled.Count != saved.Count || enabled.Any(path => !saved.Contains(path)))
		{
			_settings.SetEnabledOptionalMods(row.FolderPath, enabled);
			SettingsStore.Save(AppPaths.SettingsPath, _settings);
		}
		string conflicts = OptionalDependencies.FormatConflicts(OptionalDependencies.FindConflicts(row.Pack.OptionalMods, enabled, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds));
		string blocked = OptionalDependencies.BlockedMessage(row.Pack.OptionalMods, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds, enabled);
		if (!string.IsNullOrEmpty(conflicts) || !string.IsNullOrEmpty(blocked))
		{
			StatusText.Text = string.Join("\n", new[] { conflicts, blocked }.Where(text => !string.IsNullOrEmpty(text)));
		}
	}

	private void OptionalMod_Click(object? sender, RoutedEventArgs e)
	{
		if (sender is not CheckBox { DataContext: OptionalModChoice choice } checkBox)
		{
			return;
		}
		ModpackRow? row = SelectedRow();
		if (row == null)
		{
			return;
		}
		OptionalMod? optionalMod = row.Pack.OptionalMods.FirstOrDefault(item => PathSafety.Same(item.Path, choice.Path));
		if (optionalMod == null)
		{
			return;
		}
		if (checkBox.IsChecked != true)
		{
			IReadOnlyList<string> requiredBy = OptionalDependencies.RequiredByNames(optionalMod, row.Pack.OptionalMods, CheckedPaths(), row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds);
			if (requiredBy.Count > 0)
			{
				checkBox.IsChecked = true;
				choice.IsEnabled = true;
				choice.IsLocked = true;
				choice.RequirementTip = OptionalDependencies.FormatTooltip(requiredBy, OptionalDependencies.ConflictNames(optionalMod, row.Pack.OptionalMods, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds));
			}
			else
			{
				choice.IsEnabled = false;
				IReadOnlyCollection<string> expanded = OptionalDependencies.Expand(row.Pack.OptionalMods, CheckedPaths(), row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds);
				ApplyOptionalEnabled(expanded);
				_settings.SetEnabledOptionalMods(row.FolderPath, expanded);
				SettingsStore.Save(AppPaths.SettingsPath, _settings);
				ApplyOptionalLocks(row);
			}
		}
		else
		{
			choice.IsEnabled = true;
			OptionalCheckResult result = OptionalDependencies.Check(row.Pack.OptionalMods, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds, CheckedPaths(), choice.Path);
			ApplyOptionalEnabled(result.Enabled);
			_settings.SetEnabledOptionalMods(row.FolderPath, result.Enabled);
			SettingsStore.Save(AppPaths.SettingsPath, _settings);
			ApplyOptionalLocks(row);
			if (!string.IsNullOrEmpty(result.Error))
			{
				StatusText.Text = string.IsNullOrEmpty(result.Notice) ? result.Error : result.Notice + "\n" + result.Error;
				_ = AppDialogs.Alert(this, result.Error);
			}
			else if (!string.IsNullOrEmpty(result.Notice))
			{
				StatusText.Text = result.Notice;
			}
		}
	}

	private void ApplyOptionalEnabled(IReadOnlyCollection<string> enabled)
	{
		foreach (OptionalModChoice choice in _optionalChoices)
		{
			choice.IsEnabled = enabled.Contains(PathSafety.Full(choice.Path));
		}
	}

	private void ApplyOptionalLocks(ModpackRow row)
	{
		List<string> enabledPaths = CheckedPaths().ToList();
		foreach (OptionalModChoice choice in _optionalChoices)
		{
			OptionalMod? optionalMod = row.Pack.OptionalMods.FirstOrDefault(item => PathSafety.Same(item.Path, choice.Path));
			if (optionalMod == null)
			{
				choice.IsLocked = false;
				choice.RequirementTip = null;
				continue;
			}
			IReadOnlyList<string> conflicts = OptionalDependencies.ConflictNames(optionalMod, row.Pack.OptionalMods, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds);
			if (!choice.IsEnabled)
			{
				choice.IsLocked = false;
				choice.RequirementTip = OptionalDependencies.FormatTooltip(Array.Empty<string>(), conflicts);
			}
			else
			{
				IReadOnlyList<string> requiredBy = OptionalDependencies.RequiredByNames(optionalMod, row.Pack.OptionalMods, enabledPaths, row.Pack.MainProvidedModIds, row.Pack.MainIncompatibleModIds);
				choice.IsLocked = requiredBy.Count > 0;
				choice.RequirementTip = OptionalDependencies.FormatTooltip(requiredBy, conflicts);
			}
		}
	}

	private IEnumerable<string> CheckedPaths()
	{
		return _optionalChoices.Where(item => item.IsEnabled).Select(item => item.Path);
	}

	private ModpackRow? SelectedRow()
	{
		return PackGrid.SelectedItem as ModpackRow;
	}

	private void SelectRememberedFolder()
	{
		if (string.IsNullOrWhiteSpace(_settings.LastUsedFolder))
		{
			return;
		}
		ModpackRow? row = _rows.FirstOrDefault(item => PathSafety.Same(item.FolderPath, _settings.LastUsedFolder));
		if (row != null)
		{
			PackGrid.SelectedItem = row;
		}
	}

	private void ShowSettings()
	{
		ShowLocations();
		JavaArgsBox.Text = _settings.JavaArgs;
		DepthBox.Text = _settings.MaxScanDepth.ToString();
		ShowRamControl();
	}

	private void ShowLocations()
	{
		LocationsList.ItemsSource = null;
		LocationsList.ItemsSource = _settings.ScanRoots.ToList();
	}

	private bool TryReadSettings(out string error)
	{
		error = "";
		if (!int.TryParse(DepthBox.Text?.Trim(), out int depth) || depth < 1 || depth > 20)
		{
			error = "Depth must be a number from 1 to 20.";
			return false;
		}
		if (!int.TryParse(RamBox.Text?.Trim(), out int ramGb))
		{
			error = "RAM must be a whole number of gigabytes.";
			return false;
		}
		_settings.JavaArgs = JavaArgsBox.Text ?? "";
		_settings.MaxScanDepth = depth;
		ApplyDisplayedRam(ramGb);
		_settings.Normalize();
		RefreshRamColumn();
		ShowSettings();
		SettingsStore.Save(AppPaths.SettingsPath, _settings);
		return true;
	}

	private async Task RunActionAsync(Func<Task> action)
	{
		if (_busy)
		{
			return;
		}
		SetBusy(busy: true, scanning: false);
		try
		{
			await action();
		}
		catch (Exception ex)
		{
			StatusText.Text = ex.Message;
			await AppDialogs.Alert(this, ex.Message);
		}
		finally
		{
			SetBusy(busy: false, scanning: false);
		}
	}

	private void SetBusy(bool busy, bool scanning)
	{
		_busy = busy;
		PlayButton.IsEnabled = !busy;
		ImportButton.IsEnabled = !busy;
		InstallButton.IsEnabled = !busy;
		LocationsList.IsEnabled = !busy;
		AddLocationButton.IsEnabled = !busy;
		RemoveLocationButton.IsEnabled = !busy;
		JavaArgsBox.IsEnabled = !busy;
		DepthBox.IsEnabled = !busy;
		RamSlider.IsEnabled = !busy;
		RamBox.IsEnabled = !busy;
		OptionalList.IsEnabled = !busy;
		if (busy)
		{
			UseDefaultButton.IsEnabled = false;
		}
		else
		{
			ShowRamControl();
		}
		ScanButton.Content = scanning ? "Cancel" : "Scan";
		ScanButton.IsEnabled = true;
		ScanProgress.IsVisible = scanning;
	}
}
