# Beta.2 release/update verification

Target1.0.0-beta.2/build1004, beta channel. Source push/publication is explicitly authorized after local builds and validation. No publication is claimed before the workflow and public-asset checks finish.

## Checks completed before local packaging

- All384 shared/desktop tests and whitespace verification passed, including the positive update-button/verified-download UI test on Windows, startup-check opt-out, saved-channel choices and beta.1→beta.2 progression.
-20 archive privacy cases and77 SDK-independent host/library guard cases passed. These are separate from native-host compilation.
- All11 identified earlier desktop CI package artifacts were deleted using the owner account and each verified404. No supplied OAuth JSON/plist/token files are included in current source or packages. Existing encrypted Google configuration secrets are unused by the workflow.

Fresh beta.2 installations default to prerelease checking; explicit saved opt-outs remain respected. Older beta.1 users must enable Include prereleases. Startup checks are automatic; Windows installation is user-confirmed and checks package bytes again. Android/macOS/Linux use the verified package through the OS. Old0.4.x requires one manual installer bootstrap. iOS uses platform distribution.

## Pending release evidence

Record the committed source, local Windows/Android versions/signatures/checksums, full package preflight run, published prerelease/tag/assets, real old-client feed/download checks and local copies of final public assets here after each actually completes. No user-desktop installer replacement, physical second-PC transfer or production iOS authorization is implied by mocks/headless tests.
