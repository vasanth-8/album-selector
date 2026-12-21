# Google Drive distributor configuration

## Current beta access and credential policy

The user now authorizes beta.2 push/publication after release verification; credential files remain excluded. The Google OAuth consent screen is currently in **Testing**: Drive sign-in is available only to Google accounts the developer adds under **Google Auth Platform → Audience → Test users**. The account also needs permission to the linked Drive photographs. Google may show an unverified-app warning; Drive authorizations and refresh tokens expire after seven days in Testing, requiring sign-in again. This restriction is controlled by Google Cloud, not by this computer. See [Google's test-user policy](https://support.google.com/cloud/answer/15549945?hl=en).

An iOS client plist has now been supplied and validated; native iOS authorization, Keychain and Mac/device validation remain pending. Android needs package/signing-certificate registration. Additional device/platform provisioning is still pending. Being a test user does not replace missing platform integration.

The supplied Desktop JSON is excluded from source, installers, portable ZIPs and Android packages. Builds no longer copy root `oauth.json` or `drive-public.json`; desktop publish/archive checks reject known credential files, including protected client/token files. Do not restore credential injection in CI.

On Windows, a developer can provision the original downloaded Desktop JSON privately for the current Windows account:

```powershell
./scripts/Protect-GoogleConfiguration.ps1 -InputPath '<private path to Desktop client JSON>'
```

This writes only DPAPI ciphertext to `%LOCALAPPDATA%\AlbumSelector\google-oauth-client.bin`, verifies it before replacing the prior protected configuration, and preserves the supplied original. An identical legacy `oauth.json` copy in that app-data directory is removed; unrelated files are retained. The protected file takes precedence over legacy configuration and must not be copied between users/devices or packaged. Tokens remain separately protected by Windows DPAPI. macOS/Linux token persistence remains session-only; their private provisioning is pending.

DPAPI prevents casually reading the JSON/secret from a file; it does not make a local application a confidential client. A process running as the same Windows user can access data protected for that user, and the app uses the configuration in memory. Embedding, obfuscating or shipping an encrypted shared key cannot guarantee secrecy from the device owner. Google treats Desktop OAuth clients as public clients; PKCE protects the authorization flow. If a credential must never reach a device, use a separately designed server-side confidential-client flow and keep it on the server. No such backend is implemented here. See [Google's Desktop OAuth guidance](https://developers.google.com/identity/protocols/oauth2/native-app).

## Public links without Google sign-in

The desktop sidebar has **Open Drive link**, which tries public access and uses OAuth when authentication is needed. Without a public API key it uses OAuth directly. It accepts public image links and folder links, recursively pages through image files, preserves folder/file resource keys and downloads original bytes through the existing export planner. Expired public thumbnail links are refreshed from metadata. It does not grant access to private files.

The distributor must enable Drive API in a Google Cloud project and provide an API key restricted to the Drive API, with appropriate quota limits. For private developer provisioning, place `drive-public.json` in the per-user app-data directory, or use the API-key field in Open Drive link. Do not place it in a distributable or inject it into a build:

```json
{ "ApiKey": "YOUR_DRIVE_API_KEY" }
```

This file is ignored by Git and excluded from source and binary packages. The desktop project no longer copies it into published output. No real key is included in this beta. Alternatively, enter a key in the public-link dialog. Remember API key stores it in the app's local data directory, separate from projects and export manifests; unchecked means session-only. This API key is not an OAuth credential or a Google password. Never use an OAuth client secret in this field.

Public sources retain the `public-drive:` source-ID prefix through SQLite and export snapshots. Public requests do not read or write the OAuth credential store. When public access becomes unavailable, an already connected OAuth session or configured native authorization adapter can retry with authenticated access while retaining the same photograph IDs and reviews. API keys are sent in the `X-Goog-Api-Key` header only to the Drive API origin, not thumbnail hosts or URL query strings.

Automated HTTP-handler and actual Avalonia dialog tests cover listing, pagination, recursive resource keys, individual images, permissions, project reopen, expired thumbnails and byte-for-byte original export. A real API key and public test link are still needed for live Google validation.

References: [public folder listing](https://developers.google.com/workspace/drive/api/guides/search-files#list_files_in_a_public_folder), [resource keys](https://developers.google.com/workspace/drive/api/guides/resource-keys), [API key header](https://docs.cloud.google.com/apis/docs/system-parameters).

## Private folders with Google sign-in

Beta packages contain no OAuth client configuration. The developer Windows account uses a privately provisioned, DPAPI-protected Desktop configuration; the current beta has not completed live sign-in validation. Google verification/security assessment has not been completed. End users must not be asked to create Cloud projects.

The distributor creates a Google Cloud project, enables Drive API v3, configures an external OAuth consent screen with an app name/support contact/privacy policy/domain, and registers a Desktop OAuth client. During testing, add authorised test accounts. Read Google's current OAuth restricted-scope verification and security-assessment requirements for drive.readonly before a public release. The integration deliberately requests drive.readonly because drive.file does not grant full browsing of accessible photographs.

For current Windows provisioning use the protected configuration tool above. Legacy installations can still read oauth.json from app data or beside the executable, but distributing those plaintext files is prohibited by the current beta policy. The legacy custom format remains accepted for compatibility:

```json
{ "ClientId": "DESKTOP_CLIENT_ID.apps.googleusercontent.com", "ClientSecret": "DESKTOP_CLIENT_SECRET_IF_ISSUED" }
```

Desktop clients are public clients: the client secret is not a security boundary. Never use a service-account private key. This example contains no real credentials. Source and binary packages exclude oauth.json; do not inject the supplied credential into a build. Never place refresh tokens in a project, build log or source tree.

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
## Earlier CI package artifacts requiring review

The earlier build1002 policy bundled the Desktop client JSON in desktop packages. Eleven unexpired desktop package artifacts from preflights [50390819623](https://github.com/vasanth-8/album-selector/actions/runs/50390819623), [50392454615](https://github.com/vasanth-8/album-selector/actions/runs/50392454615) and [50393160564](https://github.com/vasanth-8/album-selector/actions/runs/50393160564) were still listed on2026-12-21. These older artifacts can contain that readable client configuration. The new local beta policy does not remove historical artifacts or rotate the Google client.

Under the latest release authorization, all11 identified desktop package artifacts were deleted and each verified404. This removes those artifact downloads and does not revoke copies downloaded earlier. Review the OAuth client in Google Cloud before broader distribution. Do not claim the supplied configuration has never been present in a downloadable build. The current beta contains none of the supplied client values, as checked against its publish files/ZIP/APK entries without logging the values.

## iOS client received — raw configuration stays private

The supplied iOS client plist was validated locally: its bundle ID matches `com.albumselector.app`, the client ID and reversed callback identifier are consistent, and no client secret, access/refresh token or private-key field is present. The original remains in the developer's private credentials directory. Neither its values nor its absolute path are recorded in repository documentation. It is not copied into source, resources, installers or packages.

A shared `Directory.Build.targets` guard applies to the desktop, Android and iOS hosts and their shared product libraries. It checks resource inputs and output directories using `packaging/private-configuration-pattern.txt`, covering Google plist/JSON files, downloaded client configurations and protected client/token files. Link/LogicalName/TargetPath aliases are checked as well as original resource paths. Standard application Info.plist metadata remains allowed. Windows/macOS/Linux package steps recheck their output directories; Android APK/AAB staging and ZIP/source checks reject raw configuration entries. Git ignores common downloaded filenames and repository readiness checks reject them. Do not replace these controls with obfuscation or bundle the original plist as a GoogleService-Info resource.

The public template is `packaging/desktop-oauth-template.json`; it contains placeholders only. Never put real values in a tracked template.

Verification: all380 Windows shared/desktop tests and formatting passed;20 archive safety cases and77 shared MSBuild guard cases passed. The guard cases use SDK-independent fixture projects named for the three hosts and four product libraries; they are not native Android/iOS compilation or live sign-in evidence. Existing beta portable/APK entries passed the stricter archive checks. An actual iOS native authorization adapter, secure token persistence and Mac/device validation are still pending; supplying this file alone does not enable private iOS Drive access.

**Visibility limit:** CLIENT_ID, reversed callback identifiers and bundle IDs identify a public native client. An enabled native OAuth flow needs public identifiers in requests/metadata, where the device owner can inspect them. Keeping the original downloaded file out of the package prevents casual exposure of that file; it cannot make these identifiers confidential. Confidential client secrets must remain on a separately designed backend. Windows DPAPI protects stored configuration from casual file viewing, Android currently reacquires tokens in memory, and iOS Keychain integration remains pending. No claim is made that locally used secrets are unrecoverable by the device owner.
