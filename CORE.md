# LARP runtime source

The F10 fixes are built on LARP v1.1.11 for NVIDIA and v1.1.8-amd for Radeon. The patches localize the classic Controls page and make a launcher's initial frame-rate preference editable in F10.

| Build | Upstream commit | Patch |
| --- | --- | --- |
| NVIDIA | [0ef11a7](https://github.com/gamingwithhomie/larp/tree/0ef11a7f9bc6d7fec6b21563cac09da3394b3fbc) | [NVIDIA patch](larp-f10-nvidia.patch) |
| AMD | [0e95de6](https://github.com/gamingwithhomie/larp/tree/0e95de67d2aa098af19407dfe497feca6faa9311) | [AMD patch](larp-f10-amd.patch) |

For each GPU, check out the listed upstream commit, apply the matching patch with `git apply`, then run `cargo build --locked --release -p larp` in a Windows x64 MSVC development shell with the pinned Rust toolchain and Windows SDK installed. Alternatively, start from the patched source archive accompanying the corresponding binary.

Place the resulting `larp.exe` in the `nvidia` or `amd` subfolder of a local build directory. Pass the parent directory to `build.ps1 -CoreOverrideRoot <directory>` to embed the patched core into the public launchers. The published GPU ZIPs contain offline launchers. The ZIPs include corresponding source archives and checksum lists. The downloader build remains available from source.
