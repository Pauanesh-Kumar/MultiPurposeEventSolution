using App.Infrastructure.Recommendations;

namespace App.Infrastructure.Tests;

public sealed class CreativityRecommendationModelTests
{
    [Fact]
    public void RetrainingReflectsNewChangedAndRemovedDocuments()
    {
        var model = new CreativityRecommendationModel();
        model.Train([]);
        Assert.Empty(model.Snapshot!.Vectors);
        CreativityDocument[] first = [
            new(1, "rain and river", "nature", null, "rain river green forest"),
            new(2, "river in rain", "nature", null, "rain river flowing water"),
            new(3, "city train", "travel", null, "city train station travel")
        ];
        model.Train(first);
        var snapshot = model.Snapshot!;
        Assert.Equal(3, snapshot.Vectors.Count);
        Assert.True(CreativityRecommendationModel.Similarity(snapshot.Vectors[1], snapshot.Vectors[2]) >
                    CreativityRecommendationModel.Similarity(snapshot.Vectors[1], snapshot.Vectors[3]));
        model.Train(first);
        Assert.Same(snapshot, model.Snapshot);
        model.Train([first[0], first[2], new CreativityDocument(4, "forest", "nature", null, "forest trees")]);
        Assert.NotEqual(snapshot.Fingerprint, model.Snapshot!.Fingerprint);
        Assert.False(model.Snapshot.Vectors.ContainsKey(2));
        Assert.True(model.Snapshot.Vectors.ContainsKey(4));
    }

    [Fact]
    public void TrainWorksWithSingleHindiPoem()
    {
        var model = new CreativityRecommendationModel();
        model.Train([new CreativityDocument(1, "बारिश", "प्रकृति", null, "बारिश में बहती नदी")]);
        Assert.Single(model.Snapshot!.Vectors);
        Assert.NotEmpty(model.Snapshot.Vectors[1]);
    }

    [Fact]
    public void SimilarityHandlesEmptyVectors()
    {
        Assert.Equal(0, CreativityRecommendationModel.Similarity([], []));
        Assert.Equal(0, CreativityRecommendationModel.Similarity([1], [1, 2]));
    }
}
