# GitHub setup

Local Git was initialized with main. No remote, public repository or source push is created automatically. Choose private/public visibility explicitly. Install Git and GitHub CLI, then authenticate using `gh auth login` and browser sign-in; a manually created personal token is unnecessary.

After reviewing the repository for private files:

```powershell
git status --short
git add .
git diff --cached --stat
git commit -m 'Add mobile workspace and draft release tooling'
gh repo create OWNER/AlbumSelector --private --source . --remote origin
```

Use your own OWNER, and select --public only after an explicit decision to publish source. Repository creation is an external action; these instructions do not perform it. Review `.gitignore`, SECURITY.md and model licences. AI weights are excluded from Git and downloaded through models/manifest.json.

Run `./publish_github.ps1 -DryRun` to inspect authentication, origin, visibility, version, working tree and existing release state. Without DryRun the script requests PUSH confirmation, creates a version tag without overwriting old tags, pushes committed source and triggers the draft workflow. See GITHUB_RELEASE_GUIDE.md. Never place access tokens or signing keys in project files.
