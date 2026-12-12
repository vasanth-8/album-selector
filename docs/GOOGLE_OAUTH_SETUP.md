# Google Drive distributor configuration

External release blocker: no desktop OAuth client is configured and live authentication has not been tested. Google verification/security assessment has not been completed. End users must not be asked to create Cloud projects.

The distributor creates a Google Cloud project, enables Drive API v3, configures an external OAuth consent screen with an app name/support contact/privacy policy/domain, and registers a Desktop OAuth client. During testing, add authorised test accounts. Read Google's current OAuth restricted-scope verification and security-assessment requirements for drive.readonly before a public release. The integration deliberately requests drive.readonly because drive.file does not grant full browsing of accessible photographs.

Place a distributor configuration named oauth.json beside AlbumSelector.exe:

```json
{ "ClientId": "DESKTOP_CLIENT_ID.apps.googleusercontent.com", "ClientSecret": "DESKTOP_CLIENT_SECRET_IF_ISSUED" }
```

Desktop clients are public clients: the client secret is not a security boundary. Never use a service-account private key. This example contains no real credentials. The source/release archive builder excludes oauth.json; distributor injection must be a reviewed release step. Never place refresh tokens in a project, build log or source tree.

Authentication uses the system browser, a random loopback port, state validation, PKCE S256, a three-minute callback deadline, refresh tokens and HTTPS token exchange. Windows storage is DPAPI ciphertext scoped to the current account. macOS/Linux currently retain tokens only in memory; native Keychain/Secret Service adapters remain pending. There is no plaintext persistence fallback.

The current UI imports root (My Drive), sharedWithMe or Drive folder URLs. API requests are paginated, cancellation-aware, use all-drives flags, selective fields and bounded exponential backoff for 429/5xx. Full Shared Drive discovery, shortcut resolution, individual-file import, resource-key propagation through folder enumeration, interrupted download resume, account collections and offline thumbnail persistence are not complete. Do not advertise full Drive acceptance until these are implemented and live-tested.

Official references:
- https://developers.google.com/identity/protocols/oauth2/native-app
- https://developers.google.com/drive/api/guides/api-specific-auth
- https://developers.google.com/drive/api/guides/about-sdk
- https://support.google.com/cloud/answer/9110914

Mock tests verify pagination, all-drives flags, bearer authentication, retry/permission handling, URL parsing and missing configuration. They do not establish live operation, Google approval or production OAuth security audit completion.
