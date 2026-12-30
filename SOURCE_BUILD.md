# Build and corresponding-source guide
This package is paired with the corresponding PMD_Rescue_Jukebox_Converter_Windows_x64 runtime folder. No game data or private test recordings are present.

## Application
Requires Windows x64 and .NET 10 SDK, Windows Forms reference assemblies, and the audited runtime dependencies. The application source and user-created final title tables are in source/ and data/.
From an extracted source archive, use:
```powershell
.\source\build.ps1 -Destination C:\path\to\new-build -RuntimeTemplate C:\path\to\extracted-runtime
```
The runtime template contains replaceable independent libraries. This command builds the application from source into a new folder and copies the verified runtime modules; it never changes the original runtime. The application build was tested in independent QA. The runtime template supplies the separately built dependencies; this command rebuilds the application, not every upstream dependency.

## Backend sources
- Red/Blue: third_party/PMD_Rescue_RedBlue_Corresponding_Source.zip contains actual mGBA core source/recipe, VG Music Studio original source, IL patch and source equivalent, VgHost, MIT EndianBinaryIO compatible adapter, NAudio, YamlDotNet and Mono.Cecil source. Follow archive build instructions. The old unknown-license EndianBinaryIO binary and obsolete vendor binary directory are deliberately not provided. Red capture helper and timing JSON in source/red-capture.
- Common audio: third_party/PMD_Rescue_Audio_Corresponding_Source_SOXR.zip contains actual FFmpeg 9.1, SOXR0.1.3, LAME3.100 and corresponding source/build scripts/patches/runtime source. The same upstream source/build inputs are retained; the distributed audio binary path-normalization script and hashes are included. The separate old common FFmpeg bundle is not needed by the final DX backend.
- Mutagen: third_party/Mutagen-1.48.1-Source-no-test-media.zip and source licenses; the Python package code is unchanged.
- DX: source/dx-backend/ contains code, requirements-lock.txt, build.spec and stage_system_runtime.ps1. With Python3.13.17 and the pinned PyPI dependencies installed, freeze with python -m PyInstaller --clean build.spec in that folder. Official wheel provenance is in third_party/provenance/native-wheels.json. The integrated application uses the CLI binary and _internal only. Remove generated standalone GUI EXE from DX runtime. Do not add tag-cli or legacy vgmstream DLLs. Use the system CRT stage for Windows10/11 and supported VC++ x64 runtime. Build and replaceable modules are independently tested.
- Dedicated DX vgmstream: third_party/dx-and-python/vgmstream-r2168.zip, libogg-1.3.5.tar.xz, libvorbis-1.3.7.tar.xz; extract using standard tools and use build-xiph.sh then build-vgm.sh under MSYS2 UCRT64 GCC16.2.0 (no obsolete full FFmpeg/MPEG dependencies). Original official source locations are:
  https://github.com/vgmstream/vgmstream/archive/refs/tags/r2168.zip (original SHA256 A21C2936029B605D919688B80179C21D24E22A5C519A6E6246067063DE546380)
  https://downloads.xiph.org/releases/ogg/libogg-1.3.5.tar.xz (SHA256 C4D91BE36FC8E54DEAE7575241E03F4211EB102AFB3FC0775FBBC1B740016705)
  https://downloads.xiph.org/releases/vorbis/libvorbis-1.3.7.tar.xz (SHA256 B33CC4934322BCBF6EFCBACF49E3CA01AADBEA4114EC9589D1B1E9D20F72954B).
  The vgmstream archive omits unneeded prebuilt Windows codec DLLs; static build uses libogg/vorbis source and uses no removed DLL.
- CPython and Python source dependencies: third_party/dx-and-python official source snapshot archives and third_party/provenance manifests. CPython exact official source https://www.python.org/ftp/python/3.13.17/Python-3.13.17.tar.xz original SHA256 6020BD10AFF3BF4821BE16F088EBB1591BEB7B811DCD8FAB1DA8F7C22A7B27E7. Cpython binary-deps provenance manifest records hashes of original official AMD64 archives; those binary-only source-verification downloads are not redistributed. Source archives for all 8 published CPython external sources, and the pinned 18 Python packages, Pillow and libavif transitive static dependencies are included.
- .NET 10.0.16 runtime official source references are in THIRD_PARTY.md and runtime licenses. Do not copy private Microsoft runtime DLLs from other applications. System prerequisite and official installer are documented in WINDOWS_RUNTIME.md.

## Source snapshot policy
Default: preserve software source and build-critical official OSS resources; omit non-build documentation/test images, test media, unneeded compiled binaries, sample credentials and test/development keys. Some retained official OSS build resources and public StrongName assembly-signing identity files are software parts needed by those upstream builds, not game assets. source-exclusions.json lists the original and packaged hashes, omitted paths, and retained resources. License text and exact origin are supplied in the manifests. If building full optional upstream GUI/docs/tests requires an omitted fixture, use the exact official origin in provenance or upstream source commit. In particular source snapshot packaging is not a claim that every unshipped upstream demo/test suite has been rebuilt. The delivered application rebuild was validated. Dependency build provenance and prior QA are recorded separately. No protected game material is required or included.

## Redistribution
Self-authored code is GPL-3.0-or-later; third-party LGPL/MPL/GPL/PSF/MIT/Apache/BSD notices and conditions are independent. The binary and source packages are distributed together. See THIRD_PARTY.md, licenses and the respective source archives.

## Distribution binary preparation

See PRIVACY_BUILD.md and privacy-binaries.json for the the application source PathMap and post-build audio path normalization used in this release.
