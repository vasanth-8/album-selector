# Privacy and data removal

Local photographs are opened read-only. The app contains no analytics client, paid API integration or mandatory account. Scene/face analysis runs locally; no photographs or embeddings are uploaded to an AI service. Model downloads occur during development setup, not local user photo browsing.

Project files store source locations, filenames, review metadata, hashes, analysis group IDs and quality recommendations. Review metadata can be sensitive; use appropriate folder permissions and encrypt storage if needed. Face embeddings are not persisted in this build. The model weights do not contain user-specific face records.

Google sign-in sends the desktop OAuth client identifier, requested scope and PKCE challenge to Google in the system browser. Code/token exchange and Drive browsing use Google's HTTPS services. Tokens are outside projects and encrypted with per-user Windows DPAPI; macOS/Linux are currently session-only. Disconnect Google Drive removes locally persisted credentials. Revoking the app from your Google account is a separate action you control.

Default Windows data: %LOCALAPPDATA%\AlbumSelector. On macOS: ~/Library/Application Support/AlbumSelector and ~/Library/Caches/AlbumSelector. On Linux: XDG_DATA_HOME/AlbumSelector and XDG_CACHE_HOME/AlbumSelector, with standard ~/.local/share and ~/.cache fallbacks. The ALBUMSELECTOR_DATA environment variable can isolate preferences/projects for testing; cache defaults follow platform conventions.

Settings can clear disposable thumbnails and disconnect Google. To remove all local application state, close the app and remove its application-data/cache directories using your operating system. Remove user-chosen .albumproject files and their sidecars only if you no longer need their selections. Originals remain in their chosen source folders. Uninstalling does not erase user projects or originals.

No automatic crash uploader is configured. Build/test logs are local development artifacts and can contain local paths; review before sharing. Release source archives allowlist project code/assets/docs and exclude generated sample photos, databases, OAuth configuration and tokens. A broader privacy/security review remains necessary before public release.
