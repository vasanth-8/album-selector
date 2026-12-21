using AlbumSelector.Core;
using AlbumSelector.Services;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

string root = Path.GetFullPath(args.ElementAtOrDefault(1) ?? ".");
string command = args.FirstOrDefault() ?? "hardware";
Directory.CreateDirectory(Path.Combine(root, "artifacts"));
switch (command)
{
    case "relinkdemo":
        await MobileRelinkDemo.RunAsync(root);
        break;
    case "conflictdemo":
        await CopyConflictDemo.RunAsync(root);
        break;
    case "contentcheck":
        var requestedHardware = args.ElementAtOrDefault(2) == "auto" ? InferencePreference.Automatic : InferencePreference.CpuOnly;
        string fixtures = Path.Combine(root, "tests", "AlbumSelector.Tests", "Fixtures");
        var photoInputs = Directory.EnumerateFiles(fixtures, "*.png").Select(file => new Photo { SourceId = "fixtures", SourceName = "Licensed regression fixtures", Path = file, RelativePath = Path.GetFileName(file), ModifiedUtc = new DateTime(2026, 1, 1), Size = new FileInfo(file).Length }).ToArray();
        using (var inspect = new ContentModels(Path.Combine(root, "models"), new() { Hardware = InferencePreference.CpuOnly }))
            foreach (var p in photoInputs)
            {
                using var bitmap = ImageService.Decode(p.Path, 640);
                Console.WriteLine(p.Name + ": " + string.Join("; ", inspect.Detect(bitmap).Select(d => $"{d.Label} {d.Confidence:0.00} [{d.Box.Left:0},{d.Box.Top:0},{d.Box.Right:0},{d.Box.Bottom:0}]")));
            }
        var assessment = await new BestShotService(Path.Combine(root, "models")).AnalyseDetailedAsync(photoInputs, new() { Hardware = requestedHardware });
        var contentReport = new StringBuilder($"# Executed content analysis · {requestedHardware}\n\nActual model/image processing on four public-domain/CC0 regression fixtures. This is not statistical accuracy evaluation or validation on private wedding photographs. Fixture provenance: tests/AlbumSelector.Tests/Fixtures/README.md.\n\n| Photograph | Content | Human evidence | Faces | Score / 100 | Configured local providers | Detected labels |\n|---|---|---|---:|---:|---|---|\n");
        foreach (var a in assessment.Assessments) contentReport.AppendLine($"| {a.Photo.Name} | {a.Content.Kind} | {a.Content.Humans} | {a.Content.Faces} | {a.Quality.Score:0.0} | {a.Provider} | {string.Join(", ", a.Content.Labels)} |");
        foreach (var failure in assessment.Failures) contentReport.AppendLine("Failure: " + failure);
        contentReport.AppendLine("\n" + string.Join('\n', assessment.Diagnostics));
        File.WriteAllText(Path.Combine(root, "artifacts", requestedHardware == InferencePreference.Automatic ? "ADAPTIVE_HARDWARE_REPORT.md" : "CONTENT_ANALYSIS_REPORT.md"), contentReport.ToString()); Console.WriteLine(contentReport);
        if (assessment.Failures.Count > 0) Environment.ExitCode = 1;
        break;
    case "notices":
        var notices = new StringBuilder("Album Selector third-party notices\n\nGenerated from restored NuGet metadata and bundled licence/notice files. Runtime dependencies and development-only test/tool packages are listed together. Package licences do not replace native codec/font/model licences; inspect upstream notices before public distribution.\n\n");
        string packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        var dependencies = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var lockFile in Directory.EnumerateFiles(Path.Combine(root, "src"), "packages*.lock.json", SearchOption.AllDirectories).Concat(Directory.EnumerateFiles(Path.Combine(root, "tests"), "packages*.lock.json", SearchOption.AllDirectories)))
        {
            using var locked = JsonDocument.Parse(File.ReadAllText(lockFile));
            foreach (var framework in locked.RootElement.GetProperty("dependencies").EnumerateObject())
                foreach (var dep in framework.Value.EnumerateObject())
                    if (dep.Value.TryGetProperty("resolved", out var resolved)) dependencies.Add(dep.Name.ToLowerInvariant() + "/" + resolved.GetString()!.ToLowerInvariant());
        }
        foreach (var dependency in dependencies)
        {
            string directory = Path.Combine(packages, dependency.Replace('/', Path.DirectorySeparatorChar));
            notices.AppendLine("\n============================================================\n" + dependency);
            if (!Directory.Exists(directory)) { notices.AppendLine("Package not found in local cache; licence collection pending."); continue; }
            var nuspec = Directory.GetFiles(directory, "*.nuspec").FirstOrDefault();
            if (nuspec is not null)
            {
                var xml = System.Xml.Linq.XDocument.Load(nuspec);
                foreach (string tag in new[] { "authors", "copyright", "license", "licenseUrl", "projectUrl" })
                    foreach (var element in xml.Descendants().Where(e => e.Name.LocalName == tag)) notices.AppendLine(tag + ": " + element.Value);
            }
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Where(f =>
                Path.GetFileName(f).Contains("LICENSE", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).StartsWith("COPYING", StringComparison.OrdinalIgnoreCase)))
            {
                if (new FileInfo(file).Length > 2_000_000 || Path.GetExtension(file) is ".dll" or ".pdb") continue;
                notices.AppendLine("\n--- " + Path.GetRelativePath(directory, file) + " ---\n" + File.ReadAllText(file));
            }
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "models"), "*LICENSE*")) notices.AppendLine("\nMODEL: " + Path.GetFileName(file) + "\n" + File.ReadAllText(file));
        Directory.CreateDirectory(Path.Combine(root, "docs")); File.WriteAllText(Path.Combine(root, "docs", "THIRD_PARTY_LICENSES.txt"), notices.ToString());
        Console.WriteLine($"Collected notices for {dependencies.Count} packages and bundled models.");
        break;
    case "inferencebench":
        var inference = new StringBuilder("# CPU inference validation\n\nZero-valued synthetic tensors, not photographic accuracy measurements. Five warmups then ten timed runs, with model loading excluded.\n\n| Model | Provider | Mean inference ms |\n|---|---|---:|\n");
        new BestShotService(Path.Combine(root, "models")).VerifyModels();
        foreach (var model in Directory.EnumerateFiles(Path.Combine(root, "models"), "*.onnx"))
        {
            using var backend = new CpuInferenceBackend(); using var session = backend.Open(model);
            var input = session.InputMetadata.First(); var tensor = new Microsoft.ML.OnnxRuntime.Tensors.DenseTensor<float>(input.Value.Dimensions.Select(d => d > 0 ? d : 1).ToArray());
            for (int i = 0; i < 5; i++) { using var outputs = session.Run([NamedOnnxValue.CreateFromTensor(input.Key, tensor)]); }
            var timer = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) { using var outputs = session.Run([NamedOnnxValue.CreateFromTensor(input.Key, tensor)]); }
            inference.AppendLine($"| {Path.GetFileName(model)} | {backend.Provider} | {timer.Elapsed.TotalMilliseconds / 10:0.00} |");
        }
        File.WriteAllText(Path.Combine(root, "artifacts", "INFERENCE_REPORT.md"), inference.ToString()); Console.WriteLine(inference); break;
    case "assets":
        Directory.CreateDirectory(Path.Combine(root, "assets"));
        using (var bitmap = new SKBitmap(256, 256))
        {
            using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = SKColor.Parse("#1B2430"), IsAntialias = true };
            canvas.DrawRoundRect(SKRect.Create(256, 256), 52, 52, paint);
            paint.Color = SKColor.Parse("#DBB681"); canvas.DrawRoundRect(SKRect.Create(44, 44, 168, 168), 20, 20, paint);
            paint.Color = SKColor.Parse("#1B2430"); canvas.DrawCircle(128, 128, 52, paint);
            paint.Color = SKColor.Parse("#DBB681"); canvas.DrawCircle(128, 128, 32, paint);
            paint.Color = SKColors.White; canvas.DrawCircle(178, 75, 10, paint);
            using var image = SKImage.FromBitmap(bitmap); using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            var bytes = png.ToArray(); File.WriteAllBytes(Path.Combine(root, "assets", "album-selector.png"), bytes);
            using var icon = File.Create(Path.Combine(root, "assets", "album-selector.ico")); using var writer = new BinaryWriter(icon);
            writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)1);
            writer.Write((byte)0); writer.Write((byte)0); writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32); writer.Write(bytes.Length); writer.Write(22); writer.Write(bytes);
        }
        Console.WriteLine("Generated original application icon.");
        break;
    case "models":
        using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
        using (var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "models", "manifest.json"))))
            foreach (var item in manifest.RootElement.GetProperty("models").EnumerateArray())
            {
                string file = item.GetProperty("file").GetString()!, expected = item.GetProperty("sha256").GetString()!;
                string destination = Path.Combine(root, "models", file);
                bool Valid(string path) { if (!File.Exists(path)) return false; using var stream = File.OpenRead(path); return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase); }
                if (!Valid(destination))
                {
                    Console.WriteLine("Downloading " + file); string temporary = destination + ".partial";
                    try
                    {
                        using var response = await client.GetAsync(item.GetProperty("url").GetString(), HttpCompletionOption.ResponseHeadersRead); response.EnsureSuccessStatusCode();
                        await using (var output = File.Create(temporary)) await response.Content.CopyToAsync(output);
                        if (!Valid(temporary)) throw new IOException("Model checksum failed: " + file);
                        File.Move(temporary, destination, true);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
                string licenseFile = Path.Combine(root, "models", file + ".LICENSE.txt");
                if (!File.Exists(licenseFile)) File.WriteAllText(licenseFile, await client.GetStringAsync(item.GetProperty("licenseUrl").GetString()));
                if (!file.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("Verified " + file); continue; }
                using var backend = new CpuInferenceBackend(); using var session = backend.Open(destination);
                Console.WriteLine($"Verified {file}: " + string.Join("; ", session.InputMetadata.Select(p => $"{p.Key} [{string.Join(',', p.Value.Dimensions)}]")));
                Console.WriteLine("Outputs: " + string.Join("; ", session.OutputMetadata.Select(p => $"{p.Key} [{string.Join(',', p.Value.Dimensions)}]")));
            }
        break;
    case "sample":
        string sample = Path.Combine(root, "artifacts", "sample-photos"); Directory.CreateDirectory(sample);
        for (int i = 0; i < 32; i++)
        {
            string folder = Path.Combine(sample, i < 16 ? "Ceremony" : "Reception", i % 3 == 0 ? "Family" : "Couple"); Directory.CreateDirectory(folder);
            using var bitmap = new SKBitmap(1200, 800); using var canvas = new SKCanvas(bitmap);
            canvas.Clear(new SKColor((byte)(35 + i * 3), (byte)(60 + i * 2), (byte)(85 + i)));
            using var paint = new SKPaint { Color = SKColor.Parse("#DBB681"), IsAntialias = true };
            canvas.DrawCircle(600 + i * 2, 350, 180, paint);
            using var font = new SKFont(SKTypeface.Default, 42); paint.Color = SKColors.White; canvas.DrawText($"Synthetic photograph {i + 1:00}", 60, 720, font, paint);
            using var image = SKImage.FromBitmap(bitmap); using var data = image.Encode(SKEncodedImageFormat.Jpeg, 88);
            File.WriteAllBytes(Path.Combine(folder, $"IMG{i + 1}.jpg"), data.ToArray());
        }
        File.Copy(Directory.EnumerateFiles(sample, "*.jpg", SearchOption.AllDirectories).First(), Path.Combine(sample, "Exact duplicate.jpg"), true);
        Console.WriteLine(sample); break;
    case "benchmark":
        var results = new StringBuilder("# Measured engineering benchmarks\n\n" + HardwareService.Diagnostics() + "\n\nSynthetic records, not photographic accuracy or GUI throughput. Release configuration; timings include local storage overhead.\n\n| Records | DB import ms | DB reopen ms | Search/sort ms | Managed MB |\n|---:|---:|---:|---:|---:|\n");
        foreach (int count in new[] { 100, 1000, 10000, 50000 })
        {
            string database = Path.Combine(root, "artifacts", $"benchmark-{Guid.NewGuid():N}.albumproject");
            try
            {
                await using var store = new ProjectStore(database); await store.InitialiseAsync();
                await store.AddSourceAsync(new("bench", "Synthetic", root));
                var records = Enumerable.Range(0, count).Select(i => new Photo { SourceId = "bench", RelativePath = $"Folder{i % 20}/IMG{i}.jpg", Path = Path.Combine(root, $"IMG{i}.jpg"), Size = 4_000_000, ModifiedUtc = DateTime.UtcNow }).ToArray();
                var sw = Stopwatch.StartNew(); await store.UpsertPhotosAsync(records); double insert = sw.Elapsed.TotalMilliseconds;
                sw.Restart(); var read = await store.ReadPhotosAsync(); double reopen = sw.Elapsed.TotalMilliseconds;
                sw.Restart(); var matches = read.Where(p => p.Name.Contains('1')).OrderBy(p => p.Name, NaturalComparer.Instance).ToArray(); double search = sw.Elapsed.TotalMilliseconds;
                results.AppendLine($"| {count} | {insert:0.0} | {reopen:0.0} | {search:0.0} | {GC.GetTotalMemory(false) / 1048576d:0.0} |");
                Console.WriteLine($"Benchmarked {count} records");
            }
            finally
            {
                // This invocation owns only this newly generated synthetic database.
                foreach (string suffix in new[] { "", "-wal", "-shm" }) File.Delete(database + suffix);
            }
        }
        results.AppendLine("\nNot measured: cold/warm GUI startup, 60 FPS scrolling, GPU/NPU inference, real-photo ranking accuracy, image-format matrix, clean-machine installation. These are pending release validation.");
        File.WriteAllText(Path.Combine(root, "artifacts", "BENCHMARK_REPORT.md"), results.ToString());
        break;
    default: Console.WriteLine(HardwareService.Diagnostics()); break;
}
