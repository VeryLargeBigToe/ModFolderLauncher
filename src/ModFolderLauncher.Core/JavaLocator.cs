using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ModFolderLauncher.Core;

public static class JavaLocator
{
	public readonly record struct JavaScore(int Major, int Minor, bool Is64Bit);

	public static string? PickBest(IEnumerable<string> javaExecutables)
	{
		return (from path in javaExecutables
			where !string.IsNullOrWhiteSpace(path)
			select (Path: path, Score: Score(path)) into item
			orderby item.Score.Major descending, item.Score.Minor descending, item.Score.Is64Bit descending
			select item.Path).FirstOrDefault();
	}

	public static JavaScore Score(string path)
	{
		bool is64Bit = path.Contains("x64", StringComparison.OrdinalIgnoreCase) || path.Contains("amd64", StringComparison.OrdinalIgnoreCase);
		if (path.Contains("x86", StringComparison.OrdinalIgnoreCase) && !path.Contains("x64", StringComparison.OrdinalIgnoreCase))
		{
			is64Bit = false;
		}
		Match match = Regex.Match(path, "(?:jdk|jre|java)-?(\\d+)(?:\\.(\\d+))?", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			match = Regex.Match(path, "(\\d{2})(?:\\.(\\d+))?");
		}
		int result;
		int major = ((match.Success && int.TryParse(match.Groups[1].Value, out result)) ? result : 0);
		int result2;
		int minor = ((match.Success && match.Groups[2].Success && int.TryParse(match.Groups[2].Value, out result2)) ? result2 : 0);
		return new JavaScore(major, minor, is64Bit);
	}

	public static string? Choose(IEnumerable<(string Path, int? Major)> candidates)
	{
		List<(string Path, int? Major)> list = new List<(string Path, int? Major)>();
		foreach (var candidate in candidates)
		{
			if (!string.IsNullOrWhiteSpace(candidate.Path) && !list.Any(existing => string.Equals(existing.Path, candidate.Path, StringComparison.OrdinalIgnoreCase)))
			{
				list.Add(candidate);
			}
		}
		List<(string Path, int? Major)> java17 = list.Where(candidate => candidate.Major >= 17).ToList();
		if (java17.Count > 0)
		{
			return (from candidate in java17
				orderby candidate.Major descending, Score(candidate.Path).Minor descending, Score(candidate.Path).Is64Bit descending
				select candidate.Path).First();
		}
		return PickBest(list.Select(candidate => candidate.Path));
	}

	public static int? ParseJavaMajor(string? versionOutput)
	{
		if (string.IsNullOrWhiteSpace(versionOutput))
		{
			return null;
		}
		Match match = Regex.Match(versionOutput, "version\\s+\"(?<major>\\d+)(?:\\.(?<minor>\\d+))?", RegexOptions.IgnoreCase);
		if (!match.Success || !int.TryParse(match.Groups["major"].Value, out var result))
		{
			return null;
		}
		if (result == 1 && match.Groups["minor"].Success && int.TryParse(match.Groups["minor"].Value, out var result2))
		{
			return result2;
		}
		return result;
	}

