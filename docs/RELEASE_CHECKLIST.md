# Release checklist

- [ ] Release scope and known limitations accurately describe the implemented platform support.
- [ ] Authoritative version, monotonically increasing build, tag and generated properties agree.
- [ ] Shared regression, actual platform startup, import, selection, persistence, export and analysis tests pass.
- [ ] Required native packages exist; inspect their architectures and native dependencies.
- [ ] Installer upgrade/uninstall and project preservation tested on representative devices.
- [ ] Signing identities, Android package signatures, Apple profiles/notarization and Windows signatures verified where claimed.
- [ ] Model hashes/licences and transitive package vulnerability audit reviewed.
- [ ] Private files/keys/tokens omitted from Git, source archives and artifacts.
- [ ] Package sizes, checksums, manifest and platform reports match exact artifacts.
- [ ] OAuth distributor setup and privacy/store disclosures reviewed.
- [ ] Repository visibility and publication authorized; exact assets/manifest verified before the workflow publishes its staged draft.


Follow [RELEASE_RUNBOOK.md](RELEASE_RUNBOOK.md) in order. Beta is the currently authorized distribution channel, not a claim that unfinished iOS/native/provider work is complete. Live publication and old-app upgrades must be verified separately.
