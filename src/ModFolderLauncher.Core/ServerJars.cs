using System;
using System.IO;

namespace ModFolderLauncher.Core;

public static class ServerJars
{
	public static bool IsServerJar(string path)
	{
		string text = Path.GetFileName(path).ToLowerInvariant();
		if (!text.EndsWith(".jar", StringComparison.Ordinal))
		{
			return false;
		}
		if (text == "server.jar" || text.StartsWith("minecraft_server", StringComparison.Ordinal))
		{
			return true;
		}
		if (text.StartsWith("paper-", StringComparison.Ordinal) || text.StartsWith("purpur-", StringComparison.Ordinal) || text.StartsWith("spigot-", StringComparison.Ordinal) || text.StartsWith("pufferfish-", StringComparison.Ordinal) || text.StartsWith("folia-", StringComparison.Ordinal) || text.StartsWith("bukkit-", StringComparison.Ordinal) || text.StartsWith("mohist-", StringComparison.Ordinal) || text.StartsWith("arclight-", StringComparison.Ordinal) || text.StartsWith("magma-", StringComparison.Ordinal) || text.StartsWith("fabric-server", StringComparison.Ordinal))
		{
			return true;
		}
		if (text.Contains("installer", StringComparison.Ordinal) && (text.StartsWith("forge-", StringComparison.Ordinal) || text.StartsWith("neoforge-", StringComparison.Ordinal) || text.StartsWith("fabric-installer", StringComparison.Ordinal)))
		{
			return true;
		}
		return false;
	}
}
