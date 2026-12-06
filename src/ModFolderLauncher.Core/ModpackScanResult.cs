using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record ModpackScanResult(IReadOnlyList<ModpackFolder> Folders, IReadOnlyList<string> Warnings);
