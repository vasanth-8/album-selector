**Latest release phase:** the user subsequently authorized beta.2 publication; the11 historical credential-bearing GitHub artifacts were deleted and verified404. The local cleanup record below describes the preceding phase. See [current handoff](CONTINUATION.md).

# Completed cleanup verification — 2026-12-21

The user approved removal of unwanted/unused local outputs after reviewing the98-target plan. The cleanup completed: **98 targets,11175 files,28.286GiB of logical file data removed**. All paths were inside this checkout onD:. Logical file size is not a guarantee of identical physical disk-space recovery; the post-cleanup drive check reported104.01GiB free.

| Location relative to repository | GiB removed | Targets |
|---|---:|---:|
| artifacts/source-verification-* |20.374|14|
| artifacts/android (superseded APK/AAB files) |4.518|42|
| artifacts/android-avd/snapshots/default_boot |2.500|1|
| release (obsolete v0.4.34/v1.0.0 and generic Setup output) |0.566|3|
| artifacts (other completed diagnostics, benchmark DBs and stale publish/download output) |0.329|38|

The exact executed plan and results are retained locally in artifacts/CLEANUP_APPROVED_PLAN.json, CLEANUP_DELETED_ITEMS.json, CLEANUP_RESULT.json and CLEANUP_SIZE_BREAKDOWN.json. The first attempt was blocked by automatic approval review; no targets were removed then. After the user's follow-up authorization, the guarded reviewed-plan execution succeeded. Do not describe deletion as still pending.

## Preserved and checked

- Current1.0.0-beta.1 packages: all94 existing file checksums matched immediately after deletion. Developer-tool/documentation snapshots are refreshed separately; Windows installer/portable and APK bytes remain unchanged.
- Version0.4.35 upgrade baseline, Android SDK and emulator user data, current evidence, source/docs/models/licences, credentials and signing keys were retained. No tracked source files were missing after deletion. Supplied original credentials and the protected Windows configuration remain outside the deleted paths.
- No selected cleanup targets remain; all14 historical extracted workspaces are gone. The Android RAM snapshot was discarded while the emulator was stopped; its user-data image remains.
- **All380 tests and whitespace verification passed after cleanup.** Earlier checks also passed source-ZIP locked restore/build,13 archive safety cases, workflow lint, APK signature identity, and credential scans of254 publish files and1502 portable/APK/source entries.
- Developer tooling now prevents accumulation: source verification removes its own generated workspace on success/failure by default (-KeepWorkspace opts in); benchmarks close and delete their own randomly named synthetic DB/WAL/SHM files. Actual benchmark workloads up to50000 records left no DB files. The source verifier's failure-path test removed only its new workspace.

Deletion is limited to the reviewed generated/obsolete outputs. Source files were not declared unused merely because a text search found no reference; compiled XAML, resources, native hosts and compatibility code can use them indirectly. Physical-device/manual and platform-specific validation gaps remain in BETA_TESTING.md.

## GitHub remains unchanged

The11 earlier credential-bearing desktop CI package artifacts have not been deleted because owner authentication is expired. A browser-session fallback was unavailable because the computer-use native pipe could not be reached. Current local cleanup does not remove those remote copies. No commit/tag push, remote workflow dispatch or release publication was performed. The beta publication hold remains in force until manual testing and explicit approval.
