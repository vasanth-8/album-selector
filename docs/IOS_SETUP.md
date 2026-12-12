# iOS setup

A compatible Mac and Xcode are required. This Windows build does not produce an iOS IPA.

```bash
dotnet --version
xcodebuild -version
bash setup_ios.sh
bash download_models.sh
RUNTIME=iossimulator-arm64 bash build_ios.sh
RUNTIME=iossimulator-arm64 bash run_ios.sh
```

Use iossimulator-x64 on a compatible Intel Mac. The workload's Xcode version requirement must match the installed Xcode; inspect workload release notes before selecting Xcode. CI records `xcodebuild -version` and fails on incompatibility rather than claiming success.

Simulator artifacts are development-only tar archives. Device publishing requires a registered bundle ID `com.albumselector.app`, valid certificates and provisioning profiles. Set APPLE_SIGNING_KEY to the installed signing identity and APPLE_PROVISIONING_PROFILE to the installed profile name, then run `RUNTIME=ios-arm64 bash package_ios.sh`. See APPLE_SIGNING_GUIDE.md. TestFlight and App Store submission are separate authorized distributor actions.

The shared document-picker UI is present but iOS compilation, safe-area behavior, Files security scope, iCloud downloads, native Photos picker, Keychain OAuth and physical iPhone/iPad behavior have not been verified here. Do not label this target production-ready.
