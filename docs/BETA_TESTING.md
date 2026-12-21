**Current release task:** beta.2/build1004 push/publication is authorized after local build and update verification. Earlier beta.1 holds below describe the recorded preparation period; see [current handoff](CONTINUATION.md) and [beta.2 notes](releases/1.0.0-beta.2.md).

# Local beta manual testing

**Version:** 1.0.0-beta.1, build1003, beta. **Publication hold:** do not push or publish until the user tests and explicitly approves.

## Packages and automated evidence

Local packages will be staged under `release/v1.0.0-beta.1`. The current beta and0.4.35 upgrade baseline are retained;98 obsolete/generated targets were removed in the authorized local cleanup. See [cleanup verification](CLEANUP_VERIFICATION.md). This beta has no public GitHub Release. Current beta: all380 tests and formatting passed;27 focused Drive tests and13 archive safety cases passed. The actual publish guard rejected a credential fixture. Windows publish/installer/portable and isolated startup passed on one monitor at150%. Android universal Release APK versionName1.0.0-beta.1/versionCode1003 contains arm64-v8a/x86_64 and retains the existing development signing certificate. Native Android UI/manual upgrade, physical devices and current-beta Mac/iOS builds remain pending; build1002 CI does not establish beta1003 coverage.

The beta excludes supplied credential JSON and protected client/token files. Developer Windows sign-in uses account-bound DPAPI configuration. Other-device provisioning is pending. Google Cloud consent remains in Testing: the developer must add the Google account as a test user, and that account must have access to the photos. See [Google setup](GOOGLE_OAUTH_SETUP.md).

## Manual checks before approving a push

1. Open the desktop beta or upgrade Android with the matching signed APK. Confirm the displayed beta version and that existing projects, selections, favourites, categories, tags and ratings remain available. Keep a transferable project backup before testing on another device.
2. Import a parent and subfolder in either order. Check no duplicate imports, correct folder filtering, full folder names/tooltips, imported-location inspection and folder removal without source-file deletion.
3. Toggle Keep/favourite, set/clear stars and add/select/rename categories and tags. Check stable gallery/scroll position, case-insensitive suggestions/filters, clear search and Asc/Desc labels.
4. Open preview, navigate with arrows/filmstrip (swipe on mobile), zoom at the cursor and drag after zooming. HD should default off; standard/HD settings and thumbnail-first loading should behave as expected.
5. Open a Drive link using the provisioned developer configuration and an added Google Cloud test user. Check listing/loading feedback, previews, saved-project reopen and repeated links without duplicates. Unlisted accounts and missing platform setup are expected to be refused; do not treat them as general account access.
6. Export kept photos in each format you use. Check automatic folder categories and manual overrides, previewed conflict names, explicit overwrite, manifests and copied bytes. Transfer/relink a project to a different source location and verify selections before export.
7. On Windows, restore/maximize, move between monitors at different scales and open dialogs near screen edges. Check that each stays within one working area without flicker or fields hidden by scrollbars.
8. Close/reopen, check Recent projects and the save-copy prompt. Disposable image caches should clear on normal exit; durable projects/originals must remain.
9. Run Best choice on human, object/scene and mixed samples. Recommendations should appear on normal thumbnails, leave Keep decisions intact and retain unique/no-face photos.

Report the platform/version, steps, expected/actual result and a screenshot with private data hidden. This manual checklist is pending until the user reports results; automated/headless/emulator checks do not replace it.

## Credential and source verification

The published Windows Services assembly read the protected developer configuration successfully. The plaintext app-data JSON copy is absent; the supplied private original was preserved.254 Windows publish files and1111 portable/APK entries were scanned: no supplied client ID/secret values or credential filenames found, with no values logged. APK signature matches certificate SHA-256 `7e5c2eb1c9742e4d7f007e4fddb715519bf1b282bd02c1cd9cc24f1415893ccb`; this remains a development certificate.

Automatic approval review blocked the combined Android UI verification command with “blocked by policy”. The narrower read-only artifact audit completed separately; no blocked UI action was retried. The owned test emulator was stopped. Current-beta Android UI upgrade testing is therefore pending manual testing, rather than claimed as passed.

Eleven earlier GitHub desktop package artifacts can contain the Desktop OAuth JSON under the old packaging policy. They remain online pending explicit deletion approval; this beta cleanup has not removed them. See [Google configuration](GOOGLE_OAUTH_SETUP.md#earlier-ci-package-artifacts-requiring-review). No new source push, tag, remote build or release publication occurred during this local beta work.
