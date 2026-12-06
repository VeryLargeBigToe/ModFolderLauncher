using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record MissingOptionalDependency(string ModId, IReadOnlyList<string> NeededBy);
