# Troubleshooting

**Preview unavailable:** the file may be corrupt, missing, larger than the 200-megapixel safety ceiling, or use an unavailable codec. JPEG/PNG/WebP decoding is covered by synthetic tests. HEIC/HEIF/TIFF/AVIF and camera RAW coverage is incomplete; do not assume a listed filename extension guarantees decoding. Move to a supported format outside the app while preserving your originals, or wait for validated native codec packages.

**Source disconnected:** reconnect the drive. To move a source, select its sidebar entry, open Settings → Relocate selected sidebar source, and choose the new root. Stable photo IDs, selections and categories are preserved by relative path. Renamed files require manual review; automatic rename tracking is not implemented.

**Save failed:** keep the window open, reconnect the project volume, check available disk space/permissions, then press Ctrl+S. The app blocks normal shutdown/project switching while pending changes have failed to save. Restore a SQLite backup if the database is corrupt. Do not discard WAL sidecars after an unexpected shutdown.

**Export conflict:** original copies use unique numeric suffixes. Filename-list exports refuse existing outputs. Select a new output name. Exporting through a symbolic link/junction or onto a source photograph is deliberately refused. A JSON copy report lists failures. Cancel leaves completed copies in place and removes the current partial file.

**Google Drive not configured:** local use remains available. Distributor OAuth credentials and applicable Google verification are external release blockers. Use the bundled Google guide; ordinary end users should not create their own Cloud project.

**Models missing/checksum mismatch:** developers run download_models.bat and rebuild. Do not download arbitrary similarly named ONNX files. Setup checks the expected hashes and loads sessions before packaging. Model errors are reported in the UI; they do not change selections.

**Slow analysis:** Automatic mode benchmarks available local providers per model; Windows DirectML builds can use GPU/CPU partitioning, while CPU-only mode avoids probing. A GPU name alone does not establish acceleration. Sessions unload after analysis. General quality mode skips all AI models. Batch controls, pause/resume and broader performance/accuracy evaluation remain pending. Review metric explanations and content uncertainty manually.

**Build blocked:** verify SDK 10.0.405, global.json, network access for initial NuGet/model restore and the installed Inno compiler. No optional .NET workload is required. The compiler in this development environment reports Non-commercial use only; obtain appropriate tooling rights before a commercial release. Do not bypass OS security controls to launch an unsigned build; a distributor should sign and validate releases.
