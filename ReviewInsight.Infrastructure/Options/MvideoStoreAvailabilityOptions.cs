namespace ReviewInsight.Infrastructure.Options;

public sealed class MvideoStoreAvailabilityOptions
{
    public const string SectionName = "MvideoStoreAvailability";

    public bool Enabled { get; set; } = true;
    public int AbsoluteExpirationMinutes { get; set; } = 60;
}
