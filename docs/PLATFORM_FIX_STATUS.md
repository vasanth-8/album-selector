# Platform fix status — 0.4.14

| Feature | Windows desktop | Android | iOS / macOS / Linux |
|---|---|---|---|
| Folder/source filtering survives refresh; full path and visible count | Desktop sidebar preserves selected folder; shared Core scope | Sources button chooses source/full folder path; source IDs distinguish identical display names; refresh retains scope | Same desktop/mobile and Core code; native validation pending |
| Simplified category picker, parent-folder mode, examples/help | Implemented | Same shared control and mapper; folder imports retain hierarchy | Shared code available; native validation pending |
| Simple filename lists and optional metadata | Implemented | Implemented in mobile export flow | Native validation pending |
| Batch conflict planning and destination previews | Implemented | Shared ZIP export planning | Native filesystem validation pending |
| Inline Best choice and Duplicate markers | Implemented | Implemented; local duplicate scan added | Shared relevant UI code; native validation pending |
| Saved reviews, bulk selection, undo/redo, unique-photo preservation | Tested in automated suite | Implemented and automated mobile coverage; native evidence separate | Native validation pending |
| Projects: new/open/recent/backup; review snapshots | Implemented | Implemented using private copies/system pickers | Native storage-provider validation pending |
| Search, source/category filters, date/rating/quality sorting | Implemented | Implemented, including tags/camera and reverse sorting | Native UI validation pending |
| Drive links and authentication fallback | Desktop OAuth / optional API key | Native Google AuthorizationClient SDK; package/certificate registration required | iOS native authorization adapter absent; public API-key links use shared service; macOS/Linux desktop flows unverified |
| Saved Drive reconnect, duplicate-import repair, original-derived previews, dimensions and adjacent preload | Implemented | Implemented with shared bounded service; mocked HTTP tests cover reopen and original-byte export | Shared service/workspace; native validation pending |
| Local/Drive duplicate detection and four analysis modes | Implemented | Implemented; remote originals staged one at a time, bounded CPU inference | Native model/runtime validation pending |
| Cursor-centred zoom, mouse drag pan, pinch and scrollable/draggable filmstrip | Shared PhotoViewport/FilmstripInput | Same components in inline/large preview, with Keep checkbox | Native input validation pending |

Automated tests exercise actual shared controls/workspaces and original-byte remote exports. Mocked Google responses do not establish live sign-in or Google approval. Emulator checks and package results are recorded separately with the generated release.

Filesystem access differs: Android uses system pickers and private copies; ZIP export cannot inspect files outside its destination archive. Desktop projects may retain inaccessible desktop original paths; those originals must be imported on the target device. Drive IDs and review flags survive project transfer and reconnect through the platform authorization adapter.

Full platform parity is not certified. This release targets Windows x64 and a development-key-signed universal Android APK. Physical Android coverage, production signing and issue-free operation are not claimed. iOS private Drive sign-in needs a native adapter and platform OAuth registration; native builds require Mac/Xcode and signing. No native Apple/Linux package was produced for this patch. Desktop features still under development are listed in KNOWN_LIMITATIONS.md.

Folder matching and relative-path parsing are shared Core code across all existing app projects, supporting both slash conventions without merging distinct case-sensitive paths or trimming meaningful spaces. There is no standalone web application project/build in this repository to update.
