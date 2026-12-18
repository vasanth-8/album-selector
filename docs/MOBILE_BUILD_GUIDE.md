# Mobile builds

Shared projects: Core (domain), Services (SQLite, imaging, local models, exports), Mobile (MVVM workspace and adaptive Avalonia views). Android and iOS provide native entry points. The desktop project and solution remain independently buildable; mobile workloads are not required for desktop development.

`AlbumSelector.Mobile.slnx` includes Android and shared mobile code. iOS is built from its csproj on macOS so ordinary Windows restores do not require Apple workloads.

See ANDROID_SETUP.md for Windows/Linux/macOS Android setup and IOS_SETUP.md for Apple builds. Mobile commands pass `-p:UseDirectML=false`. Do not restore a mobile graph with Windows DirectML enabled. CPU is the enabled mobile inference provider until native acceleration has device evidence.

The picker streams selected files into durable private storage with fixed-size copying and an import size limit. Thumbnails are lazy, virtualized and decoded by one worker. Models load only when analysis needs them; backgrounding cancels analysis and releases previews. Completed partial results are persisted. Android reads battery, charging, thermal and low-memory state before analysis. Continuous thermal monitoring and resumable job scheduling remain incomplete.

Android build wrappers pass `-p:ExternalMobileModels=true`. Models are packaged once under assets/models, rather than duplicated in each ABI's assembly store. The mobile UI's external-model variant has separate intermediate/output paths under artifacts/mobile-external, protecting desktop/iOS/test resources. iOS and desktop tests retain embedded Avalonia models. Notices, model licences and application licence text are bundled in the shared mobile resources.

Views adapt at 760 logical pixels. Phone navigation provides import, gallery, Best Shots, selected and settings; tablet layout adds a second pane. Double-tap/pinch zoom and swipe navigation have explicit controls as alternatives. Automated layout checks are headless; consult the compatibility report for actual emulator evidence.

Android Drive links use native Google authorization through Play services, requiring Android OAuth package/certificate registration; see GOOGLE_OAUTH_SETUP.md. Saved Drive projects reconnect and retain file IDs/reviews. Shared services handle bounded original-derived previews, neighbour preload, remote analysis/duplicate hashing and original ZIP export. iOS native authorization, Photos-library originals/bookmarks, native share sheets, complete group editing and automatic project sync remain incomplete. A compiled project alone does not establish platform feature parity.

iOS setup pins `IOS_WORKLOAD_VERSION=10.0.401` by default to match Xcode26.6. Override it deliberately only with a compatible installed Xcode/workload pair; do not disable SDK validation. See the official [Xcode26.6 support release](https://github.com/dotnet/macios/issues/25658).
