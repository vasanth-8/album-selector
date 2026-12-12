# Android batch conflict validation — development pass

API 36 x64 emulator using WHPX on Windows; no physical-device or iOS claim.
- Imported two different synthetic JPEG byte streams named IMG_001.jpg from separate system-picker folders.
- Preserved the pre-existing selected cat while filtering the gallery to the two new filenames.
- Native consolidated dialog reported 3 selected, 1 non-conflicting and 2 conflicting.
- Default proposal reserved IMG_001.jpg and IMG_001 (2).jpg; Apply to All was checked.
- System document creation saved the ZIP; result: Copied 3; renamed 1; skipped 0; overwritten 0; failed 0; cancelled 0.
- Pulled and reopened the actual archive; all three manifest image entries passed SHA-256 verification and retained confirmed paths.
- Native inspection found an initial Confirm-state bug; controls now compare displayed values against the accepted preview instead of treating initialization events as edits. Final installed APK rechecked: initial Confirm was enabled without refresh; direct confirmation and system save completed. Final archive image hashes match the independent original fixture files and all actual paths match the confirmed preview.
- Evidence: ANDROID-CONFLICT-REVIEW.png, ANDROID-CONFLICT-ACTIONS.png, ANDROID-BATCH-CONFLICTS-FINAL.zip, ANDROID-CONFLICT-FINAL.png and ANDROID-CONFLICT-RESULT.png.

Final universal APK SHA-256: 16f4067fc56cc5c4231398bfd907c4ae3dae1dcd18bd32e74778c005ce5700b9
