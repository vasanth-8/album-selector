# Recent projects and desktop close verification — 0.4.34 / build 434

All 360 automated tests and formatting checks passed. Tests include a fresh mobile autosaved review reopened from the visible Recent projects button without any manual project save, persistent recent ordering/discovery, desktop cancel/local-close choices, live database-copy contents and overwrite/source protection.

## Native Android API 36 x64 emulator

Installed the final universal development APK and used its visible Recent projects header button. Reopened Autosaved workspace (4 photographs / 3 selected) and then the transferred source project (2 photographs / 1 selected). Automatic pre-relink/removal backups were not offered as ordinary discovered projects. The reopened transferred project retained its original selected ID/reviews and accessible restored images. The actual ZIP saved through Android's document picker contained only Photos/keep.jpg and Export-summary.json, retained ID fixture-0, reported 1 copied / 0 failed and matched the independent source SHA-256. The native relink/folder grant workflow was separately executed on 0.4.33 and is documented in MOBILE_SOURCE_RELINK_TEST_REPORT.md. No physical-device or iOS claim is made.

## Native Windows application host

Launched the published application against a synthetic project using an isolated ALBUMSELECTOR_DATA and --smoke-test --exercise-close-prompt. This exercised the actual classic desktop lifetime/Closing path. Programmatic button events selected Cancel and then Close — autosaved locally. The first kept the main window open; the second closed normally. The project still held 2 records / 1 selected after exit. These are native lifecycle checks, not manual pointer or Windows save-picker certification. Live database copy, atomic replacement consent and source/current-project protection are covered by filesystem tests.

Generated evidence is staged in the local versioned release: ANDROID_RECENT_NATIVE_REPORT.json, ANDROID_RECENT_PROJECTS.png, ANDROID_RECENT_FINAL.zip, ANDROID_RECENT_FINAL_MANIFEST.json and DESKTOP_CLOSE_NATIVE_REPORT.json. Generated artifacts are ignored by Git. Portable copies contain project/review metadata; original photographs remain separate.
