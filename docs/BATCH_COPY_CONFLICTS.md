# Batch filename conflict resolution

Implemented in the 0.4.0 development build, extending consolidated requirements 39, 40, 43, 45, 46 and 88. This guide covers original-photo copies and original ZIP exports; filename-list exports retain their independent configuration.

Before any original is copied, the planner snapshots the selection, maps categories, inventories affected destination directories and reserves proposed paths. It detects collisions with existing files/directories, between selected photographs, and after filename sanitisation. A generated suffix cannot take another selected photograph's original destination name. Existing and planned directory spelling is shared according to the destination's naming rules.

Defaults: AskOnce, suggested KeepBoth, numeric suffix, rename only conflicting filenames, Apply to All checked in the batch dialog, manifest enabled, and no silent overwrites. Non-conflicting batches proceed directly. Automatic KeepBoth, Skip and CompareHashes policies do not show a redundant batch confirmation. Overwrite still requires explicit consent for the listed destination replacements.

## Desktop

Open Export and choose **Copy original photographs**. The destination is scanned first. When conflicts exist under AskOnce, one consolidated dialog shows selected, conflicting and non-conflicting counts, the destination root and a virtualized list of every proposed relative path. The initial preview already suggests safe keep-both names.

Choose KeepBoth, Skip, Overwrite or CompareHashes and use **Apply resolution / refresh preview**. Apply to All is enabled initially. To override one photograph, disable Apply to All, select its row, choose its policy and optionally enter a destination filename, then refresh. Other per-photo overrides remain in the batch. Filenames must preserve the original extension. Confirm is disabled while changes have not been applied to the preview. Cancel leaves originals uncopied.

**Review all destination filenames before copying** opens the same complete preview even when automatic policy or conflict-free selection would otherwise bypass it. Conflict defaults and named export presets are available in **Copy conflict settings and presets**. Remembering configuration is explicit; per-photo overrides remain batch-specific.

## Policy behaviour

| Policy | Behaviour |
|---|---|
| AskOnce | One batch decision; initial suggestion preserves both files. No repeated prompts for covered conflicts. |
| KeepBoth | Reserve unique destination names. Existing files and source photographs are preserved. |
| Skip | Leave existing destinations in place. Within selected duplicates, the first available copy can take the base name; subsequent conflicting copies are skipped. An explicit individual Skip override can skip any row. |
| Overwrite | Replace existing destination files only after consent. Never replace a copy written earlier in the same batch: later selected duplicates receive unique names. Directories cannot be overwritten. |
| CompareHashes | SHA-256 comparison, not filename-based deduplication. Skip identical existing or earlier selected content; reserve a renamed destination for different bytes. Hash skips are revalidated at execution. |
| AskIndividually | Optional advanced mode. Prompt for each encountered conflict while copying. Cancel stops subsequent copies; final paths and decisions are reported. |

## Renaming

Strategies: numeric suffix (`IMG (2).JPG`), parent category, complete category path, source name, or custom template. Tokens: `{name}` (without extension), `{source}`, `{parent}`, `{category}`, `{n}`. The original extension is appended separately. Category context uses the assigned category when present, otherwise the source folder path. Invalid characters are sanitized; segments are bounded by Unicode character and UTF-8 byte limits without splitting emoji. Long contextual templates receive a short deterministic numeric fallback. Only conflicting filenames change by default; Rename only conflicting photographs can be disabled explicitly.

The local destination is probed with temporary empty files for case sensitivity and Unicode equivalence rather than guessed from the OS. A conservative case-insensitive, normalization-equivalent policy is used inside ZIPs for portable extraction. Explicit naming-rule injection is exercised in automated tests; that is separate from native Linux/macOS filesystem validation.

## Execution and reports

Copies stream through bounded 64 KiB buffers into unique partial files, verify SHA-256 and source size, preserve modified timestamps where supported, and finalize without overwrite unless explicitly authorized. Source paths, source-folder overwrites, symbolic links and junctions are guarded. Source originals are never opened for writing.

Unexpected runtime conflicts follow the chosen batch/per-photo policy. KeepBoth reserves another name, Skip skips, and CompareHashes compares the actual current bytes. A new or changed overwrite target requires a fresh explicit decision; without a UI callback it fails safely. Completed copies remain after cancellation. Ordinary destination races are handled; hostile concurrent filesystem mutation is not a security boundary.

The schema-2 JSON manifest records photograph ID, original filename and relative path, requested destination, confirmed proposed destination, actual destination, planned action, status, SHA-256, errors and `RuntimeDifference`. Copied is the total successful count; renamed and overwritten are subsets. Skipped, failed and cancelled are separate counts. A planned skip may refer to an existing or earlier copied image. Failed/cancelled rows do not certify a completed destination file.

## Mobile, archives and web boundary

The native mobile menu exposes **Copy conflict settings and presets**, **Preview original ZIP filenames** and **Export selected originals as ZIP**. It uses the same planner and batch review controls. New ZIPs have no existing internal destination files to overwrite; selected duplicates are renamed or skipped according to policy. Each original is staged and checked individually before becoming an archive entry, bounding memory and avoiding partial images after source-read failures. Cancellation is honoured between complete archive entries; an entry already being written finishes first. Reports are stored inside the ZIP when enabled.

Mobile document-provider replacement of the outer ZIP is controlled by the system save picker. Direct SAF folder enumeration, iOS Photos/Files edge cases and native device validation remain separate unfinished adapters. Android is build/emulator validation only; iOS remains unexecuted on this Windows host.

There is currently **no browser/PWA application in this repository**. Shared plan models, naming rules and archive semantics provide the reusable boundary, but browser directory-handle adapters and a web UI are not implemented or claimed as tested. No web package is fabricated.

## Executed evidence

Automated tests exercise actual filesystem copies and ZIP contents, batch/per-photo policies, overwrite consent, hash revalidation, cancellation, case/Unicode rules, source protection, runtime races, Tamil/emoji filenames and a 2,000-file conflicting batch. Desktop and phone-sized dialog controls are exercised through Avalonia headless tests; this is not physical-device validation.

Run `dotnet run --project tools/AlbumSelector.Tools -c Release -- conflictdemo .` to generate six synthetic JPEG sources and verified flat, hierarchical and ZIP exports under `artifacts/conflict-examples/`. The tool reopens copied files and ZIP entries, checks hashes against sources and checks confirmed paths. `artifacts/CONFLICT_EXAMPLE_REPORT.json` identifies the latest outputs. Timings for the synthetic large batch appear in `artifacts/CONFLICT_BATCH_BENCHMARK.json`; tiny synthetic files do not establish camera-original throughput.

![Actual compiled batch dialog from headless testing](images/conflict-review.png)

Native Android API 36 runtime evidence, separate from the headless render:

![Final installed Android conflict actions](images/android-conflict-review.png)

See [executed emulator report](CONFLICT_ANDROID_TEST_REPORT.md).