	public static int? ReadJavaMajor(string javaExecutable)
	{
		if (string.IsNullOrWhiteSpace(javaExecutable))
		{
			return null;
		}
		try
		{
			using Process process = Process.Start(new ProcessStartInfo
			{
				FileName = javaExecutable,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				ArgumentList = { "-version" }
			});
			if (process == null)
			{
				return null;
			}
			Task<string> task = process.StandardError.ReadToEndAsync();
			Task<string> task2 = process.StandardOutput.ReadToEndAsync();
			if (!process.WaitForExit(4000))
			{
				try
				{
					process.Kill(entireProcessTree: true);
				}
				catch (Exception ex) when (((ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
				{
				}
				return null;
			}
			return ParseJavaMajor(task.GetAwaiter().GetResult() + "\n" + task2.GetAwaiter().GetResult());
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is InvalidOperationException || ex2 is Win32Exception) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static string? Find(string? configuredPath, string minecraftDirectory, Func<string, int?>? readMajor = null)
	{
		Func<string, int?> readMajor2 = readMajor;
		if (readMajor2 == null)
		{
			readMajor2 = ReadJavaMajor;
		}
		List<string> candidates = new List<string>();
		Add(configuredPath);
		string environmentVariable = Environment.GetEnvironmentVariable("JAVA_HOME");
		if (!string.IsNullOrWhiteSpace(environmentVariable))
		{
			Add(Path.Combine(environmentVariable, "bin", OperatingSystem.IsWindows() ? "java.exe" : "java"));
		}
		string environmentVariable2 = Environment.GetEnvironmentVariable("PATH");
		if (!string.IsNullOrWhiteSpace(environmentVariable2))
		{
			string[] array = environmentVariable2.Split(Path.PathSeparator);
			foreach (string text in array)
			{
				if (!string.IsNullOrWhiteSpace(text))
				{
					Add(Path.Combine(text.Trim(), OperatingSystem.IsWindows() ? "java.exe" : "java"));
				}
			}
		}
		List<string> list = new List<string>();
		foreach (string item in SearchRoots(minecraftDirectory))
		{
			Collect(item, list, 0);
		}
		foreach (string item2 in list)
		{
			Add(item2);
		}
		return Choose(candidates.Select((string path) => (path: path, readMajor2(path))));
		void Add(string? path)
		{
			string path2 = path;
			if (!string.IsNullOrWhiteSpace(path2) && File.Exists(path2) && !candidates.Any((string existing) => PathSafety.Same(existing, path2)))
			{
				candidates.Add(path2);
			}
		}
	}

	private static IEnumerable<string> SearchRoots(string minecraftDirectory)
	{
		List<string> list = new List<string>();
		list.Add(Path.Combine(minecraftDirectory, "runtime"));
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		if (OperatingSystem.IsWindows())
		{
			string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			list.Add(Path.Combine(localApp, "Packages", "Microsoft.4297127D64EC6_8wekyb3d8bbwe", "LocalCache", "Local", "runtime"));
			list.Add(Path.Combine(programFiles, "Java"));
			list.Add(Path.Combine(programFiles, "Eclipse Adoptium"));
			list.Add(Path.Combine(programFiles, "Microsoft"));
			list.Add(Path.Combine(programFiles, "BellSoft"));
			list.Add(Path.Combine(programFiles, "Zulu"));
			list.Add(Path.Combine(programFiles, "Amazon Corretto"));
		}
		else if (OperatingSystem.IsMacOS())
		{
			list.Add(Path.Combine(home, "Library", "Application Support", "minecraft", "runtime"));
			list.Add("/Library/Java/JavaVirtualMachines");
			list.Add(Path.Combine(home, "Library", "Java", "JavaVirtualMachines"));
			list.Add("/opt/homebrew/opt");
			list.Add("/usr/local/opt");
			list.Add("/Library/Java");
		}
		else
		{
			list.Add("/usr/lib/jvm");
			list.Add("/usr/lib64/jvm");
			list.Add(Path.Combine(home, ".sdkman", "candidates", "java"));
		}
		return list.Where(Directory.Exists);
	}

	private static void Collect(string directory, List<string> found, int depth)
	{
		if (depth > 6 || found.Count >= 40)
		{
			return;
		}
		try
		{
			string javaName = OperatingSystem.IsWindows() ? "java.exe" : "java";
			foreach (string item in Directory.EnumerateFiles(directory, javaName))
			{
				found.Add(item);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return;
		}
		if (depth == 6)
		{
			return;
		}
		try
		{
			foreach (string item2 in Directory.EnumerateDirectories(directory))
			{
				string fileName = Path.GetFileName(item2);
				if (!fileName.StartsWith('$') && !string.Equals(fileName, "WindowsApps", StringComparison.OrdinalIgnoreCase))
				{
					Collect(item2, found, depth + 1);
					if (found.Count >= 40)
					{
						break;
					}
				}
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
	}
}
