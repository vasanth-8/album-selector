# Installation

The primary artifact is AlbumSelector-Windows-x64-Setup.exe in release. It contains a self-contained .NET 10 application and verified local models. The installer targets compatible Windows x64 systems; this build has only been exercised on the development host, not every supported Windows version. It installs under the current user's LocalAppData Programs directory, creates a Start-menu entry and optionally a desktop shortcut, registers .albumproject as an available opener and supplies an uninstaller.

Run Setup, select a destination if needed, and launch from Start. No .NET installation, development tools or Google account is required for local workflows. Project files and originals are retained during uninstall. Portable use is available from the complete portable ZIP.

The build is unsigned. Public signing, clean-machine testing, upgrade/downgrade scenarios and antivirus compatibility review are pending. Windows 0.2 uses DirectML/CPU and the installer requires at least Windows 10 build 18362; supported .NET/runtime OS requirements also apply. DirectML acceleration requires a compatible DirectX 12 device; unavailable/failed acceleration uses CPU. The installed Inno compiler reported a non-commercial-only configuration; commercial distribution requires the owner's tooling/licence review. No software licence purchase was made.

macOS/Linux packaging scripts and CI definitions are prepared; there are no locally validated macOS/Linux binaries. Do not advertise a package until native builds, native assets and platform-specific behaviour have passed testing. macOS signing/notarisation and Linux system-library compatibility remain platform release gates.
