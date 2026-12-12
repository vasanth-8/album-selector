# Project exchange and sync

The mobile More menu exports a JSON review snapshot containing stable photo IDs, keep/favourite/reject flags, ratings, categories, tags, colours, selection order and manual recommendations. It excludes originals, device paths, credentials and face analysis. Import applies matching IDs and preserves existing reviews by default. Unmatched and unique photographs are never removed.

This is explicit metadata exchange, not automatic cloud sync. It does not transfer photographs. Mobile private imports use streamed SHA-256 byte identities, so independently imported byte-identical images can match across mobile devices even when provider grants change. Desktop folder projects retain their existing source-relative identities; mobile snapshots do not automatically remap them. Full portable project import/source remapping and user-approved conflict resolution UI remain incomplete.

Never copy an active SQLite file through a cloud sync folder. Desktop Save project as creates a consistent SQLite backup through the database API. Review snapshots avoid live SQLite synchronization. No central server is used. Cloud-provider change sets, opt-in encryption, incremental sync, retry UI and minimal-scope write OAuth remain future work. Snapshot files are plaintext and should only be shared through user-selected trusted storage.

Current conflict preservation recognizes present review values (kept, favourite, rejected, nonzero rating, category/tags/colour or manual recommendation). An all-default record cannot distinguish a previously cleared decision from an unreviewed photo. Review import is an explicit user action; per-photo revision tracking and a complete conflict-review interface are not implemented. Back up projects before exchanging review metadata.
