# Build path normalization

The distributed binaries retain their original code and source filenames.
Embedded developer-specific build source directories are replaced by equal-length
relative placeholders after the original build. The procedure does not modify
executable instructions or remove third-party licenses. The attached SHA256
manifest distinguishes the unmodified built files from the distribution files.

After building the documented original sources, run the accompanying
`sanitize_release.py` with `rt` or `usum`, the staged application directory
containing the original audio binaries, a separate output directory, and
`--audio-only`. Use the validated binaries from that output directory in the
corresponding positions of the release. The script validates known input hashes;
if the compiler produces a different binary, verify the embedded source
paths against that build first rather than bypassing the checks.

The Rescue v1.1 application DLL is built with deterministic .NET compilation and a source PathMap configured in the project file. The audio-only postprocessing remains the same. A new build with a different compiler or input requires fresh verification.
