using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

internal static class InstallerClient
{
	private static readonly HttpClient Http = CreateClient();

	public static async Task<InstallerRequest> ResolveAsync(ModLoaderKind loader, string minecraftVersion, CancellationToken cancellationToken)
	{
		switch (loader)
		{
		case ModLoaderKind.NeoForge:
		{
			string version = NeoForgeVersions.LatestForMinecraft(await GetStringAsync("https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml", cancellationToken), minecraftVersion)
				?? throw new InvalidOperationException("No NeoForge build was published for Minecraft " + minecraftVersion + ".");
			return new InstallerRequest(NeoForgeVersions.InstallerUrl(version), "neoforge-" + version + "-installer.jar", Array.Empty<string>(), "NeoForge " + version);
		}
		case ModLoaderKind.Forge:
		case ModLoaderKind.LegacyForge:
		{
			string build = ForgeVersions.PromoBuild(await GetStringAsync("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json", cancellationToken), minecraftVersion)
				?? throw new InvalidOperationException("Forge has no published build for Minecraft " + minecraftVersion + ".");
			string artifact = ForgeVersions.FindArtifactVersion(await GetStringAsync("https://maven.minecraftforge.net/net/minecraftforge/forge/maven-metadata.xml", cancellationToken), minecraftVersion, build)
				?? throw new InvalidOperationException($"Could not find the Forge {minecraftVersion}-{build} installer.");
			return new InstallerRequest(ForgeVersions.InstallerUrl(artifact), "forge-" + artifact + "-installer.jar", Array.Empty<string>(), "Forge " + artifact);
		}
		case ModLoaderKind.Fabric:
		{
			string url = FabricVersions.LatestInstallerUrl(await GetStringAsync("https://meta.fabricmc.net/v2/versions/installer", cancellationToken), out string installerVersion)
				?? throw new InvalidOperationException("The Fabric installer list was empty.");
			string loaderVersion = FabricVersions.LatestLoader(await GetStringAsync(FabricVersions.LoaderMetadataUrl(minecraftVersion), cancellationToken))
				?? throw new InvalidOperationException("No Fabric loader was published for Minecraft " + minecraftVersion + ".");
			return new InstallerRequest(url, "fabric-installer-" + installerVersion + ".jar", new[] { "client", "-mcversion", minecraftVersion, "-loader", loaderVersion }, "Fabric Loader " + loaderVersion + " for Minecraft " + minecraftVersion);
		}
		default:
			throw new InvalidOperationException("The loader for this folder is unknown, so there is no installer to run.");
		}
	}

	public static async Task<string> DownloadAsync(InstallerRequest request, string directory, IProgress<string>? progress, CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(directory);
		string destination = Path.Combine(directory, request.FileName);
		string temp = destination + ".part";
		progress?.Report("Downloading " + request.DisplayName + "…");
		try
		{
			using HttpResponseMessage response = await Http.GetAsync(request.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
			response.EnsureSuccessStatusCode();
			long? total = response.Content.Headers.ContentLength;
			await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
			await using (FileStream output = File.Create(temp))
			{
				byte[] buffer = new byte[81920];
				long readTotal = 0L;
				while (true)
				{
					int read = await input.ReadAsync(buffer, cancellationToken);
					if (read <= 0)
					{
						break;
					}
					await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
					readTotal += read;
					if (total is > 0)
					{
						int percent = (int)(readTotal * 100 / total.Value);
						progress?.Report($"Downloading {request.DisplayName}… {percent}%");
					}
				}
			}
			await using (FileStream check = File.OpenRead(temp))
			{
				byte[] header = new byte[2];
				if (await check.ReadAsync(header, cancellationToken) < 2 || header[0] != (byte)'P' || header[1] != (byte)'K')
				{
					throw new InvalidDataException("The download was not an installer jar.");
				}
			}
			File.Move(temp, destination, overwrite: true);
			return destination;
		}
		catch
		{
			if (File.Exists(temp))
			{
				File.Delete(temp);
			}
			throw;
		}
	}

	private static async Task<string> GetStringAsync(string url, CancellationToken cancellationToken)
	{
		using HttpResponseMessage response = await Http.GetAsync(url, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadAsStringAsync(cancellationToken);
	}

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromMinutes(10.0);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ModFolderLauncher/1.2");
		return httpClient;
	}
}
