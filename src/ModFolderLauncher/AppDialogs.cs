using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ModFolderLauncher;

internal static class AppDialogs
{
	public static Task Alert(Window owner, string message, string title = "ModFolderLauncher")
	{
		return Show(owner, message, title, confirmOnly: true);
	}

	public static Task<bool> Confirm(Window owner, string message, string title)
	{
		return Show(owner, message, title, confirmOnly: false);
	}

	private static async Task<bool> Show(Window owner, string message, string title, bool confirmOnly)
	{
		Window dialog = new Window
		{
			Title = title,
			Width = 460,
			SizeToContent = SizeToContent.Height,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			CanResize = false,
			Background = owner.Background,
			Foreground = owner.Foreground
		};
		bool accepted = false;
		TextBlock body = new TextBlock
		{
			Text = message,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Avalonia.Thickness(0, 0, 0, 16)
		};
		Button ok = new Button
		{
			Content = confirmOnly ? "OK" : "OK",
			Classes = { "primary" },
			Margin = new Avalonia.Thickness(8, 0, 0, 0)
		};
		ok.Click += (_, _) =>
		{
			accepted = true;
			dialog.Close(true);
		};
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		if (!confirmOnly)
		{
			Button cancel = new Button
			{
				Content = "Cancel",
				Classes = { "quiet" }
			};
			cancel.Click += (_, _) => dialog.Close(false);
			buttons.Children.Add(cancel);
		}
		buttons.Children.Add(ok);
		dialog.Content = new StackPanel
		{
			Margin = new Avalonia.Thickness(20),
			Children = { body, buttons }
		};
		dialog.KeyDown += (_, e) =>
		{
			if (e.Key == Avalonia.Input.Key.Escape)
			{
				dialog.Close(false);
			}
			else if (e.Key == Avalonia.Input.Key.Enter)
			{
				accepted = true;
				dialog.Close(true);
			}
		};
		await dialog.ShowDialog(owner);
		return accepted;
	}
}
