# Validation

## Earlier release validation

Windows x64 application build succeeded with 0 warnings and 0 errors. The built EXE was exercised through its non-interactive entry points with a restricted PATH. No foreground GUI was opened.

- Real input scans: Red 59 (57 default), Blue 59 (57 default), DX 87. IDs, order, optional tracks, exclusions, shared order and all DX title languages were checked.
- Startup gate: all nine UI languages selected and persisted before loading. Cancel, invalid input, switching, real metadata loading, independent title language, output parent and Blue worker settings checked.
- Synthetic export: WAV, FLAC, MP3, ALAC, tag verification, existing-file protection, common/per-track/target loops, parallel export, cancellation, input protection and settings migration. DX filenames and tags checked in seven title representations.
- Real exports from locally supplied data: Red 0022, 0032 and 0040, Blue 0001 and DX BGM_SYS_TITLE_01. All six sample outputs decoded successfully. Red 0032 was also tested with two passes and 5 s fade. Its native and decoded PCM SHA256 matched the prior default-5 QA exactly.
- The previous production-overlay QA tested all 59 Red tracks with two passes and 5 s fade. Its 59-row CSV is included as prior evidence. The full 59-track test was not repeated in this build. The current application uses the verified overlay source and capture helper.

## Limits

The startup gate used the actual form logic without displaying a foreground window. Manual dialog operation, visual layout in every language, listening on the user's hardware, real hardware equivalence and a clean Windows machine were not verified. Arbitrary loop counts or target durations are not guaranteed. Red 0032 can still fail safely if the game stops its player before a requested target. No missing audio is reconstructed. The existing user title decisions remain unchanged.

## Evidence

See catalog_formats.json, startup_gate.json, entry_runs.json, supplement_runs.json, sample_measurements.json, measure_helper.json and provenance.json. The prior 59-track CSV is a prior test, not a new full run. Audio and game inputs are excluded from this package.

## Updated UI and distribution checks

Current Windows test: 21 startup/input gate checks passed across all three locally supplied game inputs. The previous metadata suite passed 60 exports (3 games, 5 composer settings, 4 formats); subsequent path normalization preserved decoded PCM and tags in all 12 audio-format comparisons for this audio backend, including SOXR. No independent clean-PC testing is claimed. See distribution-validation.json.

## v1.1 rebuild

The versioned application was rebuilt with deterministic .NET source path mapping. The 21 startup/input gate checks passed. Twelve representative real-input conversions (three games and four formats) yielded the same decoded PCM, tags and output geometry as the previous reviewed candidate. These checks do not claim a complete clean-machine or real-hardware audio comparison.

The final public title-table export omits three internal review columns. The actual form passed 27 metadata/language cases and 15 real-game switches; title overrides persisted and reset correctly, and a 59-row, 10-column TSV matched the edited title. The internal catalogs were not changed.
