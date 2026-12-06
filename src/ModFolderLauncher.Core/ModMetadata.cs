using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record ModMetadata(ModLoaderKind Loader, string? MinecraftVersion, string? RawVersionRange, string? ModId, string? DisplayName = null, IReadOnlyList<string>? RequiredModIds = null, IReadOnlyList<string>? ProvidedModIds = null, IReadOnlyList<string>? IncompatibleModIds = null);
