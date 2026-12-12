# App Store preparation

An Apple Developer account and App Store Connect app record are required. Register the bundle ID, configure capabilities and profiles, build a signed device archive on a compatible Mac and validate it before upload. Use TestFlight for device testing and complete required beta review.

Prepare app metadata, actual screenshots, privacy policy, App Privacy answers, age rating, export compliance and any required privacy manifests with the distributor's real data practices. Verify Apple's current SDK and review requirements before submission. Audit every included native dependency for privacy declarations; a generated plist is not evidence of compliance.

The current iOS target is unvalidated and lacks complete Photos/Files/OAuth/Keychain/share adapters. No IPA, TestFlight build or App Store listing was created. Store submission requires separate explicit authorization and cannot be replaced by uploading an unsigned file to GitHub.
