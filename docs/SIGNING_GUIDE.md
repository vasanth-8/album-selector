# Signing guide

Unsigned Windows packages are usable development builds; SmartScreen reputation is not established. With a valid certificate and Windows SDK, sign a built executable/installer using `signtool sign /fd SHA256 /tr TIMESTAMP_URL /td SHA256 /sha1 CERT_THUMBPRINT FILE`, then verify with `signtool verify /pa /v FILE`. Use your actual certificate and trusted timestamp service. Do not claim signing merely because a certificate variable is present. Automated Windows signing is not yet wired into the release workflow.

See ANDROID_SIGNING_GUIDE.md and APPLE_SIGNING_GUIDE.md for mobile. Signing private keys belong in protected local stores or CI secrets, never Git, source ZIPs, logs or uploaded build artifacts. This repository does not include distribution signing identities.

Release manifests identify development-key APKs separately from unsigned AABs and distributor-signed packages. Hash validation checks consistency with metadata; unsigned update metadata alone does not prove publisher identity.

The tag workflow requires persistent Android signing secrets and verifies the configured certificate fingerprint before publishing. See [the ordered release runbook](RELEASE_RUNBOOK.md#android-update-identity) for upgrading previously distributed APKs and exact secret/variable names. Never substitute a newly generated key to get a failing release job to pass.
