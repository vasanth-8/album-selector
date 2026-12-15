# 0.4.11 export parity verification

- Complete automated Release suite: 244 passed, zero failed/skipped. Shared parent/top-folder mapping, legacy preset compatibility, actual CSV and copy destinations tested at 340/680 widths.
- Windows x64 self-contained publish, setup compilation and final packaged startup passed. Installer was not executed over the existing registered installation.
- Universal Release Android APK built for ARM64/x64 and verified with APK Signature Scheme v3. It uses a development signing key, not production/store signing.
- Final APK installed successfully on the API 36 x64 emulator; package versionName 0.4.11 and versionCode 411 verified.
- Native dialog verified CSV help, grouping checkbox, Parent folder only dropdown selection, and example. A real CSV was saved through the Android system picker and read back: three selected photos, simple columns, no internal storage IDs as categories.
- Actual native CPU analysis completed: zero similar groups, four unique photographs preserved, zero unavailable. Existing four photos, three Keep selections and scores survived update and process restart.
- Android screenshots/logs retained in artifacts. The older two-photo fixed-fixture harness was unsuitable for the existing four-photo emulator workspace; native export/analysis checks reused that workspace without deleting its data.
- No physical phone test, Apple/Linux native build, complete feature parity or issue-free guarantee is claimed. See PLATFORM_FIX_STATUS.md for the Drive and mobile preview gaps.
