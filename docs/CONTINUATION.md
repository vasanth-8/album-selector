# Current handoff — 1.0.0 release preparation

Read [AGENTS.md](../AGENTS.md) first. Preserve the existing working tree. Historical 0.4.x notes are in [release notes](RELEASE_NOTES.md); they are not current build evidence.

## User's current goal

Prepare/push the full application as 1.0.0, add GitHub-based in-app updates, clean source distribution and document the product/release sequence for other AI tools. The intended account is `vasanth-8`; planned repository `vasanth-8/album-selector`. Repository creation/public visibility and GitHub authentication/publication must be verified, never assumed.

## Implemented in this working tree

- Version 1.0.0/build1000/stable; `version.json` is authoritative. Shared embedded `update-source.json` points to the planned public repository.
- Desktop/mobile App updates UI: automatic startup checks, manual checks, prerelease preference, matching architecture packages, verified streamed downloads. Windows installation requires an explicit click and rechecks the file. Other hosts save a verified package for the OS installer; iOS uses its store. Offline checks do not block local review. Older 0.4.x requires one manual bootstrap installer upgrade.
- Release tag workflow now validates repository/version/tag, runs checks and platform builds, requires persistent Android signing, creates a draft with all assets/manifest/checksums and then publishes automatically. Plain branch pushes do not publish. Missing signing setup/mandatory CI errors block publication. Optional distributor Drive secrets are injected into ignored binary configuration, never source archives.
- Existing accumulated fixes remain: unified Best choice star for similar/identical shots; preview/filmstrip/HD settings; folder import identity/filter/removal/relink; Title Case categories/tags and thumbnail metadata; safe batch export planning/manifests; source locations; autosave/Recent/save-copy close prompt; temporary thumbnail sessions; screen-aware desktop window placement.
- Documentation has an illustrated [product guide](PRODUCT_GUIDE.md), [index](README.md) and ordered [release/update runbook](RELEASE_RUNBOOK.md). Current screenshots use licensed fixtures/generated samples. Old illustrative screenshots retain their historical context.

## Verification/publication state

Previous 0.4.35 passed 366 automated tests, native Android analysis/relink/reopen and packaged Windows startup on one connected 150% monitor. Those packages remain local historical outputs. The full 1.0.0 suite and formatting checks passed: 378 tests. Workflow syntax/PowerShell parsing/hygiene/link checks passed. The local universal Android APK upgraded 0.4.35 in the API36 x64 emulator with reviews preserved; the native update UI handled the still-uncreated repository’s 404 and remained usable. Installed APK hash/signature were verified. See UPDATE_RELEASE_TEST_REPORT.md. Windows installer/portable built and passed packaged startup/restoration/maximize on the connected 150% monitor. Local candidate assets/manifest/checksums are verified in release/v1.0.0, explicitly marked as local pre-publication candidates; remote publication remains blocked. Do not report a local candidate as an already published release. The source was not pushed when this preparation began; the checkout initially had no Git remote, and GitHub CLI required device authentication.

## Next steps in order

1. Run `scripts/release/Test-RepositoryReadiness.ps1`, focused/full tests and affected native builds. Review [known limitations](../KNOWN_LIMITATIONS.md).
2. Finish owner GitHub authentication and explicit public/private choice. Create/configure the intended repository only with that authorization.
3. Configure persistent Android signing secrets + expected certificate fingerprint; register that certificate in Google Cloud. Add optional distributor Drive secrets if shipping Google sign-in/API config.
4. Review/commit intended tracked and new source files; include the accumulated fixes and new docs. Never include ignored build outputs/real photos/keys/tokens.
5. Follow [RELEASE_RUNBOOK.md](RELEASE_RUNBOOK.md): push source, matching annotated tag, monitor actual CI, verify publication/manifest/checksums and test an old installation's real upgrade.
6. Update this handoff with commit/run/release URLs and exact validation. Do not bypass a failed job, force-rewrite a release tag, or silently uninstall older apps.

Native iOS/macOS/Linux and physical devices remain separate validation tasks. Local synthetic/photo regression tests do not certify broad photographic accuracy or every native platform.

GitHub device sign-in expired without completion. The public/private repository question is still unanswered. Do not infer approval from elapsed time. No Git remote/source/tag/release has been pushed as part of this work. Complete authentication and the release runbook before creating/publishing the repository.
