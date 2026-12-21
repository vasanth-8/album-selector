# Current implementation status

For the product walkthrough see [Product guide](docs/PRODUCT_GUIDE.md); for the exact pending release steps see [handoff](docs/CONTINUATION.md) and [release runbook](docs/RELEASE_RUNBOOK.md). Version 1.0.0-beta.2/build 1004 is a published prerelease. See [release verification](docs/RELEASE_BETA2_VERIFICATION.md) for exact CI/public-feed/native evidence and remaining limits.

| Area | Implementation |
|---|---|
| Review | Keep/favourite/rating, categories/tags, filters/sort, undo/redo and autosaved SQLite projects. |
| Gallery | Virtualised thumbnails; independent current/Keep/Best choice states; compact metadata; source folder filtering/removal and overlap identity handling. |
| Analysis | Four modes, applicable-metric scores, local lazy models, bounded anchors, subject/scene grouping and SHA-256 exact copies in one Best choice workflow. No separate duplicate UI. |
| Preview | Thumbnail-first progressive loading, standard/HD setting (HD off by default), cursor zoom/pan, filmstrip and navigation; shared mobile swipe. |
| Sources | Local imports, Drive URLs/auth adapters, saved-source reconnect; desktop relocation and mobile verified source relink. Platform permissions differ. |
| Export | Filename formats/contact sheets; desktop originals and mobile ZIP; reserved batch conflict plans, explicit overwrite and truthful manifests. |
| Projects | Recent projects, portable project copies/backups, close prompt on desktop; mobile OS-safe autosave. Originals are separate from project DBs. |
| Storage | Disposable system-temp cache sessions, normal-exit/next-launch recovery; durable originals and projects retained. |
| Updates | Shared GitHub checker/downloader, startup/manual checks, verified bytes, explicit Windows installer launch; mobile saves package, iOS uses store. Remote publication still requires repository/auth/signing setup and successful CI. |
| Distribution | Authoritative version and tag workflow with manifests/checksums, persistent APK identity checks and ordered maintainer instructions. Public release state must be checked externally. |

Previous 0.4.35: 366 tests and versioned Windows/Android local packages; native checks described in [its report](docs/BEST_CHOICE_UNIFIED_TEST_REPORT.md). 1.0.0 passed 378 tests/format checks, workflow/script/hygiene validation and native Android same-certificate upgrade/state/update-error checks. See [the new verification report](docs/UPDATE_RELEASE_TEST_REPORT.md). Earlier source/repository setup exists, but no public release exists. Publication status is recorded in the current handoff; no push/draft alone establishes a public release. See BETA_TESTING.md for current-build evidence. [Platform status](docs/PLATFORM_FIX_STATUS.md) and [known limitations](KNOWN_LIMITATIONS.md) distinguish shared code from native evidence.
