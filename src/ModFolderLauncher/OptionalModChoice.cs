using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ModFolderLauncher;

public sealed class OptionalModChoice : INotifyPropertyChanged
{
	private bool _isEnabled;

	private bool _isLocked;

	private string? _requirementTip;

	public required string Path { get; init; }

	public required string DisplayName { get; init; }

	public bool IsEnabled
	{
		get
		{
			return _isEnabled;
		}
		set
		{
			Set(ref _isEnabled, value, "IsEnabled");
		}
	}

	public bool IsLocked
	{
		get
		{
			return _isLocked;
		}
		set
		{
			if (Set(ref _isLocked, value, "IsLocked"))
			{
				OnPropertyChanged("CanToggle");
			}
		}
	}

	public bool CanToggle => !IsLocked;

	public string? RequirementTip
	{
		get
		{
			return _requirementTip;
		}
		set
		{
			Set(ref _requirementTip, value, "RequirementTip");
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
		{
			return false;
		}
		field = value;
		OnPropertyChanged(propertyName);
		return true;
	}

	private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}
