# Album Selector 0.4.6 — Drive links with automatic sign-in

Choose **Open Drive link**, paste a photograph or folder sharing link, and continue. Album Selector first tries public access when an app API key is configured. Authentication-related access errors switch to Google OAuth, then retry the same link. Without a public API key, the flow uses OAuth directly. Optional API-key controls are collapsed under Connection settings.

Google's original downloaded Desktop OAuth JSON is supported. The app prefers oauth.json in its per-user app-data folder, then checks the executable folder. Credentials are kept outside projects, manifests and release packages. Public and authenticated image/folder imports preserve resource keys. Permission, API configuration, quota and cancellation cases are covered by automated tests; API-key configuration/quota failures do not cause pointless sign-in attempts.

This builds on the public import implementation: paginated recursive traversal, expired-thumbnail refresh, saved-project review and original-byte exports through the batch conflict planner. Linked-item metadata is checked before listing so an inaccessible folder is not silently mistaken for an empty album.

Windows x64 and ARM64 packages are unsigned development builds. ARM64 packages are cross-built, with native validation pending. Existing installed projects are left untouched during packaging. Android artifacts remain at mobile milestone 0.4.0. No new mobile/macOS/Linux package or public release is claimed. See PLATFORM_COMPATIBILITY.md and KNOWN_LIMITATIONS.md.

Live sign-in still requires user completion in Google and appropriate API/consent-screen configuration. Automated HTTP-handler tests do not establish Google approval or successful live authentication.
