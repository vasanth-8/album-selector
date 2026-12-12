namespace AlbumSelector.Core;

public enum AnalysisMode { Automatic, HumanFocused, ObjectAndScene, GeneralQuality }
public enum InferencePreference { Automatic, CpuOnly }
public enum ContentKind { Unknown, Portrait, Couple, Group, Animals, Objects, Jewellery, Food, Decorations, Flowers, Architecture, Landscape, Mixed }
public enum HumanPresence { Unknown, NoHumanEvidence, FacesDetected, PeopleWithoutDetectedFaces }
public enum QualityMetric { Sharpness, SubjectClarity, Exposure, MotionBlur, ColourBalance, Contrast, Resolution, Noise, Composition, FaceSharpness, EyeOpenness }

public sealed record MetricValue(QualityMetric Metric, double? Value, string Explanation);
public sealed record ContentAssessment(ContentKind Kind, HumanPresence Humans, int People, int Faces, string[] Labels, string Explanation);
public sealed record QualityAssessment(double? Score, IReadOnlyList<MetricValue> Metrics, IReadOnlyDictionary<QualityMetric, double> AppliedWeights, string Explanation);
public sealed record PhotoAssessment(Photo Photo, ContentAssessment Content, QualityAssessment Quality, string Provider);

public sealed class BestShotOptions
{
    public AnalysisMode Mode { get; set; } = AnalysisMode.Automatic;
    public InferencePreference Hardware { get; set; } = InferencePreference.Automatic;
    public Dictionary<QualityMetric, double> Weights { get; set; } = DefaultWeights();
    public int CandidateLimit { get; set; } = 64;
    public double MomentSeconds { get; set; } = 120;
    public bool GroupAcrossFolders { get; set; }
    public double SceneThreshold { get; set; } = .86;
    public double SubjectThreshold { get; set; } = .9;
    public static Dictionary<QualityMetric, double> DefaultWeights() => new()
    {
        [QualityMetric.Sharpness] = 18,
        [QualityMetric.SubjectClarity] = 15,
        [QualityMetric.Exposure] = 14,
        [QualityMetric.MotionBlur] = 5,
        [QualityMetric.ColourBalance] = 5,
        [QualityMetric.Contrast] = 7,
        [QualityMetric.Resolution] = 5,
        [QualityMetric.Noise] = 7,
        [QualityMetric.Composition] = 7,
        [QualityMetric.FaceSharpness] = 17,
        [QualityMetric.EyeOpenness] = 0
    };
    public void Validate()
    {
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Hardware)) throw new ArgumentException("Unknown analysis mode or hardware preference.");
        if (Weights is null || Weights.Values.Any(v => !double.IsFinite(v) || v < 0 || v > 1000) || !Weights.Values.Any(v => v > 0))
            throw new ArgumentException("Scoring weights must be finite, non-negative, and contain at least one positive weight.");
        if (CandidateLimit is < 1 or > 256 || !double.IsFinite(MomentSeconds) || MomentSeconds is < 0 or > 86400 ||
            !double.IsFinite(SceneThreshold) || SceneThreshold is < 0 or > 1 || !double.IsFinite(SubjectThreshold) || SubjectThreshold is < 0 or > 1)
            throw new ArgumentException("Invalid similarity settings.");
    }
}

public static class QualityScoring
{
    public static QualityAssessment Calculate(IEnumerable<MetricValue> metrics, IReadOnlyDictionary<QualityMetric, double> weights)
    {
        var values = metrics.ToArray();
        if (weights.Values.Any(v => !double.IsFinite(v) || v < 0)) throw new ArgumentException("Weights must be finite and non-negative.");
        var applicable = values.Where(m => m.Value is { } v && double.IsFinite(v) && weights.GetValueOrDefault(m.Metric) > 0).ToArray();
        double total = applicable.Sum(m => weights[m.Metric]);
        var applied = applicable.ToDictionary(m => m.Metric, m => 100 * weights[m.Metric] / total);
        double? score = total > 0 ? applicable.Sum(m => Math.Clamp(m.Value!.Value, 0, 1) * applied[m.Metric]) : null;
        string reasons = string.Join("; ", applicable.OrderByDescending(m => applied[m.Metric]).Take(5).Select(m => $"{m.Metric}: {m.Value:P0} ({applied[m.Metric]:0.#}% weight)"));
        return new(score, values, applied, total > 0
            ? $"{score:0.#}/100 technical recommendation, not a probability. {reasons}. Unavailable metrics excluded; applicable weights total 100%."
            : "No weighted metric is available. Adjust the weights; no score or penalty was assigned.");
    }
}
