# Hardware and inference

Windows 0.2 builds bundle ONNX Runtime DirectML with CPU fallback. Other native builds default to the CPU package; use -p:UseDirectML=false to build CPU-only on Windows. Best Shot settings offer Automatic and CPU-only operation. A detected GPU name alone never activates or proves compatible inference.

AdaptiveInference uses only available local providers, validates real model output against CPU, measures representative warmed runs and selects per model. Sessions load lazily and dispose after analysis. Accelerator initialisation/inference failure recovers on CPU; simulated failures have automated tests. Provider choices are cached in-process by model version/path and available providers. Azure is excluded. DirectML sessions may partition operations onto CPU; provider selection is not per-operator GPU utilisation proof. CPU sessions limit threads. General quality mode loads no AI model.

Verified development hardware: Intel Core Ultra 5 125H, 14 physical/18 logical processors; Intel Arc Graphics, driver 32.0.101.8132. Actual automatic-provider runs selected DirectML for YuNet, SFace, NanoDet and MobileNetV2 on this host. The generated ADAPTIVE_HARDWARE_REPORT.md records measured comparisons and configured providers. No NPU or other vendor/platform validation is claimed. Battery adaptation, device selection and resource-budget controls remain pending.

Run benchmark.ps1 for measured synthetic SQLite import/reopen/search/sort results for 100, 1,000, 10,000 and 50,000 records. They are not photo-decoding/AI-accuracy/FPS benchmarks. Run the Tools project without arguments for runtime OS, process architecture, logical CPU count, runtime memory budget, SIMD flags and available ONNX providers. Runtime memory budget is not a measurement of physical/available system RAM.

Models: YuNet 2023mar (MIT), SFace 2021dec INT8 (Apache-2.0), NanoDet 2022nov (Apache-2.0) and MobileNetV2 opset-12 (Apache-2.0). models/manifest.json pins hashes, sizes and provenance; licences sit beside weights. Download verification rejects bad checksums and probes model input/output shapes. The semantic model has a dynamic batch dimension, normalised to batch 1 in inference benchmarks.

Best Shot groups require subject and scene similarity. MobileNet logit embeddings are combined with instance appearance/perceptual checks and optional faces. Quality metrics adapt to available evidence; missing humans/faces are not penalised. Embeddings are transient and never uploaded or persisted. No named person identification occurs. See BEST_SHOT_FINDER.md for modes, weighting and actual fixture coverage. Broad dataset accuracy evaluation remains pending.

Sources: https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet and https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface. The directories have separate licence files; the zoo's top-level licence is not used as a substitute for weight-specific review.
