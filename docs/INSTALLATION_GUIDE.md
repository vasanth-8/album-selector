# Installation

Windows: run the actual generated EXE in release/vVERSION or extract the portable ZIP completely and launch AlbumSelector.exe. The .NET runtime is included. Unsigned development packages can show Windows reputation warnings; obtain packages from a trusted distributor and compare SHA-256 with SHA256SUMS.txt. Existing desktop installation details are in INSTALLATION.md.

Android: use the ARM64 development APK on compatible Android 12+ devices or universal APK on ARM64/x64. Enable installation from the chosen trusted source only when Android requests it. A development-key package is not a production-signed distribution. AAB files are not directly installable. Back up review metadata before uninstalling because app-private copies and reviews are deleted.

macOS/Linux packages require their native builds and verification. Follow CROSS_PLATFORM_BUILD_GUIDE.md for native dependencies. iPhone/iPad installation requires a signed supported Apple distribution route; no installable IPA exists from this Windows session. Do not treat unavailable packages as download links.
