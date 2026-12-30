# Windows runtime prerequisite
This DX CLI targets Windows 10/11 x64 with the supported Microsoft Visual C++ v14 x64 Redistributable installed (at least as recent as the MSVC toolset used to build the included Python/native modules). UCRT is supplied by those Windows versions. The candidate intentionally does not redistribute Microsoft runtime DLLs from another application or a Windows installation. If the runtime is missing, get it directly from Microsoft:
https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist
https://learn.microsoft.com/cpp/windows/universal-crt-deployment
https://learn.microsoft.com/cpp/windows/redistributing-visual-cpp-files
The runtime binaries are proprietary Microsoft components, not included in the project OSS source archives.
