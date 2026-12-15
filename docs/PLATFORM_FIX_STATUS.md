# Platform fix status — 0.4.11

| Feature | Windows desktop | Android | iOS / macOS / Linux |
|---|---|---|---|
| Simplified category picker, parent-folder mode, examples/help | Implemented | Same shared control and mapper | Shared code available; native validation pending |
| Simple filename lists and optional metadata | Implemented | Implemented in mobile export flow | Native validation pending |
| Batch conflict planning and destination previews | Implemented | Shared ZIP export planning | Native filesystem validation pending |
| Inline Best choice and Duplicate markers | Implemented | Implemented; local duplicate scan added | Shared relevant UI code; native validation pending |
| Saved reviews and unique-photo preservation | Tested in automated suite | Automated mobile coverage; device validation recorded separately | Native validation pending |
| Drive OAuth, reconnect, duplicate-import repair, original-derived previews and adjacent preload | Desktop implementation | Not implemented in the mobile UI; Desktop OAuth credentials cannot configure Android native sign-in | Mobile OAuth absent; macOS/Linux desktop flows unverified |
| Cursor-centred zoom, mouse drag pan and scrollable filmstrip | Implemented in desktop viewer | Mobile uses a different touch/compare preview; desktop filmstrip is not ported | Native input validation pending |

This release produces Windows x64 and a development-key-signed universal Android APK. It does not establish full platform parity, physical-device coverage, production signing or issue-free operation. Native iOS builds require Mac/Xcode and signing. No native Apple/Linux package was produced for this patch. Android photo-provider folder metadata availability differs from desktop folder imports.
