# Privacy

Album Selector has no advertising SDK, analytics service, subscription or remote AI endpoint. Local selections, categories, ratings and analysis metadata are saved in a SQLite project. Thumbnails are cached locally. Models run locally; face vectors are not stored in project snapshots.

Desktop Drive access is initiated by the user and communicates directly with Google. Desktop OAuth requires distributor configuration. Mobile Google sign-in and automatic cloud project sync are not enabled in this development build.

Mobile photographs chosen through the system document picker are copied as streams into app-private storage so that reviews survive permission loss. The source library remains unchanged. A provider may supply a representation rather than a camera original; the app does not certify it as the original. Removing app data deletes private imports and local reviews. Export reviews before uninstalling.

Review snapshots contain stable photo IDs and review metadata. They exclude local paths, originals, credentials and face analysis. Sharing a snapshot is an explicit action. Snapshot files are not encrypted by this application; choose trusted storage.

Manual update checks, when a distributor repository is configured, contact GitHub. They send ordinary HTTP request metadata and application user-agent, without photo or project contents. Automatic checks are not enabled. Store privacy declarations require distributor review before submission.

In-app updates contact the configured public GitHub repository for release metadata on startup when enabled and on manual checks. Disable startup checks in App updates. Package downloads are user-requested and SHA-256/size checked; installation is explicit. No GitHub login/token is required for public app updates. Verified installer downloads use a separate system-temporary AlbumSelector/Updates directory; ordinary thumbnail cleanup does not remove a running installer. User-saved packages remain where you save them.
