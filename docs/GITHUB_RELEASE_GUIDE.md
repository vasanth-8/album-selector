# GitHub draft releases

1. Complete RELEASE_CHECKLIST.md and review actual packages and limitations.
2. Update with `./set_version.ps1 -Version 0.3.1 -BuildNumber 301`. Build numbers must increase when versions change. `./set_version.ps1 -Check` detects stale generated props.
3. Run tests, build native packages, commit changes, and inspect `./publish_github.ps1 -DryRun`.
4. Run the publishing script only after approving destination and visibility. It requests a draft, never a public release.
5. Inspect Actions results, failed or blocked targets, artifact signatures, manifest/checksums and draft release contents. Publish manually only after review.

release.yml validates tag/version consistency, runs shared tests, builds native Windows/macOS/Linux jobs and Android, attempts an iOS simulator build/startup, aggregates actual versioned distributable files, hashes them and calls `gh release create --draft`. A failed mandatory build prevents aggregation. Simulator output remains a separate development artifact. It does not silently publish partial stable releases. iOS production signing and device archive aggregation remain incomplete.

No workflow has been executed remotely until a reviewed repository is configured and pushed. Current runner labels are recorded in PLATFORM_COMPATIBILITY.md. Native GitHub runner availability and billing depend on account/repository settings. The built-in workflow token is sufficient for draft creation; contents:write is restricted to the final aggregation job. Untrusted pull requests receive no signing secrets.

The release manifest records version, architecture, format, bytes, SHA-256, minimum OS, signing and compatibility. Checksums cover actual assets, not empty placeholders. GitHub assets must remain within the service's current per-file limit (verify before uploading). Signed installable iOS assets are not promised by GitHub hosting.
