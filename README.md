# ModFolderLauncher

A desktop app that scans folders of Minecraft mod jars, copies the enabled ones into a private instance, writes an official-launcher profile named `MFL - <folder>`, and opens the [Minecraft Launcher](https://www.minecraft.net/download). Optional toggle jars live in a pack’s `optional\` folder and are remembered in settings.

Version **1.2.0** is a cross-platform [Avalonia](https://avaloniaui.net/) port of the original Windows 1.1.0 WPF app. The same project builds for Windows, macOS (Apple Silicon and Intel), and Linux.

See [SOURCE.md](SOURCE.md) for how this tree was recovered and ported. Licensed under the [MIT License](LICENSE). Copyright (c) 2026 Jaegar Smith.

## Requirements

- The official Minecraft Launcher already installed
- [.NET 8 SDK](https://dot.net/download) to build or run from source

The app talks only to the official launcher (profiles under the normal Minecraft data folder). Third-party launchers such as Prism, CurseForge, Modrinth, or MultiMC are not supported.

## Build and run

From the repository root:

```bash
dotnet build ModFolderLauncher.sln -c Release
dotnet run --project src/ModFolderLauncher -c Release
```

On a Mac you can also copy the project folder over and double-click `run_mac.command`. If macOS blocks it, right-click the file → **Open** → **Open**.

To package unsigned `.app` bundles (Apple Silicon and Intel):

```bash
bash scripts/build-mac.sh
```

That writes zips under `mac-packages/`. Unsigned apps are blocked by Gatekeeper if you only double-click them; right-click → **Open** the first time. A GitHub Actions workflow (`.github/workflows/build-macos.yml`) runs the same script and uploads the zips as artifacts.

The first time you press Play, pick the `MFL - …` profile in the Minecraft Launcher.

## Paths

| | Windows | macOS | Linux |
|---|---|---|---|
| App settings, instances, backups | `%APPDATA%\ModFolderLauncher` | `~/Library/Application Support/ModFolderLauncher` | `~/.config/ModFolderLauncher` |
| Minecraft data | `%APPDATA%\.minecraft` | `~/Library/Application Support/minecraft` | `~/.minecraft` |
| Open the launcher | `MinecraftLauncher.exe` or `minecraft:` | `open` on `Minecraft.app` / `Minecraft Launcher.app`, or `open -a "Minecraft"` | `minecraft-launcher` if installed |

You choose which folders to scan. Typical setups keep each world or server’s mods in their own folder, with optional jars in an `optional` subfolder.

## Features

- Scan chosen roots for modpack folders (jars plus optional extras)
- Optional mod toggles, remembered per pack
- Private instance copy so the official `.minecraft\mods` folder is left alone
- Writes `MFL - <folder>` profiles into the official launcher
- Can install Fabric, Forge, or NeoForge loaders when a pack needs one
- Import worlds into an instance
- Memory slider written into the profile’s Java args
