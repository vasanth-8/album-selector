# Google Drive distributor configuration

## Public links without Google sign-in

The desktop sidebar has **Open Drive link**, which tries public access and uses OAuth when authentication is needed. Without a public API key it uses OAuth directly. It accepts public image links and folder links, recursively pages through image files, preserves folder/file resource keys and downloads original bytes through the existing export planner. Expired public thumbnail links are refreshed from metadata. It does not grant access to private files.

The distributor must enable Drive API in a Google Cloud project and provide an API key restricted to the Drive API, with appropriate quota limits. Supply `drive-public.json` beside the executable, or inject it at the repository root before building:

```json
{ "ApiKey": "YOUR_DRIVE_API_KEY" }
```

This file is ignored by Git and excluded from source archives. The desktop project copies it into published binaries only when supplied. No real key is included in this development release. Alternatively, enter a key in the public-link dialog. Remember API key stores it in the app's local data directory, separate from projects and export manifests; unchecked means session-only. This API key is not an OAuth credential or a Google password. Never use an OAuth client secret in this field.

Public sources retain the `public-drive:` source-ID prefix through SQLite and export snapshots. Public requests do not read or write the OAuth credential store. When public access becomes unavailable, an already connected OAuth session or configured native authorization adapter can retry with authenticated access while retaining the same photograph IDs and reviews. API keys are sent in the `X-Goog-Api-Key` header only to the Drive API origin, not thumbnail hosts or URL query strings.

Automated HTTP-handler and actual Avalonia dialog tests cover listing, pagination, recursive resource keys, individual images, permissions, project reopen, expired thumbnails and byte-for-byte original export. A real API key and public test link are still needed for live Google validation.

References: [public folder listing](https://developers.google.com/workspace/drive/api/guides/search-files#list_files_in_a_public_folder), [resource keys](https://developers.google.com/workspace/drive/api/guides/resource-keys), [API key header](https://docs.cloud.google.com/apis/docs/system-parameters).

## Private folders with Google sign-in

Release packages contain no OAuth client configuration. A developer Desktop OAuth file has been configured locally; live authentication has not been completed. Google verification/security assessment has not been completed. End users must not be asked to create Cloud projects.

The distributor creates a Google Cloud project, enables Drive API v3, configures an external OAuth consent screen with an app name/support contact/privacy policy/domain, and registers a Desktop OAuth client. During testing, add authorised test accounts. Read Google's current OAuth restricted-scope verification and security-assessment requirements for drive.readonly before a public release. The integration deliberately requests drive.readonly because drive.file does not grant full browsing of accessible photographs.

Save Google's original downloaded Desktop client JSON as oauth.json in the per-user app-data folder (%LOCALAPPDATA%\AlbumSelector on Windows), or beside AlbumSelector.exe. The local app-data copy takes priority and is never packaged. The existing custom format is also accepted:

```json
{ "ClientId": "DESKTOP_CLIENT_ID.apps.googleusercontent.com", "ClientSecret": "DESKTOP_CLIENT_SECRET_IF_ISSUED" }
```

Desktop clients are public clients: the client secret is not a security boundary. Never use a service-account private key. This example contains no real credentials. The source/release archive builder excludes oauth.json; distributor injection must be a reviewed release step. Never place refresh tokens in a project, build log or source tree.

Authentication uses the system browser, a random loopback port, state validation, PKCE S256, a three-minute callback deadline, refresh tokens and HTTPS token exchange. Windows storage is DPAPI ciphertext scoped to the current account. macOS/Linux currently retain tokens only in memory; native Keychain/Secret Service adapters remain pending. There is no plaintext persistence fallback.

The authenticated UI imports root (My Drive), sharedWithMe or Drive folder URLs. API requests are paginated, cancellation-aware, use all-drives flags, selective fields and bounded exponential backoff for 429/5xx. Full Shared Drive discovery, shortcut resolution, interrupted download resume, account collections and offline thumbnail persistence are not complete. Public image import and public root-folder resource keys are implemented separately above. Do not advertise full Drive acceptance without live testing.

Official references:
- https://developers.google.com/identity/protocols/oauth2/native-app
- https://developers.google.com/drive/api/guides/api-specific-auth
- https://developers.google.com/drive/api/guides/about-sdk
- https://support.google.com/cloud/answer/9110914

Mock tests verify pagination, all-drives flags, bearer authentication, retry/permission handling, URL parsing and missing configuration. They do not establish live operation, Google approval or production OAuth security audit completion.

## Android authorization

Android uses Google's native AuthorizationClient SDK for the same read-only Drive scope. A Desktop OAuth JSON cannot configure Android authorization. In the same Google Cloud project, enable Drive API, configure the consent screen/test users, and create an **Android OAuth client** with:

- Package: `com.albumselector.app`
- Current development APK signing certificate SHA-1: `50:B1:15:BF:55:1F:BC:CF:5C:C2:85:E6:34:F0:92:09:8A:81:9A:46`

This fingerprint was verified against the APK signing certificate, not its public-key digest. Verify each APK with `apksigner verify --print-certs` or its SIGNATURE_REPORT.txt. Register production keystore and Google Play app-signing fingerprints separately when those keys are used. Android clients have no desktop client secret to embed; package/certificate registration authorizes the native SDK.

Use **Open Drive link** in the mobile app. With a public-access API key configured, it tries public access first; otherwise it requests Google authorization. Account selection/consent appears when required. Access tokens stay in memory and are reacquired through Google Play services on reopen/expiry. Projects and manifests contain no tokens. Cancelling authorization cancels the import without adding partial photograph records. The Google account needs access to the linked files and must be permitted by the consent screen while the Cloud project is in testing.

Implementation/build tests and mocked remote workflow tests are separate from live sign-in validation, pending Cloud registration and an authorized test account. iOS needs a separate native adapter and platform OAuth registration; no private iOS Drive sign-in is claimed.

Reference: [Google's Android authorization guide](https://developer.android.com/identity/authorization).
