namespace ModFolderLauncher.Core;

public sealed record InstalledLoader(string Id, ModLoaderKind Loader, string? MinecraftVersion, string? LoaderVersion);
