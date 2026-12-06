# LARP runtime source

The F10 fixes are built on upstream LARP 1.1.6. The patches localize the classic Controls page and make a launcher's initial frame-rate preference editable in F10.

| Build | Upstream commit | Patch |
| --- | --- | --- |
| NVIDIA | [c048b3a](https://github.com/gamingwithhomie/larp/tree/c048b3a54c9539a79e781dd6c46a09a08603256f) | [NVIDIA patch](larp-f10-nvidia.patch) |
| AMD | [b7ab1fd](https://github.com/gamingwithhomie/larp/tree/b7ab1fdfaa1cd3f56a29f913944165b63dc062e7) | [AMD patch](larp-f10-amd.patch) |

For each GPU, check out the listed upstream commit, apply the matching patch with `git apply`, then run `cargo build --locked --release -p larp` in a Windows x64 MSVC development shell with the pinned Rust toolchain and Windows SDK installed. Alternatively, start from the patched source archive accompanying the corresponding binary.

Place the resulting `larp.exe` in the `nvidia` or `amd` subfolder of a local build directory. Pass the parent directory to `build.ps1 -CoreOverrideRoot <directory>` to embed the patched core into the public launchers. Public launchers fetch the remaining upstream runtime files separately at first use.
