# PMD Rescue Jukebox Converter v1.1.1

A Windows application for extracting music from your own Pokémon Mystery Dungeon: Red Rescue Team, Blue Rescue Team and Rescue Team DX data and converting it to tagged audio files.

## Requirements

- Windows 10 or later, 64-bit (x64)
- .NET Framework 4.8 is required for Blue Rescue Team conversion.
- If the application does not start, install the [Microsoft Visual C++ x64 Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist).

## Getting started

1. Prepare your own legally obtained game data. Red requires the Japanese `.gba` ROM, Blue the Japanese `.nds` ROM, and DX an extracted RomFS folder.
2. Extract the ZIP without changing its folder structure. Start `PMD_Rescue_Jukebox_Converter.exe`.
3. You can select and save the interface language before loading any game data. Select a game and its ROM or RomFS folder. Settings unlock after the data has loaded successfully.
4. Choose the output parent folder, format, interface and title languages, tracks, loops, target duration, fade, metadata and optional cover art.
5. Start conversion. You can stop a running conversion in the application.

## Conversion and metadata

- WAV, MP3, ALAC and FLAC output
- Sample rate, channels, bit depth, FLAC compression level and MP3 bitrate
- Common and per-track loop counts and target duration
- Fade-out and parallel conversion for Red and Blue. DX runs sequentially.
- Title, artist, album, genre, composer, track number and year tags (original Japanese release year: Red/Blue 2005, DX 2020)
- The initial genre is Soundtrack in all interface languages. Composer presets follow the music staff credits of the selected game; Japanese, English, custom or no composer can be selected.
- Track names can be edited in your saved settings, and selected tracks can be previewed.
- Optional embedding of cover art that you have the right to use
- Interface language and title language are independent
- Red uses mGBA capture, 5 Hz DC removal and SOXR. The verified Japanese B24J_00 ROM is supported. Blue uses VG Music Studio and DX uses extracted audio.

The interface supports Japanese, English, Korean, Simplified Chinese, Traditional Chinese, French, German, Italian and Spanish.

Red and Blue each support 57 tracks plus two optional unused tracks, for a total of 59. Titles are available in Japanese and English. Some English titles have not been confirmed as official names.

DX supports 87 tracks. Titles are available in Japanese (kanji or kana), English, French, German, Italian and Spanish. Non-Japanese titles include translations.

## Output locations

Converted files are saved in an `output` folder inside the selected parent folder. The default parent is the EXE folder. Choose a different parent with the GUI. Logs are saved in `logs` beside the EXE.

## Notes

- The unused-track option is available for Red and Blue.
- Red 0032 may fail to capture multiple passes if the game stops its player. Missing audio is never reconstructed.
- Supply your own authorized cover image. Without one, no cover art is embedded. Artwork is not bundled.
- Game data and converted music are not included. Prepare your own files.

## Credits

Code: Codex / ChatGPT

Title settings, title matching and configuration: motiti

## License

The application's original code is GPL-3.0-or-later. Third-party software and materials are governed by their respective licenses.

- [LICENSE-GPL-3.0.txt](LICENSE-GPL-3.0.txt) contains the application license.
- [THIRD_PARTY.md](THIRD_PARTY.md) describes third-party notices, origins and corresponding sources.
- The Windows ZIP includes notices in `licenses/`, `dx/licenses/` and `dx/tools/vgmstream/COPYING*`.
- The separate Source ZIP includes application and third-party source and build information in `SOURCE_BUILD.md`, `source/`, `third_party/` and `licenses/`.

Game names, logos, music and images belong to their respective rights holders. This is an unofficial fan-made tool.


[Build from source / 対応ソースとビルド手順](BUILD_FROM_REPOSITORY.md) · [v1.1.1 release](https://github.com/motini4108n4/PMD-Rescue-Jukebox-Converter/releases/tag/v1.1.1)


