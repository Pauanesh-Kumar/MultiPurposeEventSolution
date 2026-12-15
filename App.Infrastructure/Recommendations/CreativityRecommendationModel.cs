using System.Security.Cryptography;
using System.Text;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.Text;

namespace App.Infrastructure.Recommendations;

public sealed record CreativityDocument(int Id, string Title, string? Category, string? Tags, string Content);
public sealed record CreativityModelSnapshot(string Fingerprint, IReadOnlyDictionary<int, float[]> Vectors);

public sealed class CreativityRecommendationModel
{
    private CreativityModelSnapshot? snapshot;
    private string status = "initializing";

    public CreativityModelSnapshot? Snapshot => Volatile.Read(ref snapshot);
    public string Status => Volatile.Read(ref status);
    public void MarkUnavailable() => Volatile.Write(ref status, "unavailable");
    public void MarkReady() => Volatile.Write(ref status, "ready");

    public void Train(IReadOnlyList<CreativityDocument> documents)
    {
        var ordered = documents.OrderBy(x => x.Id).ToArray();
        var fingerprint = Fingerprint(ordered);
        if (Snapshot?.Fingerprint == fingerprint) return;
        if (ordered.Length == 0)
        {
            Volatile.Write(ref snapshot, new CreativityModelSnapshot(fingerprint, new Dictionary<int, float[]>()));
            return;
        }

        var ml = new MLContext(seed: 1);
        var rows = ordered.Select(x => new CreativityText { Text = string.Join(' ', x.Title, x.Category, x.Tags, x.Content) }).ToArray();
        var input = ml.Data.LoadFromEnumerable(rows);
        var options = new TextFeaturizingEstimator.Options
        {
            WordFeatureExtractor = new WordBagEstimator.Options { NgramLength = 1, MaximumNgramsCount = [2048] },
            CharFeatureExtractor = null
        };
        var pipeline = ml.Transforms.Text.FeaturizeText("Features", options, nameof(CreativityText.Text));
        var trained = pipeline.Fit(input);
        var output = ml.Data.CreateEnumerable<CreativityVector>(trained.Transform(input), reuseRowObject: false).ToArray();
        var vectors = ordered.Select((item, index) => (item.Id, output[index].Features)).ToDictionary(x => x.Id, x => x.Features);
        Volatile.Write(ref snapshot, new CreativityModelSnapshot(fingerprint, vectors));
    }

    public static double Similarity(float[] left, float[] right)
    {
        if (left.Length != right.Length) return 0;
        double dot = 0, l = 0, r = 0;
        for (var i = 0; i < left.Length; i++)
        {
            dot += (double)left[i] * right[i];
            l += (double)left[i] * left[i];
            r += (double)right[i] * right[i];
        }
        return l > 0 && r > 0 ? dot / Math.Sqrt(l * r) : 0;
    }

    private static string Fingerprint(IEnumerable<CreativityDocument> documents)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var item in documents)
        {
            foreach (var value in new[] { item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), item.Title, item.Category, item.Tags, item.Content })
            {
                var bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
                hash.AppendData(BitConverter.GetBytes(bytes.Length));
                hash.AppendData(bytes);
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public sealed class CreativityText { public string Text { get; set; } = string.Empty; }
    public sealed class CreativityVector { [VectorType] public float[] Features { get; set; } = []; }
}
