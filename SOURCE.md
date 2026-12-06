# Where this source came from

ModFolderLauncher 1.1.0 was originally a Windows-only .NET 8 WPF app (informational version `1.1.0+531a42c90a343c4d0dab17b9e2473adbaf48d041`). No original project tree was available when this repository was published, so the 1.2.0 source was recovered from that published Windows build and ported from WPF to [Avalonia](https://avaloniaui.net/) so the same codebase runs on Windows, macOS, and Linux.

The Core library and window behavior were decompiled from the 1.1.0 assemblies. The WPF layout was reconstructed from the compiled BAML (control names, colors, and copy) and reimplemented in Avalonia. Platform-specific pieces that were Windows-only in 1.1.0 — app and Minecraft paths, launcher lookup, Java search, physical RAM, folder picker, and opening the official launcher — now branch by operating system. Windows path behavior is unchanged.

This tree does not include prebuilt app bundles or third-party runtime binaries. Restore NuGet packages (including [Tomlyn](https://github.com/xoofx/Tomlyn), used to read TOML mod metadata) when you build.
