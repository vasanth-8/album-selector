# Desktop layout and Google Drive help — 0.4.1

- Full regression suite: 189 passed, 0 failed, 0 skipped on the Windows development host.
- Eight new cases cover three window sizes, the actual Drive/help button flow, and malformed/missing OAuth setup.
- Layout bounds verified at logical client sizes 1040×640, 1280×720 and 1440×900. Settings and Help stay above the footer; categories remain reachable by scrolling.
- Photo counts and selection summary occupy a different row from task messages. Long messages are bounded and available through a tooltip.
- Unconfigured Drive clicks show a readable modal with Add a local folder and Read Google Drive help. Help opens the built-in Google Drive topic. No developer file path or Markdown reader is required.
- Missing/malformed provider configuration is rejected before credentials, browser launch or token exchange.
- Self-contained Windows x64 publish/startup smoke check passed.
- Current installer execution was blocked by the existing installation registration; the existing installation and user projects were left untouched. The installer was compiled, not installed over the user copy.
- Native DPI interaction, a clean Windows account and live Google sign-in were not tested. Google sign-in still requires an app-provider OAuth client.

These are actual compiled Avalonia headless renders, not native desktop screenshots:

![Fixed sidebar and footer](images/desktop-shell-fix.png)

![Readable Drive explanation](images/drive-setup-help.png)
