# Mousse LARP Launcher

A standalone Windows launcher for the LARP compatibility layer. Choose an NVIDIA or AMD Radeon EXE in English (`EN`) or Simplified Chinese (`ZH-CN`).

## Getting started

1. Open the matching Mousse launcher. Choose your game folder containing `game_scarlett_master.exe`.
2. Choose Series X or Series S and click **Start game**. The first public launch fetches the LARP runtime (v1.1.9 for NVIDIA, v1.1.8-amd for Radeon) and SDL from their release servers and verifies the published SHA-256 checksums. The launcher caches these files for future launches.
3. The game may compile pipelines on its first run. **Start fullscreen** enables borderless fullscreen. Press **Alt + Enter** in game to toggle windowed mode.

The launcher remembers the game folder and suggests a console preset based on detected dedicated VRAM. Open **F10 → Picture → Frame-rate cap** to select 30, 40 or 60 FPS. The NVIDIA build also has 1 GB, 2 GB and restore-default shader heap controls. Windows asks for administrator approval only when those controls change the driver profile.

In **Advanced settings**, try **8 ms (experimental)** under Pipeline wait for shader compilation hitches in new areas. The default uses the upstream wait policy. Changes apply the next time you start the game.

To use the optional [Menyoo DX12 trainer](https://github.com/joeplenty/menyoo-dx12/releases/tag/v3.1.0), tick **Menyoo trainer (F7)** and press **F7** in game. The English EXEs start with the built-in English trainer menu. The Simplified Chinese EXEs include the corresponding localization. The public launcher fetches and verifies the original Menyoo package on first use and prepares it separately from the stock runtime.

The public package contains the launcher binaries, source and original artwork. Use your own game files and display driver. The LARP runtime comes from [LARP Releases](https://github.com/gamingwithhomie/larp/releases) and [SDL Releases](https://github.com/libsdl-org/SDL/releases/tag/release-3.4.20).

## Saves, logs and cache

- The profile is under `LARP数据\profile` beside this launcher. Save data is in `data\7952987A`, and the launch log is in `logs\play.log`. An existing Mousse profile beside the launcher is reused.
- The renderer cache is under `LARP Cache` in the selected game folder. NVIDIA and Radeon use separate, versioned subfolders. Keep the existing cache. NVIDIA can reuse the 1.1.7/1.1.8 cache. AMD recompiles most graphics pipelines on the first launch after upgrading from 1.1.7-amd.

## Build from source

On 64-bit Windows with .NET Framework installed, run the following in PowerShell from the repository root.

```powershell
.\build.ps1
```

All four EXEs are written to `dist`. The build uses the Windows .NET Framework C# compiler and has no build-time package downloads. See [runtime source and build notes](CORE.md) to include the F10 fixes. Use `-CoverPath` and `-IconPath` to substitute artwork for a personal build. `-RuntimeBundleRoot` supports local offline builds with `runtime.zip` and its SHA-256 in `runtime.version` in the `nvidia` and `amd` subfolders.

For Chinese Menyoo support, pass `-MenyooChineseOverlay` with a ZIP containing `dxgi.dll` built from the patched `Menyoo-DX12-zh-CN-source.zip` release asset and the supplied `zh-CN.json` at its root. `-MenyooArchivePath` optionally embeds the verified original `Menyoo-DX12-v3.1.0-Windows-x64.zip` for personal offline builds.

## Credits and license

The Mousse launcher source is available under GPL-3.0-or-later. The [LARP project](https://github.com/gamingwithhomie/larp) preserves CNF's original compatibility layer and carries the community-maintained updates. LARP is based on [VIctory](https://github.com/Marvisak/VIctory). This launcher is maintained independently.
