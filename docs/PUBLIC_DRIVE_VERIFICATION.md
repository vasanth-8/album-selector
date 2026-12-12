# Drive link verification — 0.4.6

The desktop sidebar and dialog are named Open Drive link. The dialog accepts public or private image/folder links and does not require the user to enter an API key. Connection settings is collapsed by default.

The service checks the linked item's metadata before enumeration, tries API-key access when configured, and falls back to OAuth for authentication-related access failures. It retries the same link with resource keys intact. Without a public key, it authenticates directly. Cancellation returns no partial import; project sources/photos are committed only after complete enumeration. API configuration/quota errors do not invoke OAuth.

Google's downloaded installed-client JSON and the existing custom OAuth format are accepted. Web clients and malformed JSON get readable errors. Per-user app-data configuration takes priority over executable-folder configuration. The developer's supplied Desktop OAuth file was validated and configured locally without printing its contents or copying it into the repository or release packages. Live sign-in has not been completed in this task.

Executed coverage includes recursive pagination/resource keys, public image links, public/private folder and image fallback, absent API key, API/quota errors, cancellation, no OAuth access during successful public browsing, expired thumbnails, project reopen, original-byte export, manifest key exclusion and actual compiled Avalonia sidebar/dialog interaction. Full Release suite: 223 passed, zero failed/skipped; whitespace verification passed. Results are in TEST_REPORT.html and artifacts/DRIVE_LINK_CLEANUP_TEST_LOG.txt. Rendered dialogs use synthetic links and masked test keys.

Earlier runs exposed preview-test cleanup locks (all seven preview tests passed in isolation and a subsequent full run) and a malformed-null OAuth configuration regression, which was fixed before final validation. Preview test windows now close in finally blocks so cleanup cannot hide an assertion failure. No real API key is bundled. Live Google access still requires browser sign-in and a test link. Native Windows UI interaction is not established by headless rendering.
