using System.Collections.Generic;

namespace ModFolderLauncher.Core;

public sealed record OptionalCheckResult(IReadOnlyCollection<string> Enabled, string? Notice, string? Error);
