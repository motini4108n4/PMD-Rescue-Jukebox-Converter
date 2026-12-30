# Red Rescue Team audio build: replacement candidate for Gyan full FFmpeg

## Provenance / risk
The existing red-only binary is FFmpeg 8.1-full_build-www.gyan.dev, GCC 15.2.0 Rev11, SHA-256 d1e2a156261ecc675081943197a85f08f2868784a0af499171ede89353edad31, with GPL and version3 enabled and a large static multimedia dependency set. Gyan's release identifies FFmpeg commit 9047fa1b08, but does not itself establish exact source and build patches for every bundled third-party library. Do not treat it as covered by the common FFmpeg source archive.

## Replacement
The exact FFmpeg 9.1/LAME 3.100 review source archives and GCC/MinGW runtime sources already supplied by the GTI corresponding-source package are retained. The build runs on MSYS2 UCRT GCC 16.2.0 Rev4, with GPL, nonfree and network configuration disabled. The additional libsoxr 0.1.3 is obtained from its upstream distribution:
- https://sourceforge.net/projects/soxr/files/
- https://downloads.sourceforge.net/project/soxr/soxr-0.1.3-Source.tar.xz
- SHA-256 b111c15fdc8c029989330ff559184198c161100a59312f5dc19ddeb9b5a15889
- LGPL-2.1-or-later plus embedded PFFFT permissive license (see LICENCE and src/pffft.c).
- CMake 3.31 / Ninja / UCRT GCC 16.2.0. No OpenMP, no libsamplerate-compatible bindings, shared libsoxr.dll. VHQ/SIMD are retained. One documentation/test symlink is excluded only from Windows working extraction; the original archive is preserved unmodified.

## Build instructions
Extract the corresponding-source ZIP. Open a Windows PowerShell prompt in the audio_source directory. Run ./build_soxr.ps1 -CMake <CMake 3.31 path> -Toolchain <MSYS2 UCRT64 bin path>. Then using the MSYS2 UCRT shell in the same directory run bash build_audio_ffmpeg.sh. Output is bin/ffmpeg.exe, bin/ffprobe.exe, bin/libmp3lame-0.dll, bin/libsoxr.dll. Keep both DLLs replaceable alongside the EXEs. Verify the license texts and source archives prior to redistribution. No change to game audio, decoder, tagging format or UI is required for this replacement. FFmpeg is used as a separate program. See https://ffmpeg.org/legal.html for the upstream compliance checklist; other dependencies in Rescue Team require independent review.

## Red workflow preserved
Retain atrim=end=...,highpass=f=5:p=2,aresample=44100:resampler=soxr:precision=28:osf=s32. Preserve optional fade only on looping tracks, peak measurement via astats, conditional peak scaling, and 24-bit PCM output. Explicit user sample-rate changes still use SOXR precision 28. One binary can service both previous executable paths by either updating callers to the common FFmpeg or temporarily using an identical local filename alias, with identical replaceable DLLs next to each copy.

Distribution binaries use the source-path normalization documented in the corresponding source archive. Original build and distribution hashes are recorded separately in SOXR_PROVENANCE.json.
