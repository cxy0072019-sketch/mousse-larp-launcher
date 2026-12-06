# Mousse LARP Launcher

A standalone Windows launcher for the LARP compatibility layer. Download one [GPU package](https://github.com/cxy0072019-sketch/mousse-larp-launcher/releases/latest). Each ZIP contains English (`EN`) and Simplified Chinese (`ZH-CN`) launchers.

## Getting started

1. Open the matching Mousse launcher. Choose your game folder containing `game_scarlett_master.exe`.
2. Choose Series X or Series S and click **Start game**. The release includes the runtime, SDL and Menyoo. Both packages use launcher release 1.1.11 (r2.19). The runtime is v1.1.11 for NVIDIA and v1.1.8-amd for Radeon. For an update, place the extracted EXE next to the old one so it can reuse the same profile and saves.
3. The game may compile pipelines on its first run. **Start fullscreen** enables borderless fullscreen. Press **Alt + Enter** in game to toggle windowed mode.

The launcher remembers the game folder and suggests a console preset based on detected dedicated VRAM. Open **F10 → Picture → Frame-rate cap** to select 30, 40 or 60 FPS. The NVIDIA build also has 1 GB, 2 GB and restore-default shader heap controls. Windows asks for administrator approval only when those controls change the driver profile.

In **Advanced settings**, try **8 ms (experimental)** under Pipeline wait for shader compilation hitches in new areas. The default uses the upstream wait policy. Changes apply the next time you start the game.

To use the optional [Menyoo DX12 trainer](https://github.com/joeplenty/menyoo-dx12/releases/tag/v3.1.0), tick **Menyoo trainer (F7)** and press **F7** in game. The English EXEs start with the built-in English trainer menu. The Simplified Chinese EXEs include the corresponding localization. The release includes Menyoo. The first launch with Menyoo enabled verifies and extracts it separately from the stock runtime.

The public package contains the launcher binaries, source and original artwork. Use your own game files and display driver. The LARP runtime comes from [LARP Releases](https://github.com/gamingwithhomie/larp/releases) and [SDL Releases](https://github.com/libsdl-org/SDL/releases/tag/release-3.4.20).

## Saves, logs and cache

- The profile is under `LARP数据\profile` beside this launcher. Save data is in `data\7952987A`, and the launch log is in `logs\play.log`. An existing Mousse profile beside the launcher is reused.
- The renderer cache stays in the selected game folder under `LARP Cache`. If you already used the Chinese portable launcher, the launcher can reuse its `LARP缓存` folder. NVIDIA can reuse caches from v1.1.7 through v1.1.10. The new runtime learns which graphics pipelines were used and keeps that subset resident on later launches by default. AMD recompiles most graphics pipelines on the first launch after upgrading from 1.1.7-amd.

## Build from source

On 64-bit Windows with .NET Framework installed, run the following in PowerShell from the repository root.

```powershell
.\build.ps1
```

All four EXEs are written to `dist`. The build uses the Windows .NET Framework C# compiler and has no build-time package downloads. See [runtime source and build notes](CORE.md) to include the F10 fixes. Use `-CoverPath` and `-IconPath` to substitute artwork for a personal build. `-RuntimeBundleRoot` supports local offline builds with `runtime.zip` and its SHA-256 in `runtime.version` in the `nvidia` and `amd` subfolders.

For Chinese Menyoo support, pass `-MenyooChineseOverlay` with a ZIP containing `dxgi.dll` built from the patched `Menyoo-DX12-zh-CN-source.zip` in the GPU package and the supplied `zh-CN.json` at its root. `-MenyooArchivePath` optionally embeds the verified original `Menyoo-DX12-v3.1.0-Windows-x64.zip` for personal offline builds.

## Credits and license

The Mousse launcher source is available under GPL-3.0-or-later. The [LARP project](https://github.com/gamingwithhomie/larp) preserves CNF's original compatibility layer and carries the community-maintained updates. LARP is based on [VIctory](https://github.com/Marvisak/VIctory). This launcher is maintained independently.

The NVIDIA launcher also offers output resolution, mouse camera, frame generation, DLSS pacing and pipeline residency under Advanced settings. Save and restart the game to apply. Restore defaults to return control to the game.
