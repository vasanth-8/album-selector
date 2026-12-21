# Album Selector

<img src="assets/album-selector.png" width="72" alt="Album Selector logo" />

Review photographs, keep your album selections, organise categories/tags and export filename lists or copies. Local-first C#/.NET 10/Avalonia application with shared desktop and mobile services. Original photographs are never edited or deleted by review or folder removal.

**[1.0.0-beta.2 / build 1004 is published](https://github.com/vasanth-8/album-selector/releases/tag/v1.0.0-beta.2)** as a prerelease. See [release notes](docs/releases/1.0.0-beta.2.md), [executed verification and limits](docs/RELEASE_BETA2_VERIFICATION.md) and the [current handoff](docs/CONTINUATION.md).

![Desktop gallery using licensed demonstration photographs](docs/images/product-gallery.png)

## Use the product

Start with the illustrated **[Product guide](docs/PRODUCT_GUIDE.md)**. It covers installation, local/Drive imports, review and preview, Best choice, labels, filters, exports, transferring projects, updates and recovery. The shorter [User guide](docs/USER_GUIDE.md) remains available.

- Local folders and Drive links; source-relative folder filtering and imported-location inspection.
- Keep, favourite, clickable star ratings, case-insensitive categories/tags, undo/redo and autosaved projects.
- Preview with filmstrip, cursor-centred zoom/pan; swipe navigation on mobile. HD previews default off.
- One **Best choice** star on normal thumbnails for similar photographs and verified identical copies. No separate Duplicate Finder. Technical scores are suggestions; Keep decisions remain yours.
- Filename lists, contact sheets and original-byte exports with previewed conflict plans, manifests and explicit overwrite decisions. Mobile exports original copies as ZIP where a desktop folder-copy API is unavailable.
- Recent projects, transferable project copies and source relinking after moving to another device.
- In-app GitHub release checks, verified downloads and explicit installation. Old 0.4.x installations need a first manual installer upgrade to gain the new updater. See [release/update runbook](docs/RELEASE_RUNBOOK.md).

## Install and platform scope

After publication, use the matching asset on the repository's GitHub Releases page: Windows Setup/portable, platform-specific desktop packages, or Android APK. Android APK updates require the same signing certificate; iOS distribution requires App Store/TestFlight and a Mac-based release process. The previous Android packages used a development key. Do not uninstall an app containing private imported originals without a backup.

Shared code is not proof of native parity. Windows and Android have local build/test evidence; physical-device, iOS/macOS/Linux, clean-machine installer and broad photographic accuracy limitations are recorded in [platform status](docs/PLATFORM_FIX_STATUS.md) and [known limitations](KNOWN_LIMITATIONS.md). Optional Drive features depend on distributor Google configuration; end users should not need a Google Cloud project.

## Build and test

Google Drive sign-in currently requires an account added by the developer as a **Google Cloud test user**, plus platform configuration. Packages contain no supplied credential JSON. Windows developer provisioning uses account-bound DPAPI storage; other-device provisioning is pending. See [Google configuration and security](docs/GOOGLE_OAUTH_SETUP.md).

The SDK is pinned in `global.json`; version/build/channel are in `version.json`. Windows uses PowerShell 7 or the supplied wrappers:

```powershell
./setup.ps1
./test.ps1
./build.ps1
./scripts/windows/Invoke-AlbumBuild.ps1 -Action smoke
./build_installer.ps1
./build_android.ps1 -Configuration Release -Architecture universal
```

Run Android and desktop restore/build commands sequentially in one checkout. Android requires its workload, SDK and JDK 21. On macOS/Linux start with `bash setup.sh` and `bash test.sh`. iOS requires Mac/Xcode. Details: [Build guide](docs/BUILD_GUIDE.md), [mobile builds](docs/MOBILE_BUILD_GUIDE.md), [cross-platform builds](docs/CROSS_PLATFORM_BUILD_GUIDE.md).

## Maintain or release

AI tools and contributors must read **[AGENTS.md](AGENTS.md)** first, then [CONTINUATION](docs/CONTINUATION.md). Claude, Copilot and Cursor entry files link to the same instructions; no custom local skill installation is required. Preserve the working tree and never commit user photographs, project databases, OAuth tokens or signing keys.

Follow the ordered [release runbook](docs/RELEASE_RUNBOOK.md), [release checklist](docs/RELEASE_CHECKLIST.md) and [contribution guide](CONTRIBUTING.md). A source push alone does not publish an update. A matching authorized `v*` tag starts the workflow; validated packages/manifest are uploaded as a draft and then published automatically. Mandatory CI/signing failures block publication.

See the [documentation index](docs/README.md), [release notes](docs/RELEASE_NOTES.md), [licences](docs/THIRD_PARTY_LICENSES.txt), [privacy](PRIVACY.md) and [security policy](SECURITY.md). `artifacts/` and `release/` are ignored generated outputs and need not exist in a fresh checkout.
