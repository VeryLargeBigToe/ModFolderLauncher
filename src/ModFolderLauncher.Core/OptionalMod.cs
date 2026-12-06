using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record OptionalMod(string Path, string DisplayName, string? ModId, IReadOnlyList<string> ProvidedModIds, IReadOnlyList<string> RequiredModIds, IReadOnlyList<string> IncompatibleModIds);
