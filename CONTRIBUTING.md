# Contributing

Read [AGENTS.md](AGENTS.md) for repository instructions and [docs/CONTINUATION.md](docs/CONTINUATION.md) for the current handoff. These apply equally to human and AI-assisted contributions.

Use the SDK pinned in global.json. Run setup.ps1 and test.ps1 on Windows, or setup.sh and test.sh on Linux/macOS. Mobile builds use separate entry points; see docs/MOBILE_BUILD_GUIDE.md. Keep desktop builds usable while changing shared services.

Add meaningful tests for persistence, permissions, analysis, or release validation changes. Record actual hardware and operating system validation in docs/PLATFORM_COMPATIBILITY.md. Do not describe mocks or headless renders as device tests.

Never commit personal photos, projects, credentials, signing keys, caches or generated packages. AI model binaries are downloaded using the checksum-pinned models/manifest.json. See LICENSE and docs/THIRD_PARTY_LICENSES.txt. The application has no selected public open-source licence; do not assume public redistribution rights from dependency licences.

Open a pull request with the behavior change, validation performed and outstanding platform blockers. Follow the existing MVVM and local-first design.
