# Content-aware Best Shot Finder · 0.2

The same review pipeline assesses portraits, couples, groups, animals, products, jewellery, food, decorations, flowers, architecture, landscapes, mixed scenes and unknown content. Detection can be wrong; a content label never causes rejection.

## Four analysis modes

| Mode | Behaviour |
|---|---|
| Automatic content detection (default) | Person/object detection, semantic scene/subject representations, and faces for human/uncertain content. Confident non-human evidence can group without face models. |
| Human-focused | Person/object/scene analysis plus available face evidence. Non-human images still receive general metrics. |
| Object and scene-focused | Scene/subject analysis without loading face detection or recognition models. |
| General image-quality | Model-free assessment of every image, including standalone photos. Content is marked unassessed; previous group assignments are retained. |

Choose the mode, hardware setting, weights and moment window before analysis. Settings persist in preferences and apply to subsequent analysis runs.

## One Best choice workflow

The normal gallery shows one ★ per recommended group. Separate duplicate actions, badges and filters are removed on desktop/mobile. The same analysis hashes equal-size originals with SHA-256 and combines verified identical copies with content-aware similar groups. Exact identity can cross source/folder/time boundaries and the feature candidate window; it does not rely on face detection. Drive hashing reuses the staged original rather than downloading it again. General image-quality mode remains a standalone scoring mode and retains previous groups.

Equal copies use a deterministic name/ID tie break, with no claimed quality advantage. Manual overrides take precedence. Legacy saved duplicate groups also yield a single representative. Keep/favourite state and unique photographs are unchanged. Hashing streams bounded buffers; group photo references and hash strings scale with collection size. Near-similar matching still uses bounded feature anchors.

## Content evidence and grouping

NanoDet detects persons, animals and objects independently of faces. YuNet/SFace supply optional face regions and embeddings. MobileNetV2 supplies centred, L2-normalised classification-logit vectors for full scenes and subject crops. These are compact semantic representations, not a specialised instance-retrieval model.

The result distinguishes detected faces, detected persons without detected faces, non-human evidence with no person detection, and uncertain/unassessed content. Weak body detections are not counted as reliable extra people. No face alone is never proof that a photograph has no humans. Small or occluded people can still be missed.

Candidates share source/folder and fall within the configured moment window (default 120 seconds, capture time or modified time). Grouping requires semantic scene similarity, matching subject semantics/labels, cropped appearance and perceptual similarity. A border-contrast saliency crop or whole-scene fallback is used without an object detection. Background similarity alone is insufficient, although tiny/repetitive subjects can still confuse the fallback.

Matching faces add evidence when both images have face embeddings; they are not required for non-human groups. A fixed group anchor prevents chains of weak matches merging unrelated moments. At most 64 feature anchors are held by default (configurable API limit 1–256); expired embeddings are released. Images are decoded sequentially to bounded analysis resolution. Photo references, scores and explanation metadata necessarily scale with collection size.

## Quality and weights

Metrics cover overall sharpness, subject clarity, exposure clipping, directional blur evidence, neutral-pixel colour balance, contrast, original resolution, smooth-region noise, composition and applicable face sharpness. Every detected face contributes to face-region sharpness. Eye openness is unavailable because no validated model for it is bundled.

Available finite metrics are normalised to 0–1 and combined into a score out of 100. Applied weights total 100%. Missing metrics are excluded rather than assigned zero; if no enabled metric applies, the image remains unscored. Changing weights changes ranking. Strongly coloured scenes without neutral pixels receive no colour-balance penalty. Directional architecture edges alone do not establish motion blur.

Scores are technical heuristics, not probabilities or artistic judgements. Intentional blur, highlights, colour casts and low contrast can be appropriate. Explanations expose metric values, exclusions and applied weights for manual review.

## Review, overrides and preservation

The review window lists ranked groups and every successful standalone assessment. Compare left/right candidates using display-sized previews and shared zoom. A standalone photo can be compared with any assessed photo. Keep buttons explicitly select a photo without clearing other selections. Manual recommendation overrides are independent of selection, support undo/redo, survive project reopening and take precedence when groups are analysed again.

Analysis never selects, deselects or rejects photographs. Unique photos retain their existing review state by default. Schema version 2 transactionally adds metric/content JSON and manual recommendation fields to version-1 projects. Embeddings remain transient, are not stored in projects, and are never uploaded. Older app versions cannot open upgraded projects; retain backups when moving between versions.

## Local hardware and validation

Windows builds use ONNX Runtime DirectML with CPU fallback; other native builds default to the CPU package. `-p:UseDirectML=false` selects a CPU-only build. Automatic inference tests only available local providers, runs the real model, checks outputs against CPU, and times warmed inference before choosing a provider. CPU-only mode skips accelerator probing. Initialisation or device/inference failure falls back to CPU. DirectML may partition unsupported operations onto CPU; its selection is not a claim that every operation ran on GPU.

Sessions load only when needed and are disposed after analysis. General quality loads no models. Models and labels are checksum pinned and verified before use. Other hardware/providers require compatible runtimes; no universal GPU/NPU support is claimed.

The regression suite executes image/model processing on licensed portrait, cat, coffee and photographer photos, generated couple/group/mixed/face-masked derivatives, and generated object/scene shapes. It checks weight redistribution, grouping safeguards, standalone preservation, schema migration, overrides, headless comparison UI and simulated provider failures. Small regression fixtures do not establish statistical accuracy for all photographic collections. Provenance: tests/AlbumSelector.Tests/Fixtures/README.md.

Reproduce actual photographic checks:

```powershell
dotnet run --project tools/AlbumSelector.Tools -c Release -- contentcheck .
dotnet run --project tools/AlbumSelector.Tools -c Release -- contentcheck . auto
```

Reports: artifacts/CONTENT_ANALYSIS_REPORT.md and artifacts/ADAPTIVE_HARDWARE_REPORT.md. Headless comparison snapshot: artifacts/BEST_SHOT_REVIEW.png.
