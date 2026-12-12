# Apple signing and distribution

Register a suitable bundle ID and capabilities in the Apple Developer portal. Install a development or distribution identity and matching provisioning profile on the Mac. `RUNTIME=ios-arm64 bash sign_ios.sh` uses APPLE_SIGNING_KEY and APPLE_PROVISIONING_PROFILE. An Apple Developer account, certificates, profiles, compatible Xcode/workload and physical testing are external prerequisites. The provided iOS entry point has not been compiled on this Windows host.

For macOS, run `APPLE_SIGNING_IDENTITY='Developer ID Application: YOUR IDENTITY' bash sign_macos.sh 'artifacts/Album Selector.app'`, then submit the packaged DMG through `xcrun notarytool submit FILE.dmg --keychain-profile PROFILE --wait` and staple with `xcrun stapler staple FILE.dmg`. Verify with codesign, spctl and stapler. Configure notarization credentials in a Mac Keychain profile; do not commit them. Packaging must occur after bundle signing. Hardened-runtime entitlements require validation with the .NET runtime before distribution.

Use temporary restricted CI keychains and remove certificates/profiles after use. Potential secrets include APPLE_CERTIFICATE_BASE64, APPLE_CERTIFICATE_PASSWORD, APPLE_PROVISIONING_PROFILE_BASE64 and APPLE_TEAM_ID. Notarization uses secure keychain/notary credentials. Automatic signing/import/cleanup orchestration is still incomplete.

Use TestFlight or App Store distribution after review. Ad Hoc requires permitted registered devices. A simulator archive is not an IPA. An unsigned IPA cannot install on arbitrary iPhones; GitHub Releases does not bypass Apple distribution restrictions. No store submission runs automatically.
