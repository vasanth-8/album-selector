# Continuation guide

The full request is larger than the implemented development release. Do not replace the functional code with a demo or mark unchecked requirements complete. Use IMPLEMENTATION_STATUS.md, KNOWN_LIMITATIONS.md and DEVELOPMENT_CHECKLIST.md as the continuation baseline.

The 0.3 extension adds a real shared mobile workspace, Android APK/AAB builds, native API 36 x64 emulator import/analysis/persistence/export checks, stable byte identities, bounded previews and per-photo autosave. Windows x64 release checks passed; Windows ARM64 packages cross-build with verified PE headers but no native execution. Git is local on main, with no configured remote or public release. Versioned local assets are staged under release/v0.3.0; verify the manifest and reports before distribution.

Next mobile work: complete native storage/Photos/SAF folder adapters, OAuth redirects and native credential vaults, native sharing, complete group editing/comparison workflows, conflict revisions/portable source remapping, continuous resource monitoring and actual hardware/provider validation. iOS source and CI exist but require a compatible Mac/Xcode and execution. Prepared workflows are statically validated; remote CI and draft publishing require repository configuration and authorization.

1. Complete HEIF/HEIC/AVIF/TIFF codec coverage with reviewed redistributable native dependencies; add format, ICC/HDR and decompression tests.
2. Complete Google shared-drive discovery, resource keys, shortcuts, individual import, accounts, native vault adapters and offline caching. Obtain distributor OAuth configuration and conduct live testing/verification. Mock coverage is not live validation.
3. Expand the small licensed photographic regression set into broader wedding/product/animal accuracy evaluation. Content-aware modes, semantic representations, weighted metrics, standalone assessment, comparison and manual overrides now exist. Improve instance retrieval, add validated eye metrics and finish group split/merge/batch review.
4. DirectML/CPU model validation, benchmarking and recovery now work on the development host. Extend compatible providers/device coverage and resource controls; a GPU name alone does not prove support.
5. Finish drag/drop, filesystem reconciliation, configurable shortcuts, multi-focus, list/table views, sidebar preferences, category editing, selection import and richer export presets/columns/conflict choices.
6. Move interactive search/filtering to cancellable background/indexed queries; measure 10k/50k scrolling, preview latency and long-session memory with real licensed images.
7. Run native macOS/Linux/ARM64 CI; finish secure stores, signing/notarisation/AppImage/RPM. Prepared scripts are not platform support claims.
8. Validate full installed workflows on clean Windows without SDKs, upgrades and accessibility. Computer Use rejected app access despite the user's enablement attempt; headless rendering and hidden startup are separate checks.
9. Review tooling and redistribution rights. Inno Setup 7.1.1 reports Non-commercial use only. The original application's public licence remains the owner's choice. Sign public installers and regenerate checksums after signing.

Commands: setup.bat, test.bat, release.bat, verify_release.bat. Reports/logs are under artifacts and release. No GitHub upload or public release was performed.

Batch exports now use CopyExportPlanner, PlannedCopyExporter and shared AlbumSelector.ExportUI controls (0.4.0/build 400). See docs/BATCH_COPY_CONFLICTS.md and new conflict tests. Browser/PWA export host remains absent. Rebuild affected packages and refresh source/manifest checksums after changes.

Desktop 0.4.1 fixes are in MainWindow.axaml, HelpWindow.cs and GoogleDriveService.ReadConfigurationAsync. ShellLayoutTests cover the smaller layouts and in-app help. Installer execution for this patch was intentionally blocked by the existing user registration; do not remove that safeguard or reuse prior INSTALL_REPORT success as current evidence.

Desktop 0.4.2 work is in MainViewModel.cs, ViewerWindow.cs and FilmstripTile.cs. Visible is now a live observable list and PhotoRow has stable observable photo membership. Do not reintroduce Rows.Clear for ordinary review updates. PreviewNavigationTests exercise actual routed input and survivor bitmap identity. Installer execution remains blocked to preserve the existing installation.
