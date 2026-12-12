# Android emulator validation

API 36 x64 emulator on Windows using WHPX; no physical-device test.
- Standalone Release-compiled development-key APK installed and launched.
- System document picker imported licensed cat and portrait PNG streams.
- Actual local CPU ONNX content and quality analysis completed for both.
- Standalone images preserved; no automatic rejection.
- Keep selection and scores survived force-stop and process restart.
- Evidence: ANDROID-VERIFIED.png and android-test-ui.xml.

Runtime analysis text:
Quality: 79.7/100
Animals · Non-human subject evidence with no person or face detection; small/occluded humans can still be missed. 0 model-detected faces. 79.7/100 technical recommendation, not a probability. Sharpness: 81% (23.1% weight); SubjectClarity: 84% (19.2% weight); Exposure: 100% (17.9% weight); Contrast: 89% (9% weight); Composition: 93% (9% weight). Unavailable metrics excluded; applicable weights total 100%.
Quality: 85.9/100
Portrait · 1 model-detected faces; 1 person/face detections in total. 1 model-detected faces. 85.9/100 technical recommendation, not a probability. Sharpness: 95% (24.7% weight); FaceSharpness: 95% (23.3% weight); Exposure: 85% (19.2% weight); Contrast: 100% (9.6% weight); Noise: 93% (9.6% weight). Unavailable metrics excluded; applicable weights total 100%.

Additional executed checks in this development pass:
- System-created CSV content and original ZIP bytes verified; exported cat SHA-256 matches the fixture.
- Dark theme, rotation, 48-pixel menu rows and low-battery preflight pause verified.
- Final fitted preview and pinned side-by-side comparison visually inspected on the emulator.
- Foreground low-memory trim injection was rejected by Android; memory-pressure callback behavior remains unvalidated.
- Final universal APK SHA-256: af16dc52af0b8b80c060002f78bfb2664802e9332bdc8b55e1191c25b29b5cdc
