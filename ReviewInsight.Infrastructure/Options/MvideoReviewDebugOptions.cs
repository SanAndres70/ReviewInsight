namespace ReviewInsight.Infrastructure.Options;

public sealed class MvideoReviewDebugOptions
{
    public const string SectionName = "MvideoReviewDebug";

    public bool SaveArtifactsOnNoReviews { get; set; }
}
