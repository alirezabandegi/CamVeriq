namespace CamVeriq.Core.Cloud;

public sealed record StorageEstimate(decimal DailyGiB, decimal ThirtyDayGiB, decimal? EstimatedDaysAtLimit);

public static class StorageCalculator
{
    public static StorageEstimate Calculate(decimal videoMegabitsPerSecond, decimal activeMinutesPerDay,
        decimal? limitGiB = null)
    {
        if (videoMegabitsPerSecond is < 0 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(videoMegabitsPerSecond));
        if (activeMinutesPerDay is < 0 or > 1440)
            throw new ArgumentOutOfRangeException(nameof(activeMinutesPerDay));
        if (limitGiB is < 0)
            throw new ArgumentOutOfRangeException(nameof(limitGiB));

        const decimal bytesPerGiB = 1_073_741_824;
        decimal daily = videoMegabitsPerSecond * 1_000_000 * activeMinutesPerDay * 60 / 8 / bytesPerGiB;
        decimal? retained = daily > 0 && limitGiB is { } limit ? limit / daily : null;
        return new StorageEstimate(daily, daily * 30, retained);
    }
}
