# Third-party notices

The application owner's licence is defined in LICENSE; no public open-source licence has been selected. This does not alter dependency or model licences.

Generated package/model notices are in [docs/THIRD_PARTY_LICENSES.txt](docs/THIRD_PARTY_LICENSES.txt). Regenerate them with `dotnet run --project tools/AlbumSelector.Tools -c Release -- notices .` after restoring each release dependency graph.

Model provenance, licences, download locations, sizes and SHA-256 checksums are pinned in models/manifest.json, with accompanying licence files. Model weights are downloaded for development and bundled in licensed release builds; they are excluded from Git.

Licensed photographic test fixtures and actual UI screenshots use sources documented in tests/AlbumSelector.Tests/Fixtures/README.md. Do not replace them with private client photographs. Review the installed Inno Setup licence configuration before commercial distribution.
