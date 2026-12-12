# Album Selector 0.4.5 — public Drive links

The desktop sidebar now includes **Open public Drive link**. Paste a photograph or folder shared with Anyone with the link. This flow runs independently of Google sign-in and supports recursive folder import, previews, Keep selections, saved projects and original-byte copy export with the existing batch conflict planner.

Public browsing still requires an app API key with Google Drive API access. A configured build shows the link field immediately. This development build contains no real key; the dialog explains the requirement, accepts a key and offers optional local persistence and replacement. API keys are excluded from projects, manifests, Git and source archives. Public requests never access the OAuth credential store.

Pagination and folder/file resource keys are preserved. Expired public thumbnail URLs are refreshed. Private or revoked links report access errors without falling back to OAuth. Automated service and actual Avalonia dialog tests cover these behaviours; live Google validation awaits a real API key and public test link.

Windows x64 and ARM64 packages are unsigned development builds. ARM64 packages are cross-built, with native validation pending. Existing installed projects are left untouched during packaging. Android artifacts remain at the previous mobile milestone, 0.4.0; no updated Android/iOS/macOS/Linux package or public release is claimed here. See PLATFORM_COMPATIBILITY.md and KNOWN_LIMITATIONS.md for the wider application status.
