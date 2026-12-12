# Security

Do not attach tokens, signing material, private photographs or project databases to public issues. Until a repository security contact is configured, contact the distributor privately for vulnerability reports; no contact address is invented here.

Photographs and AI analysis remain local. Desktop Google OAuth tokens use Windows DPAPI where available; other desktop platforms currently retain credentials only for the session. Mobile OAuth is not enabled. Android imports use the system picker and streams rather than broad filesystem access. Mobile private copies are removed with app data.

Update downloads must match release manifest architecture, size and SHA-256. A checksum proves consistency with the manifest, not publisher identity. Unsigned packages require independent trust in their distributor. Updates are never executed automatically. See docs/SIGNING_GUIDE.md.

Run `dotnet list AlbumSelector.sln package --vulnerable --include-transitive` before release. Treat package and model checksum failures as release blockers. See KNOWN_LIMITATIONS.md for unvalidated platforms and missing functionality.
