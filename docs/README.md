**Current release task:** beta.2/build1004 push/publication is authorized after local build and update verification. Earlier beta.1 holds below describe the recorded preparation period; see [current handoff](CONTINUATION.md) and [beta.2 notes](releases/1.0.0-beta.2.md).

**Current local beta:** [manual checks and verification](BETA_TESTING.md). No push or publication until the user approves.

# Documentation map

## End users

- [Illustrated product guide](PRODUCT_GUIDE.md): the complete workflow, screenshots and troubleshooting.
- [Short user guide](USER_GUIDE.md), [export formats](EXPORT_FORMATS.md), [copy conflicts](BATCH_COPY_CONFLICTS.md).
- [Best choice](BEST_SHOT_FINDER.md), [privacy](../PRIVACY.md), [security](../SECURITY.md).

## Maintainers and AI tools

- [Repository instructions](../AGENTS.md) → [current handoff](CONTINUATION.md) → [ordered release/update runbook](RELEASE_RUNBOOK.md).
- [Build guide](BUILD_GUIDE.md), [mobile builds](MOBILE_BUILD_GUIDE.md), [cross-platform builds](CROSS_PLATFORM_BUILD_GUIDE.md).
- [Google distributor setup](GOOGLE_OAUTH_SETUP.md), [signing](SIGNING_GUIDE.md), [window placement](WINDOW_PLACEMENT.md).
- [Release checklist](RELEASE_CHECKLIST.md), [contributing](../CONTRIBUTING.md), [release notes](RELEASE_NOTES.md).

## Scope and evidence

- [Current implementation](../IMPLEMENTATION_STATUS.md), [platform status](PLATFORM_FIX_STATUS.md), [known limitations](../KNOWN_LIMITATIONS.md).
- Versioned test reports record their own build. Local generated outputs under `artifacts/` and `release/` are not source-controlled release history.
- Product screenshots are generated from current headless UI tests with licensed fixtures, plus a labelled native Android 1.0.0 sample. Reproduce desktop screenshots using `ALBUMSELECTOR_CAPTURE_DOCS=1` and the `UpdateUiTests` test filter; copy reviewed PNGs from `artifacts/product-screenshots` into `docs/images/product-*.png`. Fixture provenance: [licensed fixtures](../tests/AlbumSelector.Tests/Fixtures/README.md). Never use personal libraries for screenshots committed to Git.
