using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record InstallerRequest(string Url, string FileName, IReadOnlyList<string> ArgumentsAfterJar, string DisplayName);
